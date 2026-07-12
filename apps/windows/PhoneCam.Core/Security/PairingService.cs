using PhoneCam.Core.Protocol;

namespace PhoneCam.Core.Security;

public enum PairOutcome { ChallengeIssued, Paired, Rejected, RateLimited, Expired, Reauthenticated }

public readonly record struct PairStepResult(PairOutcome Outcome, SignalingMessage? Reply, string? Token, string? DeviceId);

/// <summary>
/// Drives the host side of the pairing handshake:
/// pair_request -> pair_challenge -> pair_confirm -> pair_success.
/// A known device presenting a valid token skips the PIN entirely.
/// Thread-safe; a single instance serves the whole app.
/// </summary>
public sealed class PairingService
{
    private readonly IPairedDeviceStore _store;
    private readonly RateLimiter _limiter;
    private readonly Func<DateTimeOffset> _clock;
    private readonly object _gate = new();

    private string? _activePin;
    private DateTimeOffset _pinExpires;
    private readonly Dictionary<string, PendingChallenge> _pending = new();

    public PairingService(IPairedDeviceStore store, RateLimiter? limiter = null, Func<DateTimeOffset>? clock = null)
    {
        _store = store;
        _clock = clock ?? (() => DateTimeOffset.UtcNow);
        // 5 attempts, refilling 1 every 6s: brute-forcing a 6-digit PIN is infeasible.
        _limiter = limiter ?? new RateLimiter(capacity: 5, refillPerSecond: 1.0 / 6.0, clock: _clock);
    }

    /// <summary>Generates and arms a fresh PIN, returning it for display on the PC.</summary>
    public string BeginPairing(int digits = 6)
    {
        lock (_gate)
        {
            _activePin = PairingCrypto.GeneratePin(digits);
            _pinExpires = _clock() + ProtocolConstants.PinLifetime;
            return _activePin;
        }
    }

    public bool HasActivePin
    {
        get { lock (_gate) return _activePin is not null && _clock() < _pinExpires; }
    }

    public void CancelPairing()
    {
        lock (_gate) { _activePin = null; _pending.Clear(); }
    }

    /// <summary>Handles a pair_request. Issues a challenge, or re-authenticates a known token.</summary>
    public PairStepResult HandlePairRequest(string remoteKey, string deviceId, PairRequestPayload req)
    {
        if (!_limiter.TryAcquire(remoteKey))
            return new PairStepResult(PairOutcome.RateLimited, Error("rate_limited", "Too many attempts."), null, null);

        // Silent reconnect path: a known device presenting its token.
        if (!string.IsNullOrEmpty(req.Token))
        {
            var known = _store.Find(deviceId);
            if (known is not null &&
                PairingCrypto.FixedTimeEquals(known.TokenHash, PairingCrypto.HashToken(req.Token)))
            {
                _store.Upsert(known with { LastSeen = _clock() });
                var okMsg = SignalingMessage.Create(MessageType.PairSuccess,
                    new PairSuccessPayload { Token = req.Token, DeviceId = deviceId }, deviceId: deviceId);
                return new PairStepResult(PairOutcome.Reauthenticated, okMsg, req.Token, deviceId);
            }
            // Fall through to PIN flow if the token is stale/unknown.
        }

        lock (_gate)
        {
            if (_activePin is null || _clock() >= _pinExpires)
                return new PairStepResult(PairOutcome.Expired, Error("pin_expired", "No active PIN. Start pairing on the PC."), null, null);

            var challenge = PairingCrypto.GenerateChallenge();
            var expires = _clock() + ProtocolConstants.ChallengeLifetime;
            _pending[deviceId] = new PendingChallenge(challenge, expires, req.DeviceName, req.Platform);

            var msg = SignalingMessage.Create(MessageType.PairChallenge,
                new PairChallengePayload { Challenge = challenge, ExpiresAt = expires.ToUnixTimeMilliseconds() },
                deviceId: deviceId);
            return new PairStepResult(PairOutcome.ChallengeIssued, msg, null, deviceId);
        }
    }

    /// <summary>Handles a pair_confirm, verifying the HMAC proof and issuing a token.</summary>
    public PairStepResult HandlePairConfirm(string remoteKey, string deviceId, PairConfirmPayload confirm)
    {
        if (!_limiter.TryAcquire(remoteKey))
            return new PairStepResult(PairOutcome.RateLimited, Error("rate_limited", "Too many attempts."), null, null);

        lock (_gate)
        {
            if (!_pending.TryGetValue(deviceId, out var pending))
                return new PairStepResult(PairOutcome.Rejected, Error("no_challenge", "No pending challenge."), null, null);

            _pending.Remove(deviceId);

            if (_clock() >= pending.Expires)
                return new PairStepResult(PairOutcome.Expired, Error("challenge_expired", "Challenge expired."), null, null);
            if (_activePin is null || _clock() >= _pinExpires)
                return new PairStepResult(PairOutcome.Expired, Error("pin_expired", "PIN expired."), null, null);
            if (!PairingCrypto.VerifyProof(_activePin, pending.Challenge, confirm.Proof))
                return new PairStepResult(PairOutcome.Rejected, Error("bad_proof", "Incorrect PIN."), null, null);

            // Success: mint a token, persist only its hash, and consume the PIN.
            var token = PairingCrypto.GenerateDeviceToken();
            var now = _clock();
            _store.Upsert(new PairedDevice(deviceId, pending.DeviceName, pending.Platform,
                PairingCrypto.HashToken(token), now, now));
            _activePin = null;

            var msg = SignalingMessage.Create(MessageType.PairSuccess,
                new PairSuccessPayload { Token = token, DeviceId = deviceId }, deviceId: deviceId);
            return new PairStepResult(PairOutcome.Paired, msg, token, deviceId);
        }
    }

    /// <summary>Validates a token for an already-paired device (used to gate streaming).</summary>
    public bool IsAuthorized(string deviceId, string token)
    {
        var known = _store.Find(deviceId);
        return known is not null &&
               PairingCrypto.FixedTimeEquals(known.TokenHash, PairingCrypto.HashToken(token));
    }

    private static SignalingMessage Error(string code, string message)
        => SignalingMessage.Create(MessageType.Error, new ErrorPayload { Code = code, Message = message });

    private readonly record struct PendingChallenge(string Challenge, DateTimeOffset Expires, string DeviceName, string Platform);
}
