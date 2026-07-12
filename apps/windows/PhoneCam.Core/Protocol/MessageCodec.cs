using System.Text;
using System.Text.Json;

namespace PhoneCam.Core.Protocol;

/// <summary>Result of attempting to decode an incoming signaling frame.</summary>
public readonly record struct DecodeResult(bool Ok, SignalingMessage? Message, string? ErrorCode, string? ErrorMessage)
{
    public static DecodeResult Success(SignalingMessage m) => new(true, m, null, null);
    public static DecodeResult Fail(string code, string message) => new(false, null, code, message);
}

/// <summary>
/// Safe encode/decode for signaling messages. Never throws on malformed input:
/// callers get a structured <see cref="DecodeResult"/> instead so a hostile or
/// buggy peer cannot crash the host.
/// </summary>
public static class MessageCodec
{
    public static readonly JsonSerializerOptions Options = new(JsonSerializerDefaults.Web)
    {
        PropertyNameCaseInsensitive = true,
        // Bound nesting to prevent stack-exhaustion via deeply nested JSON.
        MaxDepth = 32,
    };

    public static byte[] Encode(SignalingMessage message)
        => JsonSerializer.SerializeToUtf8Bytes(message, Options);

    public static string EncodeToString(SignalingMessage message)
        => JsonSerializer.Serialize(message, Options);

    public static DecodeResult Decode(ReadOnlySpan<byte> utf8)
    {
        if (utf8.Length == 0)
            return DecodeResult.Fail("empty", "Empty message.");
        if (utf8.Length > ProtocolConstants.MaxMessageBytes)
            return DecodeResult.Fail("too_large", $"Message exceeds {ProtocolConstants.MaxMessageBytes} bytes.");

        SignalingMessage? msg;
        try
        {
            msg = JsonSerializer.Deserialize<SignalingMessage>(utf8, Options);
        }
        catch (JsonException ex)
        {
            return DecodeResult.Fail("malformed_json", ex.Message);
        }

        if (msg is null)
            return DecodeResult.Fail("null_message", "Decoded to null.");
        if (msg.ProtocolVersion != ProtocolConstants.ProtocolVersion)
            return DecodeResult.Fail("version_mismatch",
                $"Peer protocol v{msg.ProtocolVersion}, host requires v{ProtocolConstants.ProtocolVersion}.");

        return DecodeResult.Success(msg);
    }

    public static DecodeResult Decode(string json)
        => Decode(Encoding.UTF8.GetBytes(json));
}
