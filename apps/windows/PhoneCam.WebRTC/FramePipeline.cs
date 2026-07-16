using PhoneCam.VirtualCamera;

namespace PhoneCam.WebRTC;

/// <summary>
/// Connects the WebRTC receiver to the virtual camera: decoded I420 frames are
/// converted to NV12 and submitted. When no live frame has arrived recently, an
/// animated standby frame is pushed instead, so the camera never freezes on the
/// last frame or goes stale. Owns no threads beyond a lightweight standby timer.
/// </summary>
public sealed class FramePipeline : IDisposable
{
    private readonly IVirtualCamera _camera;
    private readonly StandbyFrameGenerator _standby;
    private readonly Timer _standbyTimer;
    private readonly object _gate = new();
    private readonly int _outWidth;
    private readonly int _outHeight;

    private long _lastLiveFrameTicks;
    private double _standbyPhase;
    private volatile bool _running;

    /// <summary>How long without a live frame before falling back to standby.</summary>
    public TimeSpan LiveTimeout { get; init; } = TimeSpan.FromMilliseconds(500);

    public FramePipeline(IVirtualCamera camera, int width = 1280, int height = 720, int fps = 30)
    {
        _camera = camera;
        _outWidth = width;
        _outHeight = height;
        _standby = new StandbyFrameGenerator(width, height);
        _camera.Start(width, height, fps);
        _running = true;
        // Standby cadence at the target fps; skipped while live frames flow.
        var period = TimeSpan.FromMilliseconds(1000.0 / Math.Max(1, fps));
        _standbyTimer = new Timer(_ => PushStandbyIfIdle(), null, period, period);
    }

    /// <summary>Hook this to <see cref="IWebRtcReceiver.FrameDecoded"/>.</summary>
    public void OnFrameDecoded(object? sender, DecodedVideoFrame frame)
    {
        if (!_running) return;
        try
        {
            // The virtual camera advertises ONE fixed format, but the phone can send a
            // different resolution/orientation (e.g. 720x1280 portrait) and can change
            // it mid-stream. Always fit the frame to the camera's format, preserving
            // aspect ratio (letter/pillar-box). Submitting the raw frame instead would
            // be rejected (wrong byte count) or rendered with wrong geometry.
            byte[] nv12 = frame.Format switch
            {
                // The VP8 decoder emits BGR24 — this is the live WebRTC path.
                DecodedPixelFormat.Bgr24 =>
                    Nv12.ComposeLetterboxedFromBgr24(frame.Data, frame.Width, frame.Height, _outWidth, _outHeight),
                DecodedPixelFormat.I420 =>
                    Nv12.ComposeLetterboxed(frame.Data, frame.Width, frame.Height, _outWidth, _outHeight),
                DecodedPixelFormat.Rgba32 =>
                    Nv12.FromRgba32(frame.Data, frame.Width, frame.Height),
                _ => throw new NotSupportedException($"Unsupported decoded format {frame.Format}."),
            };
            lock (_gate) _lastLiveFrameTicks = Environment.TickCount64;
            _camera.SubmitFrame(new VideoFrame
            {
                Data = nv12,
                Width = _outWidth,
                Height = _outHeight,
                Format = PixelFormat.Nv12,
                RotationDegrees = frame.RotationDegrees,
            });
        }
        catch (ArgumentException)
        {
            // Malformed/short frame from a decoder hiccup: skip, keep the stream alive.
        }
    }

    private void PushStandbyIfIdle()
    {
        if (!_running) return;
        long idleMs;
        lock (_gate) idleMs = Environment.TickCount64 - _lastLiveFrameTicks;
        if (idleMs < LiveTimeout.TotalMilliseconds) return; // live frames are flowing

        _standbyPhase += 0.02;
        byte[] nv12 = _standby.Render(_standbyPhase);
        _camera.SubmitFrame(new VideoFrame
        {
            Data = nv12,
            Width = _standby.Width,
            Height = _standby.Height,
            Format = PixelFormat.Nv12,
        });
    }

    public void Dispose()
    {
        _running = false;
        _standbyTimer.Dispose();
        _camera.Stop();
    }
}
