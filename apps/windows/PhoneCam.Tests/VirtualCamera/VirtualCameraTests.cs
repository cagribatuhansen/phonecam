using PhoneCam.VirtualCamera;
using Xunit;

namespace PhoneCam.Tests.VirtualCamera;

public class Nv12Tests
{
    [Fact]
    public void BufferSize_IsYPlanePlusHalf()
    {
        Assert.Equal(1280 * 720 * 3 / 2, Nv12.BufferSize(1280, 720));
    }

    [Theory]
    [InlineData(1281, 720)]
    [InlineData(1280, 721)]
    [InlineData(0, 0)]
    public void OddOrZeroDimensions_Throw(int w, int h)
    {
        Assert.Throws<ArgumentException>(() => Nv12.BufferSize(w, h));
    }

    [Fact]
    public void WhitePixel_MapsToHighLuma()
    {
        int w = 2, h = 2;
        var rgba = new byte[w * h * 4];
        for (int i = 0; i < rgba.Length; i += 4) { rgba[i] = 255; rgba[i + 1] = 255; rgba[i + 2] = 255; rgba[i + 3] = 255; }
        var nv12 = Nv12.FromRgba32(rgba, w, h);
        // White -> Y ~235 (limited range).
        Assert.InRange(nv12[0], 230, 236);
        // Chroma neutral ~128.
        int uv = Nv12.UvPlaneOffset(w, h);
        Assert.InRange(nv12[uv], 126, 130);
        Assert.InRange(nv12[uv + 1], 126, 130);
    }

    [Fact]
    public void BlackPixel_MapsToLowLuma()
    {
        int w = 2, h = 2;
        var rgba = new byte[w * h * 4]; // all zero + alpha irrelevant
        var nv12 = Nv12.FromRgba32(rgba, w, h);
        Assert.InRange(nv12[0], 15, 17); // Y ~16
    }

    [Theory]
    [InlineData(1920, 1080, 1280, 720, 1280, 720)] // same aspect -> fills
    [InlineData(1000, 1000, 1280, 720, 720, 720)]  // square into 16:9 -> pillarbox
    public void Letterbox_PreservesAspect(int sw, int sh, int tw, int th, int ew, int eh)
    {
        var (_, _, w, h) = Nv12.LetterboxRect(sw, sh, tw, th);
        Assert.Equal(ew, w);
        Assert.Equal(eh, h);
    }
}

public class StandbyFrameTests
{
    [Fact]
    public void Render_ProducesCorrectlySizedNv12()
    {
        var gen = new StandbyFrameGenerator(1280, 720);
        var frame = gen.Render(0.0);
        Assert.Equal(Nv12.BufferSize(1280, 720), frame.Length);
    }

    [Fact]
    public void Render_IsAnimated_FramesDiffer()
    {
        var gen = new StandbyFrameGenerator(320, 240);
        var a = gen.Render(0.1);
        var b = gen.Render(0.6);
        Assert.False(a.AsSpan().SequenceEqual(b)); // moving highlight band
    }

    [Fact]
    public void Chroma_IsNeutralGray()
    {
        var gen = new StandbyFrameGenerator(64, 64);
        var f = gen.Render(0.0);
        int uv = Nv12.UvPlaneOffset(64, 64);
        for (int i = uv; i < f.Length; i++) Assert.Equal(128, f[i]);
    }
}

public class FrameClockTests
{
    [Fact]
    public void Timestamps_StrictlyIncrease_EvenWhenElapsedStalls()
    {
        var clock = new FrameClock(30);
        long t0 = clock.NextTimestamp(0);
        long t1 = clock.NextTimestamp(0);   // elapsed did not advance
        long t2 = clock.NextTimestamp(0);
        Assert.True(t1 > t0);
        Assert.True(t2 > t1);
    }

    [Fact]
    public void FrameDuration_MatchesFps()
    {
        Assert.Equal(10_000_000L / 30, new FrameClock(30).FrameDuration);
        Assert.Equal(10_000_000L / 60, new FrameClock(60).FrameDuration);
    }

    [Fact]
    public void SnapsForward_WhenBehind()
    {
        var clock = new FrameClock(30);
        clock.NextTimestamp(0);
        long jumped = clock.NextTimestamp(5_000_000); // big elapsed jump
        Assert.Equal(5_000_000, jumped);
    }

    [Theory]
    [InlineData(0)]
    [InlineData(500)]
    public void InvalidFps_Throws(int fps)
    {
        Assert.Throws<ArgumentOutOfRangeException>(() => new FrameClock(fps));
    }
}
