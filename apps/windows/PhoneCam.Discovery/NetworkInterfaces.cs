using System.Net;
using System.Net.NetworkInformation;
using System.Net.Sockets;

namespace PhoneCam.Discovery;

public sealed record LocalAddress(string Ip, string InterfaceName, bool IsWifi, bool IsVirtual);

/// <summary>
/// Enumerates usable LAN IPv4 addresses, ranking real Wi-Fi/Ethernet adapters
/// above virtual ones (Hyper-V, Docker, WSL, VPN, Tailscale) so the host can
/// advertise the address a phone can actually reach.
/// </summary>
public static class NetworkInterfaces
{
    private static readonly string[] VirtualHints =
    {
        "hyper-v", "vethernet", "virtual", "docker", "wsl", "vmware",
        "virtualbox", "tailscale", "zerotier", "tap", "tun", "loopback", "pseudo"
    };

    public static IReadOnlyList<LocalAddress> GetCandidates()
    {
        var results = new List<LocalAddress>();
        foreach (var ni in NetworkInterface.GetAllNetworkInterfaces())
        {
            if (ni.OperationalStatus != OperationalStatus.Up) continue;
            if (ni.NetworkInterfaceType == NetworkInterfaceType.Loopback) continue;

            bool isVirtual = IsVirtual(ni.Name, ni.Description);
            bool isWifi = ni.NetworkInterfaceType is NetworkInterfaceType.Wireless80211;

            foreach (var ua in ni.GetIPProperties().UnicastAddresses)
            {
                if (ua.Address.AddressFamily != AddressFamily.InterNetwork) continue;
                if (IPAddress.IsLoopback(ua.Address)) continue;
                results.Add(new LocalAddress(ua.Address.ToString(), ni.Name, isWifi, isVirtual));
            }
        }

        // Prefer real adapters, then Wi-Fi, for a stable "primary" choice.
        return results
            .OrderBy(a => a.IsVirtual)
            .ThenByDescending(a => a.IsWifi)
            .ToList();
    }

    public static string? GetPrimaryIp() => GetCandidates().FirstOrDefault()?.Ip;

    private static bool IsVirtual(string name, string description)
    {
        string n = (name + " " + description).ToLowerInvariant();
        return VirtualHints.Any(h => n.Contains(h));
    }
}
