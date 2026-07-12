using System.Text.Json;
using System.Text.Json.Serialization;

namespace PhoneCam.Core.Protocol;

/// <summary>
/// Versioned signaling envelope exchanged over the WebSocket channel. The
/// <see cref="Payload"/> is kept as a raw JSON element so that a malformed or
/// unknown payload never crashes envelope parsing; callers deserialize it into
/// a concrete type only when needed.
/// </summary>
public sealed class SignalingMessage
{
    [JsonPropertyName("protocolVersion")]
    public int ProtocolVersion { get; set; } = ProtocolConstants.ProtocolVersion;

    [JsonPropertyName("messageType")]
    public MessageType MessageType { get; set; }

    [JsonPropertyName("sessionId")]
    public string? SessionId { get; set; }

    [JsonPropertyName("deviceId")]
    public string? DeviceId { get; set; }

    /// <summary>Unix epoch milliseconds when the message was created.</summary>
    [JsonPropertyName("timestamp")]
    public long Timestamp { get; set; }

    /// <summary>Monotonic per-session counter used for replay protection.</summary>
    [JsonPropertyName("nonce")]
    public long Nonce { get; set; }

    [JsonPropertyName("payload")]
    public JsonElement Payload { get; set; }

    /// <summary>Deserialize the payload into <typeparamref name="T"/>, or null if absent/invalid.</summary>
    public T? PayloadAs<T>() where T : class
    {
        if (Payload.ValueKind is JsonValueKind.Undefined or JsonValueKind.Null)
            return null;
        try
        {
            return Payload.Deserialize<T>(MessageCodec.Options);
        }
        catch (JsonException)
        {
            return null;
        }
    }

    public static SignalingMessage Create<T>(MessageType type, T payload, string? sessionId = null, string? deviceId = null)
    {
        return new SignalingMessage
        {
            ProtocolVersion = ProtocolConstants.ProtocolVersion,
            MessageType = type,
            SessionId = sessionId,
            DeviceId = deviceId,
            Timestamp = DateTimeOffset.UtcNow.ToUnixTimeMilliseconds(),
            Payload = JsonSerializer.SerializeToElement(payload, MessageCodec.Options),
        };
    }
}
