using PhoneCam.Core.Protocol;
using PhoneCam.Core.Security;
using PhoneCam.Core.Storage;
using Xunit;

namespace PhoneCam.Tests.Security;

public class PairingCryptoTests
{
    [Theory]
    [InlineData(4)]
    [InlineData(6)]
    [InlineData(8)]
    public void GeneratePin_HasRequestedLengthAndIsNumeric(int digits)
    {
        string pin = PairingCrypto.GeneratePin(digits);
        Assert.Equal(digits, pin.Length);
        Assert.All(pin, ch => Assert.True(char.IsDigit(ch)));
    }

    [Fact]
    public void Proof_VerifiesForCorrectPin_RejectsWrong()
    {
        string pin = "482913";
        string challenge = PairingCrypto.GenerateChallenge();
        string proof = PairingCrypto.ComputeProof(pin, challenge);
        Assert.True(PairingCrypto.VerifyProof(pin, challenge, proof));
        Assert.False(PairingCrypto.VerifyProof("000000", challenge, proof));
    }

    [Fact]
    public void DeviceTokens_AreUnique()
    {
        var tokens = Enumerable.Range(0, 1000).Select(_ => PairingCrypto.GenerateDeviceToken()).ToHashSet();
        Assert.Equal(1000, tokens.Count);
    }
}

public class ReplayGuardTests
{
    [Fact]
    public void RejectsReplayedNonce()
    {
        var now = DateTimeOffset.UtcNow;
        var guard = new ReplayGuard(clock: () => now);
        long ts = now.ToUnixTimeMilliseconds();
        Assert.True(guard.Accept(1, ts));
        Assert.True(guard.Accept(2, ts));
        Assert.False(guard.Accept(2, ts)); // replay
        Assert.False(guard.Accept(1, ts)); // out of order/old
    }

    [Fact]
    public void RejectsStaleTimestamp()
    {
        var now = DateTimeOffset.UtcNow;
        var guard = new ReplayGuard(freshness: TimeSpan.FromSeconds(30), clock: () => now);
        long stale = now.AddMinutes(-5).ToUnixTimeMilliseconds();
        Assert.False(guard.Accept(1, stale));
    }
}

public class RateLimiterTests
{
    [Fact]
    public void BlocksAfterBurst_ThenRefills()
    {
        var t = DateTimeOffset.UtcNow;
        var rl = new RateLimiter(capacity: 3, refillPerSecond: 1, clock: () => t);
        Assert.True(rl.TryAcquire("ip"));
        Assert.True(rl.TryAcquire("ip"));
        Assert.True(rl.TryAcquire("ip"));
        Assert.False(rl.TryAcquire("ip")); // bucket empty
        t = t.AddSeconds(2);
        Assert.True(rl.TryAcquire("ip")); // refilled
    }

    [Fact]
    public void KeysAreIndependent()
    {
        var t = DateTimeOffset.UtcNow;
        var rl = new RateLimiter(capacity: 1, refillPerSecond: 1, clock: () => t);
        Assert.True(rl.TryAcquire("a"));
        Assert.True(rl.TryAcquire("b"));
        Assert.False(rl.TryAcquire("a"));
    }
}

public class PairingServiceTests
{
    private static (PairingService svc, InMemoryPairedDeviceStore store) NewService(DateTimeOffset t)
        => (new PairingService(new InMemoryPairedDeviceStore(), clock: () => t), new InMemoryPairedDeviceStore());

    [Fact]
    public void FullFlow_PairsSuccessfully()
    {
        var t = DateTimeOffset.UtcNow;
        var store = new InMemoryPairedDeviceStore();
        var svc = new PairingService(store, clock: () => t);

        string pin = svc.BeginPairing();
        var req = svc.HandlePairRequest("192.168.1.5", "dev-1",
            new PairRequestPayload { DeviceName = "Pixel", Platform = "android" });
        Assert.Equal(PairOutcome.ChallengeIssued, req.Outcome);

        var challenge = req.Reply!.PayloadAs<PairChallengePayload>()!.Challenge;
        string proof = PairingCrypto.ComputeProof(pin, challenge);

        var confirm = svc.HandlePairConfirm("192.168.1.5", "dev-1", new PairConfirmPayload { Proof = proof });
        Assert.Equal(PairOutcome.Paired, confirm.Outcome);
        Assert.NotNull(confirm.Token);
        Assert.True(svc.IsAuthorized("dev-1", confirm.Token!));
        Assert.Single(store.GetAll());
    }

    [Fact]
    public void WrongPin_IsRejected()
    {
        var t = DateTimeOffset.UtcNow;
        var svc = new PairingService(new InMemoryPairedDeviceStore(), clock: () => t);
        svc.BeginPairing();
        var req = svc.HandlePairRequest("ip", "dev-1", new PairRequestPayload());
        var challenge = req.Reply!.PayloadAs<PairChallengePayload>()!.Challenge;
        string wrongProof = PairingCrypto.ComputeProof("999999", challenge);
        var confirm = svc.HandlePairConfirm("ip", "dev-1", new PairConfirmPayload { Proof = wrongProof });
        Assert.Equal(PairOutcome.Rejected, confirm.Outcome);
    }

    [Fact]
    public void NoActivePin_RequestRejected()
    {
        var t = DateTimeOffset.UtcNow;
        var svc = new PairingService(new InMemoryPairedDeviceStore(), clock: () => t);
        var req = svc.HandlePairRequest("ip", "dev-1", new PairRequestPayload());
        Assert.Equal(PairOutcome.Expired, req.Outcome);
    }

    [Fact]
    public void ExpiredPin_ConfirmRejected()
    {
        var t = DateTimeOffset.UtcNow;
        var svc = new PairingService(new InMemoryPairedDeviceStore(), clock: () => t);
        string pin = svc.BeginPairing();
        var req = svc.HandlePairRequest("ip", "dev-1", new PairRequestPayload());
        var challenge = req.Reply!.PayloadAs<PairChallengePayload>()!.Challenge;
        t = t.AddMinutes(5); // PIN + challenge expired
        var confirm = svc.HandlePairConfirm("ip", "dev-1",
            new PairConfirmPayload { Proof = PairingCrypto.ComputeProof(pin, challenge) });
        Assert.Equal(PairOutcome.Expired, confirm.Outcome);
    }

    [Fact]
    public void KnownToken_SilentlyReauthenticates()
    {
        var t = DateTimeOffset.UtcNow;
        var store = new InMemoryPairedDeviceStore();
        var svc = new PairingService(store, clock: () => t);

        // First pair to obtain a real token.
        string pin = svc.BeginPairing();
        var req = svc.HandlePairRequest("ip", "dev-1", new PairRequestPayload());
        var challenge = req.Reply!.PayloadAs<PairChallengePayload>()!.Challenge;
        var confirm = svc.HandlePairConfirm("ip", "dev-1",
            new PairConfirmPayload { Proof = PairingCrypto.ComputeProof(pin, challenge) });
        string token = confirm.Token!;

        // Reconnect with the token, no PIN active.
        var re = svc.HandlePairRequest("ip", "dev-1", new PairRequestPayload { Token = token });
        Assert.Equal(PairOutcome.Reauthenticated, re.Outcome);
        Assert.Equal(token, re.Token);
    }

    [Fact]
    public void RateLimit_BlocksBruteForce()
    {
        var t = DateTimeOffset.UtcNow;
        var limiter = new RateLimiter(capacity: 3, refillPerSecond: 0, clock: () => t);
        var svc = new PairingService(new InMemoryPairedDeviceStore(), limiter, () => t);
        svc.BeginPairing();
        for (int i = 0; i < 3; i++) svc.HandlePairRequest("attacker", $"d{i}", new PairRequestPayload());
        var blocked = svc.HandlePairRequest("attacker", "d4", new PairRequestPayload());
        Assert.Equal(PairOutcome.RateLimited, blocked.Outcome);
    }
}
