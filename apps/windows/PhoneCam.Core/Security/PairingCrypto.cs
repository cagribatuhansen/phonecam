using System.Security.Cryptography;
using System.Text;

namespace PhoneCam.Core.Security;

/// <summary>
/// Cryptographic primitives for pairing. The PIN is a short-lived shared secret
/// shown on the PC; the phone proves knowledge of it by returning
/// HMAC-SHA256(pin, challenge). Device tokens are 256-bit random values that are
/// never guessable and never logged in full.
/// </summary>
public static class PairingCrypto
{
    /// <summary>Generates a cryptographically random numeric PIN of the given length.</summary>
    public static string GeneratePin(int digits = 6)
    {
        if (digits is < 4 or > 10)
            throw new ArgumentOutOfRangeException(nameof(digits));
        Span<char> chars = stackalloc char[digits];
        for (int i = 0; i < digits; i++)
            chars[i] = (char)('0' + RandomNumberGenerator.GetInt32(0, 10));
        return new string(chars);
    }

    /// <summary>Random URL-safe base64 challenge nonce.</summary>
    public static string GenerateChallenge(int bytes = 24)
        => Base64Url(RandomNumberGenerator.GetBytes(bytes));

    /// <summary>Random 256-bit device token, base64url encoded.</summary>
    public static string GenerateDeviceToken()
        => Base64Url(RandomNumberGenerator.GetBytes(32));

    /// <summary>Computes the pairing proof the phone must send back.</summary>
    public static string ComputeProof(string pin, string challenge)
    {
        using var hmac = new HMACSHA256(Encoding.UTF8.GetBytes(pin));
        byte[] mac = hmac.ComputeHash(Encoding.UTF8.GetBytes(challenge));
        return Base64Url(mac);
    }

    /// <summary>Constant-time verification of a pairing proof.</summary>
    public static bool VerifyProof(string pin, string challenge, string proof)
    {
        string expected = ComputeProof(pin, challenge);
        return FixedTimeEquals(expected, proof);
    }

    /// <summary>Hashes a device token for at-rest storage (never store the raw token server-side).</summary>
    public static string HashToken(string token)
        => Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(token)));

    public static bool FixedTimeEquals(string a, string b)
    {
        byte[] ba = Encoding.UTF8.GetBytes(a);
        byte[] bb = Encoding.UTF8.GetBytes(b);
        return CryptographicOperations.FixedTimeEquals(
            SHA256.HashData(ba), SHA256.HashData(bb));
    }

    private static string Base64Url(byte[] data)
        => Convert.ToBase64String(data).TrimEnd('=').Replace('+', '-').Replace('/', '_');
}
