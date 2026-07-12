namespace PhoneCam.Core.Security;

/// <summary>
/// Token-bucket rate limiter keyed by an arbitrary string (e.g. remote IP).
/// Used to throttle pairing attempts and inbound signaling messages so a
/// malicious peer on the LAN cannot brute-force PINs or flood the host.
/// </summary>
public sealed class RateLimiter
{
    private readonly double _capacity;
    private readonly double _refillPerSecond;
    private readonly Func<DateTimeOffset> _clock;
    private readonly object _gate = new();
    private readonly Dictionary<string, Bucket> _buckets = new();

    public RateLimiter(double capacity, double refillPerSecond, Func<DateTimeOffset>? clock = null)
    {
        _capacity = capacity;
        _refillPerSecond = refillPerSecond;
        _clock = clock ?? (() => DateTimeOffset.UtcNow);
    }

    public bool TryAcquire(string key, double cost = 1.0)
    {
        var now = _clock();
        lock (_gate)
        {
            if (!_buckets.TryGetValue(key, out var b))
                b = new Bucket(_capacity, now);

            double elapsed = (now - b.LastRefill).TotalSeconds;
            double tokens = Math.Min(_capacity, b.Tokens + elapsed * _refillPerSecond);

            bool ok = tokens >= cost;
            if (ok) tokens -= cost;

            _buckets[key] = new Bucket(tokens, now);
            return ok;
        }
    }

    public void Reset(string key)
    {
        lock (_gate) _buckets.Remove(key);
    }

    private readonly record struct Bucket(double Tokens, DateTimeOffset LastRefill);
}
