namespace PhoneCam.Core.Security;

/// <summary>
/// Rejects replayed or out-of-order signaling messages. Each session carries a
/// monotonically increasing nonce; the guard also enforces a timestamp freshness
/// window so an attacker cannot capture and replay a stale but valid message.
/// </summary>
public sealed class ReplayGuard
{
    private readonly TimeSpan _freshness;
    private readonly Func<DateTimeOffset> _clock;
    private readonly object _gate = new();
    private long _highestNonce = -1;

    public ReplayGuard(TimeSpan? freshness = null, Func<DateTimeOffset>? clock = null)
    {
        _freshness = freshness ?? TimeSpan.FromSeconds(30);
        _clock = clock ?? (() => DateTimeOffset.UtcNow);
    }

    /// <summary>Returns true if the message is fresh and not a replay, updating state.</summary>
    public bool Accept(long nonce, long timestampMs)
    {
        var now = _clock().ToUnixTimeMilliseconds();
        long ageMs = now - timestampMs;
        // Allow modest clock skew on either side.
        if (ageMs > _freshness.TotalMilliseconds || ageMs < -_freshness.TotalMilliseconds)
            return false;

        lock (_gate)
        {
            if (nonce <= _highestNonce)
                return false;
            _highestNonce = nonce;
            return true;
        }
    }
}
