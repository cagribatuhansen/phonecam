namespace PhoneCam.VirtualCamera;

/// <summary>
/// Generates monotonically increasing, correctly spaced frame timestamps in
/// 100-ns units for Media Foundation. Handles variable frame arrival by pacing to
/// the nominal frame duration while never emitting a non-increasing timestamp
/// (a duplicate/backwards timestamp makes consumers stutter or drop the frame).
/// </summary>
public sealed class FrameClock
{
    private readonly long _frameDuration100Ns;
    private long _next;

    public FrameClock(int fps)
    {
        if (fps is < 1 or > 240) throw new ArgumentOutOfRangeException(nameof(fps));
        _frameDuration100Ns = 10_000_000L / fps;
    }

    /// <summary>Nominal frame duration in 100-ns units (MFSampleExtension_Duration).</summary>
    public long FrameDuration => _frameDuration100Ns;

    /// <summary>
    /// Returns the timestamp for the next frame given the actual elapsed media time
    /// (100-ns). Snaps forward if we fell behind, but always strictly increases.
    /// </summary>
    public long NextTimestamp(long elapsed100Ns)
    {
        long ts = Math.Max(_next, elapsed100Ns);
        _next = ts + _frameDuration100Ns;
        return ts;
    }

    public void Reset() => _next = 0;
}
