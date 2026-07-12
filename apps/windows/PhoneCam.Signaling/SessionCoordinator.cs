using System.Collections.Concurrent;
using PhoneCam.Core.Protocol;
using PhoneCam.Core.Security;
using PhoneCam.Core.State;

namespace PhoneCam.Signaling;

/// <summary>
/// Applies protocol policy on top of the raw signaling transport: pairing,
/// authorization gating, replay protection and heartbeats. WebRTC negotiation
/// messages (offer/answer/ice) from an authorized peer are surfaced via
/// <see cref="WebRtcSignalReceived"/> for the media layer to handle.
/// </summary>
public sealed class SessionCoordinator : IDisposable
{
    private readonly WebSocketSignalingServer _server;
    private readonly PairingService _pairing;
    private readonly RateLimiter _messageLimiter;
    private readonly ConnectionStateMachine _state;
    private readonly ConcurrentDictionary<string, ReplayGuard> _replay = new();

    public event EventHandler<MessageReceivedEventArgs>? WebRtcSignalReceived;
    public ConnectionStateMachine State => _state;

    public SessionCoordinator(
        WebSocketSignalingServer server,
        PairingService pairing,
        ConnectionStateMachine? state = null,
        RateLimiter? messageLimiter = null)
    {
        _server = server;
        _pairing = pairing;
        _state = state ?? new ConnectionStateMachine();
        // 60 msgs burst, refill 20/s: generous for signaling, still bounds floods.
        _messageLimiter = messageLimiter ?? new RateLimiter(60, 20);

        _server.MessageReceived += OnMessage;
        _server.ClientDisconnected += OnDisconnected;
    }

    private void OnDisconnected(object? sender, SignalingConnection conn)
    {
        _replay.TryRemove(conn.ConnectionId, out _);
        if (_server.Connections.Count == 0)
            _state.TryTransition(ConnectionState.Disconnected, "peer disconnected");
    }

    private async void OnMessage(object? sender, MessageReceivedEventArgs e)
    {
        var (conn, msg) = (e.Connection, e.Message);
        var ct = CancellationToken.None;
        try
        {
            if (!_messageLimiter.TryAcquire(conn.RemoteKey))
            {
                await Reply(conn, MessageType.Error, new ErrorPayload { Code = "rate_limited", Message = "Slow down." });
                return;
            }

            // Replay/freshness check for anything carrying a nonce (post-pairing traffic).
            if (msg.Nonce > 0)
            {
                var guard = _replay.GetOrAdd(conn.ConnectionId, _ => new ReplayGuard());
                if (!guard.Accept(msg.Nonce, msg.Timestamp))
                {
                    await Reply(conn, MessageType.Error, new ErrorPayload { Code = "replay", Message = "Stale or replayed message." });
                    return;
                }
            }

            switch (msg.MessageType)
            {
                case MessageType.PairRequest:
                    await HandlePair(conn, msg, req: true);
                    break;
                case MessageType.PairConfirm:
                    await HandlePair(conn, msg, req: false);
                    break;
                case MessageType.SessionStart:
                    await HandleSessionStart(conn, msg);
                    break;
                case MessageType.Heartbeat:
                    await HandleHeartbeat(conn, msg);
                    break;
                case MessageType.Offer:
                case MessageType.Answer:
                case MessageType.IceCandidate:
                case MessageType.ReconnectRequest:
                case MessageType.StreamConfig:
                case MessageType.Stats:
                    if (!conn.IsAuthorized)
                    {
                        await Reply(conn, MessageType.Error, new ErrorPayload { Code = "unauthorized", Message = "Pair before streaming." });
                        return;
                    }
                    WebRtcSignalReceived?.Invoke(this, e);
                    break;
                case MessageType.Disconnect:
                    _state.TryTransition(ConnectionState.Disconnected, "client requested");
                    break;
                default:
                    // Unknown-but-valid type: ignore rather than error, for forward-compat.
                    break;
            }
        }
        catch (Exception ex)
        {
            await Reply(conn, MessageType.Error, new ErrorPayload { Code = "internal", Message = "Server error." });
            _ = ex; // logged by transport error handler in host
        }
    }

    private async Task HandlePair(SignalingConnection conn, SignalingMessage msg, bool req)
    {
        string deviceId = msg.DeviceId ?? conn.ConnectionId;
        conn.DeviceId = deviceId;
        _state.TryTransition(ConnectionState.Pairing, "pairing");

        PairStepResult result;
        if (req)
        {
            var payload = msg.PayloadAs<PairRequestPayload>() ?? new PairRequestPayload();
            result = _pairing.HandlePairRequest(conn.RemoteKey, deviceId, payload);
        }
        else
        {
            var payload = msg.PayloadAs<PairConfirmPayload>() ?? new PairConfirmPayload();
            result = _pairing.HandlePairConfirm(conn.RemoteKey, deviceId, payload);
        }

        if (result.Outcome is PairOutcome.Paired or PairOutcome.Reauthenticated)
        {
            conn.IsAuthorized = true;
            _state.TryTransition(ConnectionState.Paired, "paired");
        }

        if (result.Reply is not null)
            await conn.SendAsync(result.Reply, CancellationToken.None);
    }

    private async Task HandleSessionStart(SignalingConnection conn, SignalingMessage msg)
    {
        // session_start must carry a valid token to move a paired device into streaming.
        var payload = msg.PayloadAs<PairSuccessPayload>();
        string deviceId = msg.DeviceId ?? "";
        if (payload is not null && !string.IsNullOrEmpty(deviceId) &&
            _pairing.IsAuthorized(deviceId, payload.Token))
        {
            conn.DeviceId = deviceId;
            conn.IsAuthorized = true;
            _state.TryTransition(ConnectionState.Connecting, "session start");
            await Reply(conn, MessageType.StreamStatus, new StreamStatusPayload { State = "ready" });
        }
        else
        {
            await Reply(conn, MessageType.Error, new ErrorPayload { Code = "unauthorized", Message = "Invalid session token." });
        }
    }

    private async Task HandleHeartbeat(SignalingConnection conn, SignalingMessage msg)
    {
        var payload = msg.PayloadAs<HeartbeatPayload>() ?? new HeartbeatPayload();
        await Reply(conn, MessageType.Heartbeat, new HeartbeatPayload { SentAt = payload.SentAt });
    }

    private static Task Reply<T>(SignalingConnection conn, MessageType type, T payload)
        => conn.SendAsync(SignalingMessage.Create(type, payload, deviceId: conn.DeviceId), CancellationToken.None);

    public void Dispose()
    {
        _server.MessageReceived -= OnMessage;
        _server.ClientDisconnected -= OnDisconnected;
    }
}
