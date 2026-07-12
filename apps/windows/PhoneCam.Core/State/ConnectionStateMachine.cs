namespace PhoneCam.Core.State;

/// <summary>Raised whenever the machine transitions between states.</summary>
public sealed record StateTransition(ConnectionState From, ConnectionState To, string? Reason);

/// <summary>
/// Central, thread-safe connection state machine. All session lifecycle changes
/// flow through here so the UI, WebRTC layer and reconnect logic observe a
/// single source of truth. Invalid transitions are rejected rather than throwing.
/// </summary>
public sealed class ConnectionStateMachine
{
    private static readonly IReadOnlyDictionary<ConnectionState, ConnectionState[]> Allowed =
        new Dictionary<ConnectionState, ConnectionState[]>
        {
            [ConnectionState.Idle] = new[] { ConnectionState.Discovering, ConnectionState.Connecting, ConnectionState.Failed },
            [ConnectionState.Discovering] = new[] { ConnectionState.Pairing, ConnectionState.Connecting, ConnectionState.Idle, ConnectionState.Failed },
            [ConnectionState.Pairing] = new[] { ConnectionState.Paired, ConnectionState.Idle, ConnectionState.Failed },
            [ConnectionState.Paired] = new[] { ConnectionState.Connecting, ConnectionState.Idle, ConnectionState.Failed },
            [ConnectionState.Connecting] = new[] { ConnectionState.Negotiating, ConnectionState.Reconnecting, ConnectionState.Failed, ConnectionState.Idle },
            [ConnectionState.Negotiating] = new[] { ConnectionState.Streaming, ConnectionState.Reconnecting, ConnectionState.Failed, ConnectionState.Idle },
            [ConnectionState.Streaming] = new[] { ConnectionState.Reconnecting, ConnectionState.Disconnected, ConnectionState.Idle, ConnectionState.Failed },
            [ConnectionState.Reconnecting] = new[] { ConnectionState.Negotiating, ConnectionState.Streaming, ConnectionState.Disconnected, ConnectionState.Failed, ConnectionState.Idle },
            [ConnectionState.Disconnected] = new[] { ConnectionState.Connecting, ConnectionState.Reconnecting, ConnectionState.Idle, ConnectionState.Failed },
            [ConnectionState.Failed] = new[] { ConnectionState.Idle, ConnectionState.Connecting },
        };

    private readonly object _gate = new();
    private ConnectionState _state = ConnectionState.Idle;

    public ConnectionState Current
    {
        get { lock (_gate) return _state; }
    }

    public event EventHandler<StateTransition>? Transitioned;

    public static bool CanTransition(ConnectionState from, ConnectionState to)
        => from == to || (Allowed.TryGetValue(from, out var next) && Array.IndexOf(next, to) >= 0);

    /// <summary>
    /// Attempts a transition. Returns true if it happened (idempotent self-transitions
    /// return true but raise no event). Returns false for disallowed transitions.
    /// </summary>
    public bool TryTransition(ConnectionState to, string? reason = null)
    {
        StateTransition? transition = null;
        lock (_gate)
        {
            if (_state == to)
                return true;
            if (!CanTransition(_state, to))
                return false;
            transition = new StateTransition(_state, to, reason);
            _state = to;
        }
        Transitioned?.Invoke(this, transition);
        return true;
    }

    /// <summary>Forces a state without validation (used only for hard resets/tests).</summary>
    public void Reset(ConnectionState to = ConnectionState.Idle)
    {
        StateTransition transition;
        lock (_gate)
        {
            transition = new StateTransition(_state, to, "reset");
            _state = to;
        }
        Transitioned?.Invoke(this, transition);
    }
}
