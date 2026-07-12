using System.Net;
using System.Net.Sockets;
using System.Text.Json;
using PhoneCam.Core.Protocol;

namespace PhoneCam.Discovery;

/// <summary>
/// Client-side discovery used by the desktop test harness and mirrored by the
/// mobile clients: broadcasts a probe and collects beacons for a short window.
/// Deduplicates hosts by <c>hostId</c>.
/// </summary>
public sealed class UdpDiscoveryClient
{
    private readonly int _port;

    public UdpDiscoveryClient(int port = ProtocolConstants.DefaultDiscoveryPort) => _port = port;

    public async Task<IReadOnlyList<DiscoveryBeacon>> DiscoverAsync(TimeSpan timeout, CancellationToken ct = default)
    {
        using var udp = new UdpClient(AddressFamily.InterNetwork);
        udp.Client.SetSocketOption(SocketOptionLevel.Socket, SocketOptionName.ReuseAddress, true);
        udp.Client.Bind(new IPEndPoint(IPAddress.Any, 0));
        udp.EnableBroadcast = true;

        byte[] probe = JsonSerializer.SerializeToUtf8Bytes(new DiscoveryProbe());
        var broadcast = new IPEndPoint(IPAddress.Broadcast, _port);
        await udp.SendAsync(probe, broadcast, ct).ConfigureAwait(false);

        var found = new Dictionary<string, DiscoveryBeacon>();
        using var timeoutCts = CancellationTokenSource.CreateLinkedTokenSource(ct);
        timeoutCts.CancelAfter(timeout);

        try
        {
            while (!timeoutCts.IsCancellationRequested)
            {
                UdpReceiveResult result = await udp.ReceiveAsync(timeoutCts.Token).ConfigureAwait(false);
                var beacon = TryParse(result.Buffer);
                if (beacon is null || !string.Equals(beacon.Service, "phonecam", StringComparison.OrdinalIgnoreCase))
                    continue;
                if (string.IsNullOrEmpty(beacon.Address))
                    beacon.Address = result.RemoteEndPoint.Address.ToString();
                found[string.IsNullOrEmpty(beacon.HostId) ? beacon.Address : beacon.HostId] = beacon;
            }
        }
        catch (OperationCanceledException) { /* window elapsed */ }
        catch (SocketException) { }

        return found.Values.ToList();
    }

    private static DiscoveryBeacon? TryParse(byte[] data)
    {
        try { return JsonSerializer.Deserialize<DiscoveryBeacon>(data); }
        catch (JsonException) { return null; }
    }
}
