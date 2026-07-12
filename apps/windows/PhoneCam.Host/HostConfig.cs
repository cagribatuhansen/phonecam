using PhoneCam.Core.Protocol;

namespace PhoneCam.Host;

/// <summary>Validated runtime configuration for the headless host.</summary>
public sealed class HostConfig
{
    public int SignalingPort { get; init; } = ProtocolConstants.DefaultSignalingPort;
    public int DiscoveryPort { get; init; } = ProtocolConstants.DefaultDiscoveryPort;
    public string DeviceName { get; init; } = Environment.MachineName;
    public string HostBinding { get; init; } = "+";
    public int PinDigits { get; init; } = 6;

    public static HostConfig FromArgs(string[] args)
    {
        int signaling = ProtocolConstants.DefaultSignalingPort;
        int discovery = ProtocolConstants.DefaultDiscoveryPort;
        string binding = "+";
        string name = Environment.MachineName;

        for (int i = 0; i < args.Length - 1; i++)
        {
            switch (args[i])
            {
                case "--port": int.TryParse(args[i + 1], out signaling); break;
                case "--discovery-port": int.TryParse(args[i + 1], out discovery); break;
                case "--binding": binding = args[i + 1]; break;
                case "--name": name = args[i + 1]; break;
            }
        }

        Validate(signaling, discovery);
        return new HostConfig
        {
            SignalingPort = signaling,
            DiscoveryPort = discovery,
            HostBinding = binding,
            DeviceName = name,
        };
    }

    private static void Validate(int signaling, int discovery)
    {
        if (signaling is < 1024 or > 65535)
            throw new ArgumentOutOfRangeException(nameof(signaling), "Signaling port must be 1024-65535.");
        if (discovery is < 1024 or > 65535)
            throw new ArgumentOutOfRangeException(nameof(discovery), "Discovery port must be 1024-65535.");
        if (signaling == discovery)
            throw new ArgumentException("Signaling and discovery ports must differ.");
    }
}
