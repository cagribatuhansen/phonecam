using System.Net;
using System.Net.Sockets;
using System.Text.Json;
using PhoneCam.Core.Protocol;

namespace PhoneCam.Discovery;

/// <summary>
/// Host-side discovery service. Listens on a UDP port for <see cref="DiscoveryProbe"/>
/// broadcasts from phones and replies (unicast) with a <see cref="DiscoveryBeacon"/>.
/// Zero external dependencies; works on any LAN without a DNS-SD stack. See
/// docs/ARCHITECTURE.md for the mDNS/Bonjour path used for Apple-native discovery.
/// </summary>
public sealed class UdpDiscoveryResponder : IAsyncDisposable
{
    private readonly UdpClient _udp;
    private readonly Func<DiscoveryBeacon> _beaconFactory;
    private readonly CancellationTokenSource _cts = new();
    private Task? _loop;

    public int Port { get; }

    public UdpDiscoveryResponder(Func<DiscoveryBeacon> beaconFactory, int port = ProtocolConstants.DefaultDiscoveryPort)
    {
        Port = port;
        _beaconFactory = beaconFactory;
        _udp = new UdpClient(AddressFamily.InterNetwork);
        _udp.Client.SetSocketOption(SocketOptionLevel.Socket, SocketOptionName.ReuseAddress, true);
        _udp.Client.Bind(new IPEndPoint(IPAddress.Any, port));
        _udp.EnableBroadcast = true;
    }

    public void Start() => _loop = Task.Run(() => LoopAsync(_cts.Token));

    private async Task LoopAsync(CancellationToken ct)
    {
        while (!ct.IsCancellationRequested)
        {
            UdpReceiveResult result;
            try
            {
                result = await _udp.ReceiveAsync(ct).ConfigureAwait(false);
            }
            catch (Exception ex) when (ex is OperationCanceledException or ObjectDisposedException or SocketException)
            {
                break;
            }

            DiscoveryProbe? probe = TryParse(result.Buffer);
            if (probe is null || !string.Equals(probe.Service, "phonecam", StringComparison.OrdinalIgnoreCase))
                continue;

            try
            {
                var beacon = _beaconFactory();
                byte[] reply = JsonSerializer.SerializeToUtf8Bytes(beacon);
                await _udp.SendAsync(reply, result.RemoteEndPoint, ct).ConfigureAwait(false);
            }
            catch (Exception ex) when (ex is SocketException or ObjectDisposedException)
            {
                // Best-effort reply; the phone will retry its probe.
            }
        }
    }

    private static DiscoveryProbe? TryParse(byte[] data)
    {
        try { return JsonSerializer.Deserialize<DiscoveryProbe>(data); }
        catch (JsonException) { return null; }
    }

    public async ValueTask DisposeAsync()
    {
        _cts.Cancel();
        _udp.Dispose();
        if (_loop is not null)
        {
            try { await _loop.ConfigureAwait(false); } catch (OperationCanceledException) { }
        }
        _cts.Dispose();
    }
}
