using System.Text.Json;
using System.Text.Json.Serialization;

namespace PhoneCam.Core.Protocol;

/// <summary>
/// Every signaling message type understood by the host and clients. Serialized
/// as lower_snake_case strings (see <see cref="MessageTypeConverter"/>) to stay
/// language-neutral for the mobile clients.
/// </summary>
[JsonConverter(typeof(MessageTypeConverter))]
public enum MessageType
{
    Discovery,
    PairRequest,
    PairChallenge,
    PairConfirm,
    PairSuccess,
    SessionStart,
    Offer,
    Answer,
    IceCandidate,
    StreamConfig,
    StreamStatus,
    Heartbeat,
    Stats,
    Error,
    Disconnect,
    ReconnectRequest,
}

/// <summary>Maps <see cref="MessageType"/> to/from the exact wire strings.</summary>
public sealed class MessageTypeConverter : JsonConverter<MessageType>
{
    private static readonly IReadOnlyDictionary<MessageType, string> ToWire = new Dictionary<MessageType, string>
    {
        [MessageType.Discovery] = "discovery",
        [MessageType.PairRequest] = "pair_request",
        [MessageType.PairChallenge] = "pair_challenge",
        [MessageType.PairConfirm] = "pair_confirm",
        [MessageType.PairSuccess] = "pair_success",
        [MessageType.SessionStart] = "session_start",
        [MessageType.Offer] = "offer",
        [MessageType.Answer] = "answer",
        [MessageType.IceCandidate] = "ice_candidate",
        [MessageType.StreamConfig] = "stream_config",
        [MessageType.StreamStatus] = "stream_status",
        [MessageType.Heartbeat] = "heartbeat",
        [MessageType.Stats] = "stats",
        [MessageType.Error] = "error",
        [MessageType.Disconnect] = "disconnect",
        [MessageType.ReconnectRequest] = "reconnect_request",
    };

    private static readonly IReadOnlyDictionary<string, MessageType> FromWire =
        ToWire.ToDictionary(kv => kv.Value, kv => kv.Key);

    public override MessageType Read(ref Utf8JsonReader reader, Type typeToConvert, JsonSerializerOptions options)
    {
        string? s = reader.GetString();
        if (s is not null && FromWire.TryGetValue(s, out var t))
            return t;
        throw new JsonException($"Unknown messageType '{s}'.");
    }

    public override void Write(Utf8JsonWriter writer, MessageType value, JsonSerializerOptions options)
        => writer.WriteStringValue(ToWire[value]);
}
