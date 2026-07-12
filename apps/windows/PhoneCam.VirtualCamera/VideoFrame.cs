namespace PhoneCam.VirtualCamera;

/// <summary>Pixel layout of a raw video frame.</summary>
public enum PixelFormat { Nv12, Rgba32, I420 }

/// <summary>How to fit a source frame into a target aspect ratio.</summary>
public enum ScalingMode { Letterbox, Crop, Stretch }

/// <summary>
/// A decoded video frame. Buffers are pooled by the pipeline; do not hold a
/// reference beyond the callback. Timestamps are in 100-ns units (MF-compatible).
/// </summary>
public sealed class VideoFrame
{
    public required byte[] Data { get; init; }
    public required int Width { get; init; }
    public required int Height { get; init; }
    public PixelFormat Format { get; init; } = PixelFormat.Nv12;
    public long TimestampTicks100Ns { get; init; }
    public int RotationDegrees { get; init; }
    public bool Mirror { get; init; }
}
