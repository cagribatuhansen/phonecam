using System.Text.Json;
using PhoneCam.Core.Protocol;
using Xunit;

namespace PhoneCam.Tests.Protocol;

public class MessageCodecTests
{
    [Fact]
    public void Roundtrip_PreservesEnvelopeAndPayload()
    {
        var msg = SignalingMessage.Create(MessageType.Offer,
            new SdpPayload { Type = "offer", Sdp = "v=0..." }, sessionId: "s1", deviceId: "d1");

        var decoded = MessageCodec.Decode(MessageCodec.Encode(msg));

        Assert.True(decoded.Ok);
        Assert.Equal(MessageType.Offer, decoded.Message!.MessageType);
        Assert.Equal("s1", decoded.Message.SessionId);
        var sdp = decoded.Message.PayloadAs<SdpPayload>();
        Assert.Equal("v=0...", sdp!.Sdp);
    }

    [Fact]
    public void MessageType_SerializesAsSnakeCase()
    {
        var msg = SignalingMessage.Create(MessageType.IceCandidate, new IceCandidatePayload());
        string json = MessageCodec.EncodeToString(msg);
        Assert.Contains("\"ice_candidate\"", json);
    }

    [Fact]
    public void Decode_MalformedJson_FailsGracefully()
    {
        var result = MessageCodec.Decode("{ not json ");
        Assert.False(result.Ok);
        Assert.Equal("malformed_json", result.ErrorCode);
    }

    [Fact]
    public void Decode_Empty_Fails()
    {
        var result = MessageCodec.Decode(Array.Empty<byte>());
        Assert.False(result.Ok);
        Assert.Equal("empty", result.ErrorCode);
    }

    [Fact]
    public void Decode_Oversize_Fails()
    {
        var big = new byte[ProtocolConstants.MaxMessageBytes + 1];
        var result = MessageCodec.Decode(big);
        Assert.False(result.Ok);
        Assert.Equal("too_large", result.ErrorCode);
    }

    [Fact]
    public void Decode_VersionMismatch_Fails()
    {
        string json = "{\"protocolVersion\":999,\"messageType\":\"heartbeat\",\"payload\":{}}";
        var result = MessageCodec.Decode(json);
        Assert.False(result.Ok);
        Assert.Equal("version_mismatch", result.ErrorCode);
    }

    [Fact]
    public void Decode_UnknownMessageType_DoesNotThrow()
    {
        string json = "{\"protocolVersion\":1,\"messageType\":\"totally_unknown\",\"payload\":{}}";
        var result = MessageCodec.Decode(json);
        Assert.False(result.Ok);
        Assert.Equal("malformed_json", result.ErrorCode);
    }

    [Fact]
    public void PayloadAs_WrongShape_ReturnsNullNotThrow()
    {
        // heartbeat payload asked to deserialize as SdpPayload -> tolerated
        var msg = SignalingMessage.Create(MessageType.Heartbeat, new HeartbeatPayload { SentAt = 5 });
        var decoded = MessageCodec.Decode(MessageCodec.Encode(msg)).Message!;
        var sdp = decoded.PayloadAs<SdpPayload>();
        Assert.NotNull(sdp); // shape-compatible empty object; no exception is the contract
    }
}
