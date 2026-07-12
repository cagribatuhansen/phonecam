namespace PhoneCam.Core.Quality;

/// <summary>
/// Adaptive quality selection with hysteresis and cooldown so the stream does
/// not oscillate. Downgrades react quickly to sustained degradation; upgrades
/// are conservative and require a stable window before stepping up.
/// </summary>
public sealed class QualityController
{
    // Thresholds tuned for LAN operation.
    private const double LossDownThreshold = 0.05;   // >5% loss -> pressure to drop
    private const double RttDownThresholdMs = 120;
    private const double JitterDownThresholdMs = 40;
    private const double DropDownThreshold = 0.10;

    private const double LossUpThreshold = 0.01;      // must be very clean to step up
    private const double RttUpThresholdMs = 60;
    private const double JitterUpThresholdMs = 15;

    private readonly int _maxLevel;      // caps Ultra to capable devices
    private readonly TimeSpan _cooldown;
    private readonly int _upgradeStableSamples;

    private int _currentLevel;
    private DateTimeOffset _lastChange = DateTimeOffset.MinValue;
    private int _consecutiveGoodSamples;

    public QualityController(
        QualityProfile? start = null,
        bool allowUltra = false,
        TimeSpan? cooldown = null,
        int upgradeStableSamples = 5,
        Func<DateTimeOffset>? clock = null)
    {
        _maxLevel = allowUltra ? QualityProfile.Ultra.Level : QualityProfile.High.Level;
        _cooldown = cooldown ?? TimeSpan.FromSeconds(8);
        _upgradeStableSamples = Math.Max(1, upgradeStableSamples);
        _clock = clock ?? (() => DateTimeOffset.UtcNow);
        _currentLevel = Math.Min((start ?? QualityProfile.Balanced).Level, _maxLevel);
    }

    private readonly Func<DateTimeOffset> _clock;

    public QualityProfile Current => QualityProfile.Ladder[_currentLevel];

    /// <summary>Feeds a sample and returns the profile to use (possibly unchanged).</summary>
    public QualityProfile Observe(NetworkSample s)
    {
        bool degraded =
            s.PacketLoss > LossDownThreshold ||
            s.RttMs > RttDownThresholdMs ||
            s.JitterMs > JitterDownThresholdMs ||
            s.EncoderDropRate > DropDownThreshold ||
            s.DecoderBehind || s.ThermalThrottling || s.WifiWeak;

        bool clean =
            s.PacketLoss <= LossUpThreshold &&
            s.RttMs <= RttUpThresholdMs &&
            s.JitterMs <= JitterUpThresholdMs &&
            s.EncoderDropRate <= 0.01 &&
            !s.DecoderBehind && !s.ThermalThrottling && !s.WifiWeak;

        if (degraded)
        {
            _consecutiveGoodSamples = 0;
            // Downgrades bypass cooldown: responsiveness matters more than stability here.
            if (_currentLevel > 0)
            {
                _currentLevel--;
                _lastChange = _clock();
            }
            return Current;
        }

        if (clean)
        {
            _consecutiveGoodSamples++;
            bool cooldownElapsed = _clock() - _lastChange >= _cooldown;
            if (_currentLevel < _maxLevel &&
                _consecutiveGoodSamples >= _upgradeStableSamples &&
                cooldownElapsed)
            {
                _currentLevel++;
                _lastChange = _clock();
                _consecutiveGoodSamples = 0;
            }
        }
        else
        {
            // Neutral sample: neither clearly good nor bad -> reset the upgrade streak.
            _consecutiveGoodSamples = 0;
        }

        return Current;
    }
}
