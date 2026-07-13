using PhoneCam.Core.Security;
using PhoneCam.Core.Storage;
using PhoneCam.Discovery;
using PhoneCam.Host;
using PhoneCam.Signaling;

// Headless PhoneCam host: runs the local signaling server, LAN discovery and
// pairing. This is the runnable core that the WPF UI, WebRTC receiver and
// virtual camera plug into. It fully exercises Phases 1-2 end to end.

HostConfig config;
try
{
    config = HostConfig.FromArgs(args);
}
catch (Exception ex)
{
    Console.Error.WriteLine($"Configuration error: {ex.Message}");
    return 2;
}

Console.WriteLine("=== PhoneCam Host ===");
Console.WriteLine($"Device name     : {config.DeviceName}");

string primaryIp = NetworkInterfaces.GetPrimaryIp() ?? "127.0.0.1";
var candidates = NetworkInterfaces.GetCandidates();
Console.WriteLine($"Primary LAN IP  : {primaryIp}");
foreach (var c in candidates)
    Console.WriteLine($"  interface     : {c.Ip}  ({c.InterfaceName}{(c.IsWifi ? ", wifi" : "")}{(c.IsVirtual ? ", virtual" : "")})");

// Paired-device storage: DPAPI-encrypted on Windows, in-memory elsewhere.
IPairedDeviceStore store = OperatingSystem.IsWindows()
    ? new DpapiPairedDeviceStore()
    : new InMemoryPairedDeviceStore();

var pairing = new PairingService(store);

WebSocketSignalingServer server;
try
{
    server = new WebSocketSignalingServer(config.SignalingPort, "/ws", config.HostBinding);
    server.Start();
}
catch (Exception ex)
{
    Console.Error.WriteLine($"Failed to start signaling server on port {config.SignalingPort}: {ex.Message}");
    Console.Error.WriteLine("On Windows, binding to all interfaces may require a urlacl or elevation.");
    Console.Error.WriteLine("Try: --binding localhost  (loopback only, for local testing)");
    return 3;
}

using var coordinator = new SessionCoordinator(server, pairing);
coordinator.State.Transitioned += (_, t) =>
    Console.WriteLine($"[state] {t.From} -> {t.To}{(t.Reason is null ? "" : $" ({t.Reason})")}");
server.ClientConnected += (_, c) => Console.WriteLine($"[conn] client connected from {c.RemoteKey}");
server.ClientDisconnected += (_, c) => Console.WriteLine($"[conn] client disconnected ({c.RemoteKey})");
server.TransportError += (_, ex) => Console.Error.WriteLine($"[transport] {ex.GetType().Name}: {ex.Message}");

// --- Media backend: WebRTC receiver -> frame pipeline -> virtual camera ---------
// The receiver answers the phone's offer and decodes VP8; the pipeline converts to
// NV12 and feeds the native virtual camera (if built/registered on this machine).
var receiver = new PhoneCam.WebRTC.SipSorceryWebRtcReceiver();

PhoneCam.VirtualCamera.IVirtualCamera? vcam = null;
PhoneCam.WebRTC.FramePipeline? pipeline = null;
if (OperatingSystem.IsWindows() && PhoneCam.VirtualCamera.NativeVirtualCamera.IsAvailable)
{
    try
    {
        vcam = new PhoneCam.VirtualCamera.NativeVirtualCamera();
        pipeline = new PhoneCam.WebRTC.FramePipeline(vcam, 1280, 720, 30);
        receiver.FrameDecoded += pipeline.OnFrameDecoded;
        Console.WriteLine("[vcam] PhoneCam Virtual Camera active (standby until phone streams).");
    }
    catch (Exception ex)
    {
        Console.Error.WriteLine($"[vcam] could not start virtual camera: {ex.Message}");
    }
}
else
{
    Console.WriteLine("[vcam] native virtual camera not registered; run scripts/install-virtual-camera.ps1. Preview-only mode.");
}

// Bridge signaling <-> WebRTC.
coordinator.WebRtcSignalReceived += async (_, e) =>
{
    try { await receiver.HandleRemoteSignalAsync(e.Message, CancellationToken.None); }
    catch (Exception ex) { Console.Error.WriteLine($"[webrtc] {ex.Message}"); }
};
receiver.LocalSignal += async (_, msg) =>
{
    try
    {
        if (msg.MessageType == PhoneCam.Core.Protocol.MessageType.Answer)
        {
            var sdp = msg.PayloadAs<PhoneCam.Core.Protocol.SdpPayload>()?.Sdp ?? "";
            int cands = sdp.Split('\n').Count(l => l.Contains("typ host"));
            Console.WriteLine($"[webrtc] sending ANSWER with {cands} host candidate(s)");
        }
        await server.BroadcastAsync(msg, CancellationToken.None);
    }
    catch (Exception ex) { Console.Error.WriteLine($"[webrtc] send: {ex.Message}"); }
};
int decodedFrames = 0;
receiver.FrameDecoded += (_, f) =>
{
    if (++decodedFrames % 30 == 0)
        Console.WriteLine($"[webrtc] RECEIVED {decodedFrames} video frames from phone ({f.Width}x{f.Height}) -> virtual camera");
};
receiver.StatsUpdated += (_, _) => Console.WriteLine("[webrtc] peer connection CONNECTED (media flowing)");

string hostId = Guid.NewGuid().ToString("N");
await using var discovery = new UdpDiscoveryResponder(() => new DiscoveryBeacon
{
    DeviceName = config.DeviceName,
    Address = NetworkInterfaces.GetPrimaryIp() ?? primaryIp,
    SignalingPort = config.SignalingPort,
    WsPath = "/ws",
    HostId = hostId,
    AppVersion = "1.0.0",
    PairingRequired = true,
}, config.DiscoveryPort);
discovery.Start();

Console.WriteLine($"Signaling       : ws://{primaryIp}:{config.SignalingPort}/ws");
Console.WriteLine($"Discovery (UDP) : port {config.DiscoveryPort}");
Console.WriteLine();

// Arm a pairing PIN and show it (the GUI renders the QR from this same payload).
string pin = pairing.BeginPairing(config.PinDigits);
var qr = new QrPairingPayload
{
    Host = primaryIp,
    Port = config.SignalingPort,
    Path = "/ws",
    Pin = pin,
    DeviceName = config.DeviceName,
};
Console.WriteLine($"PAIRING PIN     : {pin}   (valid {ProtocolConstants_PinMinutes()} min)");
Console.WriteLine($"QR payload      : {qr.ToJson()}");
Console.WriteLine();
Console.WriteLine("Waiting for a phone to connect. Press Ctrl+C to quit.");

using var quit = new CancellationTokenSource();
Console.CancelKeyPress += (_, e) => { e.Cancel = true; quit.Cancel(); };

try { await Task.Delay(Timeout.Infinite, quit.Token); }
catch (OperationCanceledException) { }

Console.WriteLine("\nShutting down...");
pipeline?.Dispose();
vcam?.Dispose();
await receiver.DisposeAsync();
await server.DisposeAsync();
Console.WriteLine("Stopped cleanly.");
return 0;

static int ProtocolConstants_PinMinutes() =>
    (int)PhoneCam.Core.Protocol.ProtocolConstants.PinLifetime.TotalMinutes;
