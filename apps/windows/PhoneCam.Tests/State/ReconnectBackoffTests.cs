using PhoneCam.Core.State;
using Xunit;

namespace PhoneCam.Tests.State;

public class ReconnectBackoffTests
{
    [Fact]
    public void Delays_StayWithinExponentialCeiling()
    {
        var b = new ReconnectBackoff(
            baseDelay: TimeSpan.FromMilliseconds(100),
            maxDelay: TimeSpan.FromSeconds(5),
            maxAttempts: 20,
            rng: new Random(42));

        for (int attempt = 0; attempt < 10; attempt++)
        {
            double ceiling = Math.Min(100 * Math.Pow(2, attempt), 5000);
            var delay = b.Next();
            Assert.NotNull(delay);
            Assert.InRange(delay!.Value.TotalMilliseconds, 0, ceiling + 0.001);
        }
    }

    [Fact]
    public void Exhausts_AfterMaxAttempts()
    {
        var b = new ReconnectBackoff(maxAttempts: 3);
        Assert.NotNull(b.Next());
        Assert.NotNull(b.Next());
        Assert.NotNull(b.Next());
        Assert.Null(b.Next());
        Assert.True(b.Exhausted);
    }

    [Fact]
    public void Reset_RestartsSequence()
    {
        var b = new ReconnectBackoff(maxAttempts: 2);
        b.Next(); b.Next();
        Assert.True(b.Exhausted);
        b.Reset();
        Assert.False(b.Exhausted);
        Assert.NotNull(b.Next());
    }
}
