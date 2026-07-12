namespace PhoneCam.Core.State;

/// <summary>
/// Exponential backoff with full jitter and a hard attempt cap. Used by the
/// reconnect loop so a persistently unreachable peer does not spin forever.
/// </summary>
public sealed class ReconnectBackoff
{
    private readonly TimeSpan _base;
    private readonly TimeSpan _max;
    private readonly int _maxAttempts;
    private readonly Random _rng;
    private int _attempt;

    public ReconnectBackoff(
        TimeSpan? baseDelay = null,
        TimeSpan? maxDelay = null,
        int maxAttempts = 10,
        Random? rng = null)
    {
        _base = baseDelay ?? TimeSpan.FromMilliseconds(500);
        _max = maxDelay ?? TimeSpan.FromSeconds(30);
        _maxAttempts = maxAttempts;
        _rng = rng ?? Random.Shared;
    }

    public int Attempt => _attempt;
    public bool Exhausted => _attempt >= _maxAttempts;

    /// <summary>Returns the next delay, or null when the attempt budget is exhausted.</summary>
    public TimeSpan? Next()
    {
        if (Exhausted)
            return null;

        // Deterministic exponential ceiling: base * 2^attempt, clamped to max.
        double exp = _base.TotalMilliseconds * Math.Pow(2, _attempt);
        double ceilingMs = Math.Min(exp, _max.TotalMilliseconds);
        _attempt++;

        // Full jitter in [0, ceiling] avoids reconnect thundering herds.
        double jittered = _rng.NextDouble() * ceilingMs;
        return TimeSpan.FromMilliseconds(jittered);
    }

    public void Reset() => _attempt = 0;
}
