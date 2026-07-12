namespace PhoneCam.Core.State;

/// <summary>Lifecycle states for a single phone-to-PC session.</summary>
public enum ConnectionState
{
    Idle,
    Discovering,
    Pairing,
    Paired,
    Connecting,
    Negotiating,
    Streaming,
    Reconnecting,
    Disconnected,
    Failed,
}
