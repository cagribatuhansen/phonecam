namespace PhoneCam.Core.Protocol;

/// <summary>
/// Wire-level constants shared by every PhoneCam component. These values are
/// mirrored in <c>shared/schemas</c> and the mobile clients; keep them in sync.
/// </summary>
public static class ProtocolConstants
{
    /// <summary>Current signaling protocol version. Bump on breaking changes.</summary>
    public const int ProtocolVersion = 1;

    /// <summary>mDNS / DNS-SD service type advertised by the Windows host.</summary>
    public const string ServiceType = "_phonecam._tcp.local";

    /// <summary>Default TCP port for the WebSocket signaling server.</summary>
    public const int DefaultSignalingPort = 43100;

    /// <summary>Default UDP port for broadcast discovery.</summary>
    public const int DefaultDiscoveryPort = 43101;

    /// <summary>Upper bound for a single signaling message (bytes). Guards against memory abuse.</summary>
    public const int MaxMessageBytes = 256 * 1024;

    /// <summary>PIN validity window before a pairing code expires.</summary>
    public static readonly TimeSpan PinLifetime = TimeSpan.FromMinutes(2);

    /// <summary>How long a pairing challenge nonce stays valid.</summary>
    public static readonly TimeSpan ChallengeLifetime = TimeSpan.FromSeconds(30);

    /// <summary>Interval at which heartbeat messages are expected.</summary>
    public static readonly TimeSpan HeartbeatInterval = TimeSpan.FromSeconds(5);

    /// <summary>Connection is considered dead after this many missed heartbeats.</summary>
    public static readonly TimeSpan HeartbeatTimeout = TimeSpan.FromSeconds(15);
}
