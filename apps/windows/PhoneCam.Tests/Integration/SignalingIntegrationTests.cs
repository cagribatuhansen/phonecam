using System.Net.WebSockets;
using PhoneCam.Core.Protocol;
using PhoneCam.Core.Security;
using PhoneCam.Core.Storage;
using PhoneCam.Signaling;
using Xunit;

namespace PhoneCam.Tests.Integration;

/// <summary>
/// End-to-end signaling tests: a real ClientWebSocket connects to the host over
/// loopback and drives the pairing + authorization handshake.
/// </summary>
public class SignalingIntegrationTests : IAsyncLifetime
{
    private WebSocketSignalingServer _server = null!;
    private SessionCoordinator _coordinator = null!;
    private PairingService _pairing = null!;
    private int _port;

    public Task InitializeAsync()
    {
        _port = 45300 + Random.Shared.Next(0, 400);
        _server = new WebSocketSignalingServer(_port, "/ws", hostBinding: "localhost");
        _pairing = new PairingService(new InMemoryPairedDeviceStore());
        _coordinator = new SessionCoordinator(_server, _pairing);
        _server.Start();
        return Task.CompletedTask;
    }

    public async Task DisposeAsync()
    {
        _coordinator.Dispose();
        await _server.DisposeAsync();
    }

    private async Task<ClientWebSocket> ConnectAsync()
    {
        var ws = new ClientWebSocket();
        await ws.ConnectAsync(new Uri($"ws://localhost:{_port}/ws"), CancellationToken.None);
        return ws;
    }

    private static async Task SendAsync(ClientWebSocket ws, SignalingMessage m)
        => await ws.SendAsync(MessageCodec.Encode(m), WebSocketMessageType.Text, true, CancellationToken.None);

    private static async Task<SignalingMessage> ReceiveAsync(ClientWebSocket ws)
    {
        var buf = new byte[16384];
        var result = await ws.ReceiveAsync(buf, CancellationToken.None);
        var decoded = MessageCodec.Decode(buf.AsSpan(0, result.Count));
        Assert.True(decoded.Ok, decoded.ErrorMessage);
        return decoded.Message!;
    }

    [Fact]
    public async Task FullPairingHandshake_OverWebSocket()
    {
        string pin = _pairing.BeginPairing();
        using var ws = await ConnectAsync();

        await SendAsync(ws, SignalingMessage.Create(MessageType.PairRequest,
            new PairRequestPayload { DeviceName = "Pixel", Platform = "android" }, deviceId: "dev-ws-1"));

        var challengeMsg = await ReceiveAsync(ws);
        Assert.Equal(MessageType.PairChallenge, challengeMsg.MessageType);
        var challenge = challengeMsg.PayloadAs<PairChallengePayload>()!.Challenge;

        string proof = PairingCrypto.ComputeProof(pin, challenge);
        await SendAsync(ws, SignalingMessage.Create(MessageType.PairConfirm,
            new PairConfirmPayload { Proof = proof }, deviceId: "dev-ws-1"));

        var successMsg = await ReceiveAsync(ws);
        Assert.Equal(MessageType.PairSuccess, successMsg.MessageType);
        Assert.False(string.IsNullOrEmpty(successMsg.PayloadAs<PairSuccessPayload>()!.Token));
    }

    [Fact]
    public async Task UnauthorizedOffer_IsRejected()
    {
        using var ws = await ConnectAsync();
        await SendAsync(ws, SignalingMessage.Create(MessageType.Offer,
            new SdpPayload { Type = "offer", Sdp = "x" }, deviceId: "intruder"));

        var reply = await ReceiveAsync(ws);
        Assert.Equal(MessageType.Error, reply.MessageType);
        Assert.Equal("unauthorized", reply.PayloadAs<ErrorPayload>()!.Code);
    }

    [Fact]
    public async Task MalformedMessage_DoesNotCrashServer_AndReturnsError()
    {
        using var ws = await ConnectAsync();
        await ws.SendAsync("{ garbage "u8.ToArray(), WebSocketMessageType.Text, true, CancellationToken.None);

        var reply = await ReceiveAsync(ws);
        Assert.Equal(MessageType.Error, reply.MessageType);

        // Server still responsive after bad input.
        string pin = _pairing.BeginPairing();
        await SendAsync(ws, SignalingMessage.Create(MessageType.PairRequest,
            new PairRequestPayload(), deviceId: "dev-after-garbage"));
        var challenge = await ReceiveAsync(ws);
        Assert.Equal(MessageType.PairChallenge, challenge.MessageType);
        _ = pin;
    }

    [Fact]
    public async Task Heartbeat_IsEchoed()
    {
        using var ws = await ConnectAsync();
        await SendAsync(ws, SignalingMessage.Create(MessageType.Heartbeat,
            new HeartbeatPayload { SentAt = 12345 }, deviceId: "d"));
        var reply = await ReceiveAsync(ws);
        Assert.Equal(MessageType.Heartbeat, reply.MessageType);
        Assert.Equal(12345, reply.PayloadAs<HeartbeatPayload>()!.SentAt);
    }

    [Fact]
    public async Task AuthorizedPeer_OfferReachesWebRtcLayer()
    {
        SignalingMessage? forwarded = null;
        var gate = new TaskCompletionSource();
        _coordinator.WebRtcSignalReceived += (_, e) => { forwarded = e.Message; gate.TrySetResult(); };

        // Pair first.
        string pin = _pairing.BeginPairing();
        using var ws = await ConnectAsync();
        await SendAsync(ws, SignalingMessage.Create(MessageType.PairRequest, new PairRequestPayload(), deviceId: "peer"));
        var challenge = (await ReceiveAsync(ws)).PayloadAs<PairChallengePayload>()!.Challenge;
        await SendAsync(ws, SignalingMessage.Create(MessageType.PairConfirm,
            new PairConfirmPayload { Proof = PairingCrypto.ComputeProof(pin, challenge) }, deviceId: "peer"));
        await ReceiveAsync(ws); // pair_success

        // Now send an offer; it must reach the media layer.
        await SendAsync(ws, SignalingMessage.Create(MessageType.Offer,
            new SdpPayload { Type = "offer", Sdp = "v=0" }, deviceId: "peer"));

        await gate.Task.WaitAsync(TimeSpan.FromSeconds(3));
        Assert.NotNull(forwarded);
        Assert.Equal(MessageType.Offer, forwarded!.MessageType);
    }
}
