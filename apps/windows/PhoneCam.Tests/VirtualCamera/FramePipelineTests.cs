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
