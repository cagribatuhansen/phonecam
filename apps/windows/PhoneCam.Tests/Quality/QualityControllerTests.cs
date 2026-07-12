using PhoneCam.Core.Quality;
using Xunit;

namespace PhoneCam.Tests.Quality;

public class QualityControllerTests
{
    private static NetworkSample Clean => new(0, 20, 5, 0, false, false, false);
    private static NetworkSample Bad => new(0.20, 300, 80, 0.3, true, false, true);

    [Fact]
    public void Downgrades_ImmediatelyOnDegradation()
    {
        var c = new QualityController(start: QualityProfile.High);
        var profile = c.Observe(Bad);
        Assert.True(profile.Level < QualityProfile.High.Level);
    }

    [Fact]
    public void DoesNotUpgrade_BeforeCooldownAndStableWindow()
    {
        var now = DateTimeOffset.UtcNow;
        var c = new QualityController(start: QualityProfile.Low, cooldown: TimeSpan.FromSeconds(8),
            upgradeStableSamples: 5, clock: () => now);

        // Only 4 clean samples, no time advance -> must stay at Low.
        for (int i = 0; i < 4; i++) c.Observe(Clean);
        Assert.Equal(QualityProfile.Low.Level, c.Current.Level);
    }

    [Fact]
    public void Upgrades_AfterStableWindowAndCooldown()
    {
        var t = DateTimeOffset.UtcNow;
        var c = new QualityController(start: QualityProfile.Low, cooldown: TimeSpan.FromSeconds(8),
            upgradeStableSamples: 5, clock: () => t);

        t = t.AddSeconds(10); // cooldown satisfied
        QualityProfile final = QualityProfile.Low;
        for (int i = 0; i < 6; i++) final = c.Observe(Clean);

        Assert.True(final.Level > QualityProfile.Low.Level);
    }

    [Fact]
    public void UltraIsGated_UnlessAllowed()
    {
        var t = DateTimeOffset.UtcNow;
        var c = new QualityController(start: QualityProfile.High, allowUltra: false,
            cooldown: TimeSpan.Zero, upgradeStableSamples: 1, clock: () => t);
        for (int i = 0; i < 20; i++) { t = t.AddSeconds(1); c.Observe(Clean); }
        Assert.Equal(QualityProfile.High.Level, c.Current.Level); // capped
    }

    [Fact]
    public void UltraReachable_WhenAllowed()
    {
        var t = DateTimeOffset.UtcNow;
        var c = new QualityController(start: QualityProfile.High, allowUltra: true,
            cooldown: TimeSpan.Zero, upgradeStableSamples: 1, clock: () => t);
        for (int i = 0; i < 20; i++) { t = t.AddSeconds(1); c.Observe(Clean); }
        Assert.Equal(QualityProfile.Ultra.Level, c.Current.Level);
    }

    [Fact]
    public void NoOscillation_ThermalKeepsQualityDown()
    {
        var t = DateTimeOffset.UtcNow;
        var c = new QualityController(start: QualityProfile.High, cooldown: TimeSpan.Zero,
            upgradeStableSamples: 1, clock: () => t);
        var thermal = new NetworkSample(0, 20, 5, 0, false, true, false);
        for (int i = 0; i < 5; i++) { t = t.AddSeconds(1); c.Observe(thermal); }
        Assert.Equal(QualityProfile.Low.Level, c.Current.Level);
    }
}
