using System.Text.Json;
using PhoneCam.Core.Protocol;
using PhoneCam.Core.Security;
using Xunit;

namespace PhoneCam.Tests.Conformance;

/// <summary>
/// Ties the language-neutral vectors in <c>shared/test-vectors</c> to the C#
/// implementation so the two can never silently diverge. Mobile clients validate
/// against the same files.
/// </summary>
public class TestVectorTests
{
    private static string SharedDir()
    {
        var dir = new DirectoryInfo(AppContext.BaseDirectory);
        while (dir is not null && !Directory.Exists(Path.Combine(dir.FullName, "shared", "test-vectors")))
            dir = dir.Parent;
        Assert.NotNull(dir);
        return Path.Combine(dir!.FullName, "shared", "test-vectors");
    }

    [Fact]
    public void AllCanonicalMessages_DecodeSuccessfully()
    {
        string json = File.ReadAllText(Path.Combine(SharedDir(), "messages.json"));
        using var doc = JsonDocument.Parse(json);

        foreach (var m in doc.RootElement.GetProperty("messages").EnumerateArray())
        {
            var result = MessageCodec.Decode(m.GetRawText());
            Assert.True(result.Ok, $"Expected valid: {m.GetProperty("messageType")}");
        }
    }

    [Fact]
    public void AllInvalidMessages_AreRejected()
    {
        string json = File.ReadAllText(Path.Combine(SharedDir(), "messages.json"));
        using var doc = JsonDocument.Parse(json);

        foreach (var m in doc.RootElement.GetProperty("invalidMessages").EnumerateArray())
        {
            var raw = m.GetProperty("raw").GetRawText();
            var result = MessageCodec.Decode(raw);
            Assert.False(result.Ok, $"Expected rejection: {m.GetProperty("why")}");
        }
    }

    [Fact]
    public void PairingProof_IsDeterministicAndMatchesFormat()
    {
        // The proof format is base64url without padding; recompute to guarantee
        // the shared vector's algorithm description matches the implementation.
        string proof = PairingCrypto.ComputeProof("123456", "abc");
        Assert.DoesNotContain('=', proof);
        Assert.DoesNotContain('+', proof);
        Assert.DoesNotContain('/', proof);
        Assert.True(PairingCrypto.VerifyProof("123456", "abc", proof));
        Assert.False(PairingCrypto.VerifyProof("654321", "abc", proof));
    }

    [Fact]
    public void PairingProof_MatchesSharedVectorExactly()
    {
        // Cross-language conformance: this exact string is pinned in
        // shared/test-vectors/pairing-proof.json and re-asserted in the Dart test.
        string json = File.ReadAllText(Path.Combine(SharedDir(), "pairing-proof.json"));
        using var doc = JsonDocument.Parse(json);
        var v = doc.RootElement.GetProperty("vectors")[0];
        string pin = v.GetProperty("pin").GetString()!;
        string challenge = v.GetProperty("challenge").GetString()!;
        string expected = v.GetProperty("proof").GetString()!;

        Assert.Equal(expected, PairingCrypto.ComputeProof(pin, challenge));
    }
}
