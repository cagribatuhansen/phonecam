using System.Collections.Concurrent;
using PhoneCam.VirtualCamera;
using PhoneCam.WebRTC;
using Xunit;

namespace PhoneCam.Tests.VirtualCamera;

public class I420ToNv12Tests
{
    [Fact]
    public void FromI420_CopiesLuma_AndInterleavesChroma()
    {
        int w = 4, h = 2;
        int ySize = w * h;          // 8
        int chroma = ySize / 4;     // 2 each
        var i420 = new byte[ySize + 2 * chroma];
        for (int i = 0; i < ySize; i++) i420[i] = (byte)(i + 1);      // Y = 1..8
        i420[ySize + 0] = 100; i420[ySize + 1] = 101;                 // U
        i420[ySize + chroma + 0] = 200; i420[ySize + chroma + 1] = 201; // V

        var nv12 = Nv12.FromI420(i420, w, h);

        Assert.Equal(Nv12.BufferSize(w, h), nv12.Length);
        for (int i = 0; i < ySize; i++) Assert.Equal((byte)(i + 1), nv12[i]); // Y preserved
        int uv = Nv12.UvPlaneOffset(w, h);
        Assert.Equal(100, nv12[uv + 0]); // U0
        Assert.Equal(200, nv12[uv + 1]); // V0
        Assert.Equal(101, nv12[uv + 2]); // U1
        Assert.Equal(201, nv12[uv + 3]); // V1
    }

    [Fact]
    public void FromI420_TooSmall_Throws()
    {
        Assert.Throws<ArgumentException>(() => Nv12.FromI420(new byte[3], 4, 2));
    }
}

/// <summary>
/// The phone streams portrait (e.g. 720x1280) while the virtual camera advertises a
/// fixed landscape format. These cover the fitting that makes real apps (Discord,
/// Zoom) show a correct picture.
/// </summary>
public class ComposeLetterboxedTests
{
    private static byte[] MakeI420(int w, int h, byte y, byte u, byte v)
    {
        int cw = (w + 1) / 2, ch = (h + 1) / 2;
        var buf = new byte[w * h + 2 * cw * ch];
        buf.AsSpan(0, w * h).Fill(y);
        buf.AsSpan(w * h, cw * ch).Fill(u);
        buf.AsSpan(w * h + cw * ch, cw * ch).Fill(v);
        return buf;
    }

    [Theory]
    [InlineData(720, 1280)]  // portrait, same byte count as 1280x720 (the silent bug)
    [InlineData(540, 960)]   // portrait, different byte count (was rejected outright)
    [InlineData(1280, 720)]  // already matching
    [InlineData(640, 480)]   // 4:3
    public void AlwaysProducesExactTargetBufferSize(int srcW, int srcH)
    {
        var src = MakeI420(srcW, srcH, 200, 90, 240);
        var outBuf = Nv12.ComposeLetterboxed(src, srcW, srcH, 1280, 720);
        Assert.Equal(Nv12.BufferSize(1280, 720), outBuf.Length);
    }

    [Fact]
    public void PortraitSourceIsPillarboxed_EdgesBlack_CentreCarriesImage()
    {
        const int dstW = 1280, dstH = 720;
        var src = MakeI420(720, 1280, 200, 90, 240);
        var outBuf = Nv12.ComposeLetterboxed(src, 720, 1280, dstW, dstH);

        // 720x1280 into 1280x720 -> height-limited: width = 720*720/1280 = 405 -> even 404.
        var (rx, _, rw, _) = Nv12.LetterboxRect(720, 1280, dstW, dstH);
        Assert.True(rw < dstW, "portrait must be pillarboxed, not stretched");

        int midRow = (dstH / 2) * dstW;
        Assert.Equal(16, outBuf[midRow + 2]);                 // left bar is black
        Assert.Equal(16, outBuf[midRow + dstW - 3]);          // right bar is black
        Assert.Equal(200, outBuf[midRow + rx + rw / 2]);      // centre has the image
    }

    [Fact]
    public void ChromaIsInterleavedAndPreservedInTheImageArea()
    {
        const int dstW = 1280, dstH = 720;
        var src = MakeI420(720, 1280, 200, 90, 240);
        var outBuf = Nv12.ComposeLetterboxed(src, 720, 1280, dstW, dstH);

        var (rx, _, rw, _) = Nv12.LetterboxRect(720, 1280, dstW, dstH);
        int uv = Nv12.UvPlaneOffset(dstW, dstH);
        int uvRow = uv + (dstH / 4) * dstW;                    // a row inside the image
        int centre = (rx + rw / 2) & ~1;
        Assert.Equal(90, outBuf[uvRow + centre]);             // U
        Assert.Equal(240, outBuf[uvRow + centre + 1]);        // V
        Assert.Equal(128, outBuf[uv + (dstH / 4) * dstW + 0]); // black bar chroma neutral
    }

    [Fact]
    public void MatchingAspectFillsFullWidth()
    {
        var src = MakeI420(640, 360, 150, 100, 110);
        var outBuf = Nv12.ComposeLetterboxed(src, 640, 360, 1280, 720);
        int midRow = (720 / 2) * 1280;
        Assert.Equal(150, outBuf[midRow + 4]);      // no bars: image reaches the edge
        Assert.Equal(150, outBuf[midRow + 1275]);
    }

    [Fact]
    public void TooSmallSourceBuffer_Throws()
    {
        Assert.Throws<ArgumentException>(
            () => Nv12.ComposeLetterboxed(new byte[10], 720, 1280, 1280, 720));
    }
}

/// <summary>In-memory virtual camera capturing submitted frames for assertions.</summary>
internal sealed class FakeVirtualCamera : IVirtualCamera
{
    public ConcurrentQueue<VideoFrame> Frames { get; } = new();
    public VirtualCameraState State { get; private set; } = VirtualCameraState.Stopped;
    public string DeviceName => "Fake";
    public void Start(int w, int h, int fps) => State = VirtualCameraState.Running;
    public void SubmitFrame(VideoFrame frame) { if (State == VirtualCameraState.Running) Frames.Enqueue(frame); }
    public void Stop() => State = VirtualCameraState.Stopped;
    public void Dispose() => Stop();
}

public class FramePipelineTests
{
    [Fact]
    public void DecodedI420Frame_IsConvertedAndSubmittedAsNv12()
    {
        var cam = new FakeVirtualCamera();
        using var pipeline = new FramePipeline(cam, 4, 2, 30);

        int w = 4, h = 2;
        var i420 = new byte[w * h * 3 / 2];
        for (int i = 0; i < i420.Length; i++) i420[i] = 128;

        pipeline.OnFrameDecoded(null, new DecodedVideoFrame
        {
            Data = i420, Width = w, Height = h, Format = DecodedPixelFormat.I420,
        });

        Assert.True(cam.Frames.TryDequeue(out var frame));
        Assert.Equal(PixelFormat.Nv12, frame!.Format);
        Assert.Equal(Nv12.BufferSize(w, h), frame.Data.Length);
    }

    [Fact]
    public async Task Standby_IsSubmitted_WhenNoLiveFrames()
    {
        var cam = new FakeVirtualCamera();
        using var pipeline = new FramePipeline(cam, 64, 64, 30)
        {
            // default LiveTimeout 500ms; wait past it for standby ticks
        };
        await Task.Delay(900);
        Assert.False(cam.Frames.IsEmpty); // standby frames were pushed
    }
}
