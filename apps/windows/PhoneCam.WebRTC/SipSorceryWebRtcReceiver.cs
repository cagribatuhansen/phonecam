using System.Net;
using PhoneCam.Core.Protocol;
using SIPSorcery.Net;
using SIPSorceryMedia.Abstractions;
using SIPSorceryMedia.Encoders;

namespace PhoneCam.WebRTC;

/// <summary>
/// Managed WebRTC receiver (see docs/ADR/0002). Answers the phone's offer, receives
/// a VP8 video track over DTLS-SRTP, decodes to I420 with libvpx and raises
/// <see cref="FrameDecoded"/>. LAN-optimized: no STUN/TURN, host candidates only,
/// trickle ICE. The phone is the offerer; this side answers.
/// </summary>
public sealed class SipSorceryWebRtcReceiver : IWebRtcReceiver
{
    private readonly object _gate = new();
    private RTCPeerConnection? _pc;
    private readonly VpxVideoEncoder _vp8 = new();
    private RTCDataChannel? _control;

    public event EventHandler<DecodedVideoFrame>? FrameDecoded;
    public event EventHandler<SignalingMessage>? LocalSignal;
    public event EventHandler<WebRtcStats>? StatsUpdated;

    private RTCPeerConnection EnsurePeer()
    {
        lock (_gate)
        {
            if (_pc is not null) return _pc;

            // Empty ICE servers => host candidates only (LAN, no TURN).
            var config = new RTCConfiguration { iceServers = new List<RTCIceServer>() };
            var pc = new RTCPeerConnection(config);

            // Receive-only VP8 video track.
            var format = new VideoFormat(VideoCodecsEnum.VP8, 96);
            var track = new MediaStreamTrack(new List<VideoFormat> { format }, MediaStreamStatusEnum.RecvOnly);
            pc.addTrack(track);

            pc.OnVideoFrameReceived += OnEncodedFrame;

            pc.onicecandidate += cand =>
            {
                if (cand is null) return;
                LocalSignal?.Invoke(this, SignalingMessage.Create(MessageType.IceCandidate,
                    new IceCandidatePayload
                    {
                        Candidate = cand.candidate,
                        SdpMid = cand.sdpMid,
                        SdpMLineIndex = cand.sdpMLineIndex,
                    }));
            };

            pc.onconnectionstatechange += state =>
            {
                if (state == RTCPeerConnectionState.connected)
                    _ = PublishStatsLoop();
            };

            pc.ondatachannel += dc => { _control = dc; };

            _pc = pc;
            return pc;
        }
    }

    private void OnEncodedFrame(IPEndPoint remote, uint timestamp, byte[] frame, VideoFormat format)
    {
        try
        {
            // NOTE: VpxVideoEncoder.DecodeVideo ignores the requested pixel format and
            // always returns packed BGR24 (verified: Sample.Length == W*H*3 for every
            // resolution). Treating it as I420 produced a garbled rainbow image.
            foreach (var img in _vp8.DecodeVideo(frame, VideoPixelFormatsEnum.Bgr, format.Codec))
            {
                int w = (int)img.Width, h = (int)img.Height;
                if (img.Sample is null || img.Sample.Length < w * h * 3)
                    continue; // unexpected layout: skip rather than render garbage

                FrameDecoded?.Invoke(this, new DecodedVideoFrame
                {
                    Data = img.Sample,
                    Width = w,
                    Height = h,
                    Format = DecodedPixelFormat.Bgr24,
                    TimestampTicks100Ns = timestamp * 1000L, // 90kHz -> approx 100ns handled downstream
                });
            }
        }
        catch
        {
            // A single corrupt frame must not tear down the stream.
        }
    }

    public async Task HandleRemoteSignalAsync(SignalingMessage message, CancellationToken ct)
    {
        var pc = EnsurePeer();
        switch (message.MessageType)
        {
            case MessageType.Offer:
            {
                var sdp = message.PayloadAs<SdpPayload>();
                if (sdp is null) return;
                var result = pc.setRemoteDescription(new RTCSessionDescriptionInit
                {
                    type = RTCSdpType.offer,
                    sdp = sdp.Sdp,
                });
                if (result != SetDescriptionResultEnum.OK) return;

                var answer = pc.createAnswer(null);
                await pc.setLocalDescription(answer).ConfigureAwait(false);

                // Gather host candidates BEFORE sending the answer so they are embedded
                // in the SDP. The phone runs non-trickle (it skips addIceCandidate to
                // avoid a flutter_webrtc native crash on x86_64 emulators), so it can
                // only connect using candidates carried in the answer SDP.
                var sw = System.Diagnostics.Stopwatch.StartNew();
                while (pc.iceGatheringState != RTCIceGatheringState.complete && sw.ElapsedMilliseconds < 2000)
                    await Task.Delay(100, ct).ConfigureAwait(false);

                string answerSdp = pc.localDescription?.sdp?.ToString() ?? answer.sdp;
                LocalSignal?.Invoke(this, SignalingMessage.Create(MessageType.Answer,
                    new SdpPayload { Type = "answer", Sdp = answerSdp }));
                break;
            }
            case MessageType.IceCandidate:
            {
                var ice = message.PayloadAs<IceCandidatePayload>();
                if (ice is null || string.IsNullOrEmpty(ice.Candidate)) return;
                pc.addIceCandidate(new RTCIceCandidateInit
                {
                    candidate = ice.Candidate,
                    sdpMid = ice.SdpMid,
                    sdpMLineIndex = (ushort)ice.SdpMLineIndex,
                });
                break;
            }
        }
    }

    public Task RestartIceAsync(CancellationToken ct)
    {
        lock (_gate) _pc?.restartIce();
        return Task.CompletedTask;
    }

    public Task SendControlAsync(string json, CancellationToken ct)
    {
        _control?.send(json);
        return Task.CompletedTask;
    }

    private async Task PublishStatsLoop()
    {
        var pc = _pc;
        if (pc is null) return;
        while (pc.connectionState == RTCPeerConnectionState.connected)
        {
            StatsUpdated?.Invoke(this, new WebRtcStats(0, 0, 0, 0, 0, 0));
            await Task.Delay(1000).ConfigureAwait(false);
        }
    }

    public ValueTask DisposeAsync()
    {
        lock (_gate)
        {
            _pc?.Close("disposed");
            _pc = null;
        }
        _vp8.Dispose();
        return ValueTask.CompletedTask;
    }
}
