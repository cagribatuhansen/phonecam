using PhoneCam.Core.Protocol;
using PhoneCam.WebRTC;
using SIPSorcery.Net;
using SIPSorceryMedia.Abstractions;
using SIPSorceryMedia.Encoders;
using Xunit;

namespace PhoneCam.Tests.Integration;

/// <summary>
/// Verifies the managed WebRTC receive path (docs/ADR/0002): VP8 decode and the
/// offer -> answer signaling glue.
/// </summary>
public class WebRtcReceiverTests
{
    [Fact]
    public void Vp8_EncodeDecode_Roundtrip_PreservesDimensions()
    {
        using var codec = new VpxVideoEncoder();
        const int w = 320, h = 240;
        var i420 = new byte[w * h * 3 / 2];
        // Fill luma with a gradient, chroma neutral.
        for (int i = 0; i < w * h; i++) i420[i] = (byte)(i % 256);
        for (int i = w * h; i < i420.Length; i++) i420[i] = 128;

        byte[] encoded = codec.EncodeVideo(w, h, i420, VideoPixelFormatsEnum.I420, VideoCodecsEnum.VP8);
        Assert.NotNull(encoded);
        Assert.True(encoded.Length > 0);

        var decoded = codec.DecodeVideo(encoded, VideoPixelFormatsEnum.I420, VideoCodecsEnum.VP8).ToList();
        Assert.NotEmpty(decoded);
        Assert.Equal((uint)w, decoded[0].Width);
        Assert.Equal((uint)h, decoded[0].Height);
    }

    [Fact]
    public async Task Receiver_ProducesAnswer_ForRemoteOffer()
    {
        await using var receiver = new SipSorceryWebRtcReceiver();

        SignalingMessage? answer = null;
        var gotAnswer = new TaskCompletionSource();
        receiver.LocalSignal += (_, m) =>
        {
            if (m.MessageType == MessageType.Answer) { answer = m; gotAnswer.TrySetResult(); }
        };

        // A real offerer (mimics the phone): send-only VP8 video.
        var offerer = new RTCPeerConnection(new RTCConfiguration { iceServers = new List<RTCIceServer>() });
        var track = new MediaStreamTrack(
            new List<VideoFormat> { new VideoFormat(VideoCodecsEnum.VP8, 96) },
            MediaStreamStatusEnum.SendOnly);
        offerer.addTrack(track);
        var offer = offerer.createOffer(null);
        await offerer.setLocalDescription(offer);

        await receiver.HandleRemoteSignalAsync(
            SignalingMessage.Create(MessageType.Offer, new SdpPayload { Type = "offer", Sdp = offer.sdp }),
            CancellationToken.None);

        await gotAnswer.Task.WaitAsync(TimeSpan.FromSeconds(5));
        Assert.NotNull(answer);
        var sdp = answer!.PayloadAs<SdpPayload>();
        Assert.Equal("answer", sdp!.Type);
        Assert.Contains("m=video", sdp.Sdp);

        offerer.Close("done");
    }
}
