using PhoneCam.Core.Protocol;

namespace PhoneCam.WebRTC;

/// <summary>Pixel layout of a decoded frame delivered by the receiver.</summary>
public enum DecodedPixelFormat { I420, Bgr24, Rgba32 }

/// <summary>
/// A decoded video frame surfaced by the receiver as a managed buffer. The frame
/// pipeline converts it to NV12 for the virtual camera. Do not retain the buffer
/// past the event handler; copy if needed.
/// </summary>
public sealed class DecodedVideoFrame
{
    public required byte[] Data { get; init; }
    public required int Width { get; init; }
    public required int Height { get; init; }
    public DecodedPixelFormat Format { get; init; } = DecodedPixelFormat.I420;
    public long TimestampTicks100Ns { get; init; }
    public int RotationDegrees { get; init; }
}

/// <summary>Live WebRTC statistics for the UI/adaptive controller.</summary>
public sealed record WebRtcStats(
    double RttMs, double JitterMs, double PacketLoss,
    double BitrateKbps, double DecodeFps, long DroppedFrames);

/// <summary>
/// Windows-side WebRTC receiver contract. The concrete implementation
/// (<c>NativeWebRtcReceiver</c>) wraps Google's libwebrtc via a C ABI in
/// native/webrtc and decodes into NV12/D3D11 textures. This interface lets the
/// signaling layer, preview and virtual camera be wired and tested without the
/// native binary. See docs/ARCHITECTURE.md.
/// </summary>
public interface IWebRtcReceiver : IAsyncDisposable
{
    /// <summary>Raised for each decoded frame on the media thread.</summary>
    event EventHandler<DecodedVideoFrame>? FrameDecoded;

    /// <summary>Raised when a local SDP/ICE message must be sent to the phone.</summary>
    event EventHandler<SignalingMessage>? LocalSignal;

    event EventHandler<WebRtcStats>? StatsUpdated;

    /// <summary>Feeds a remote signaling message (offer/ice) into the peer connection.</summary>
    Task HandleRemoteSignalAsync(SignalingMessage message, CancellationToken ct);

    /// <summary>Requests an ICE restart (used by the reconnect state machine).</summary>
    Task RestartIceAsync(CancellationToken ct);

    /// <summary>Sends a control command to the phone over the data channel.</summary>
    Task SendControlAsync(string json, CancellationToken ct);
}
