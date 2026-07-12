using System.Text.Json.Serialization;

namespace PhoneCam.Core.Protocol;

/// <summary>Strongly typed payloads for each <see cref="MessageType"/>.</summary>
public sealed class DiscoveryPayload
{
    [JsonPropertyName("deviceName")] public string DeviceName { get; set; } = "";
    [JsonPropertyName("address")] public string Address { get; set; } = "";
    [JsonPropertyName("port")] public int Port { get; set; }
    [JsonPropertyName("appVersion")] public string AppVersion { get; set; } = "";
}

public sealed class PairRequestPayload
{
    [JsonPropertyName("deviceName")] public string DeviceName { get; set; } = "";
    [JsonPropertyName("platform")] public string Platform { get; set; } = "";
    /// <summary>Existing device token for silent re-pairing, or null on first contact.</summary>
    [JsonPropertyName("token")] public string? Token { get; set; }
}

public sealed class PairChallengePayload
{
    /// <summary>Server-issued random nonce the client must combine with the PIN.</summary>
    [JsonPropertyName("challenge")] public string Challenge { get; set; } = "";
    [JsonPropertyName("expiresAt")] public long ExpiresAt { get; set; }
}

public sealed class PairConfirmPayload
{
    /// <summary>HMAC(pin, challenge) proving the user typed the PIN shown on the PC.</summary>
    [JsonPropertyName("proof")] public string Proof { get; set; } = "";
}

public sealed class PairSuccessPayload
{
    /// <summary>Long-lived opaque device token for future silent reconnects.</summary>
    [JsonPropertyName("token")] public string Token { get; set; } = "";
    [JsonPropertyName("deviceId")] public string DeviceId { get; set; } = "";
}

public sealed class SdpPayload
{
    /// <summary>"offer" or "answer".</summary>
    [JsonPropertyName("type")] public string Type { get; set; } = "";
    [JsonPropertyName("sdp")] public string Sdp { get; set; } = "";
}

public sealed class IceCandidatePayload
{
    [JsonPropertyName("candidate")] public string Candidate { get; set; } = "";
    [JsonPropertyName("sdpMid")] public string? SdpMid { get; set; }
    [JsonPropertyName("sdpMLineIndex")] public int SdpMLineIndex { get; set; }
}

public sealed class StreamConfigPayload
{
    [JsonPropertyName("profile")] public string Profile { get; set; } = "balanced";
    [JsonPropertyName("width")] public int Width { get; set; }
    [JsonPropertyName("height")] public int Height { get; set; }
    [JsonPropertyName("fps")] public int Fps { get; set; }
    [JsonPropertyName("bitrateKbps")] public int BitrateKbps { get; set; }
    [JsonPropertyName("codec")] public string Codec { get; set; } = "H264";
    [JsonPropertyName("camera")] public string Camera { get; set; } = "back";
    [JsonPropertyName("audioEnabled")] public bool AudioEnabled { get; set; }
    [JsonPropertyName("mirror")] public bool Mirror { get; set; }
    [JsonPropertyName("rotationDegrees")] public int RotationDegrees { get; set; }
}

public sealed class StreamStatusPayload
{
    [JsonPropertyName("state")] public string State { get; set; } = "";
    [JsonPropertyName("message")] public string? Message { get; set; }
}

public sealed class StatsPayload
{
    [JsonPropertyName("rttMs")] public double RttMs { get; set; }
    [JsonPropertyName("jitterMs")] public double JitterMs { get; set; }
    [JsonPropertyName("packetLoss")] public double PacketLoss { get; set; }
    [JsonPropertyName("bitrateKbps")] public double BitrateKbps { get; set; }
    [JsonPropertyName("encodeFps")] public double EncodeFps { get; set; }
    [JsonPropertyName("decodeFps")] public double DecodeFps { get; set; }
    [JsonPropertyName("droppedFrames")] public long DroppedFrames { get; set; }
    [JsonPropertyName("batteryPercent")] public int BatteryPercent { get; set; }
    [JsonPropertyName("thermalState")] public string ThermalState { get; set; } = "nominal";
}

public sealed class HeartbeatPayload
{
    [JsonPropertyName("sentAt")] public long SentAt { get; set; }
}

public sealed class ErrorPayload
{
    [JsonPropertyName("code")] public string Code { get; set; } = "";
    [JsonPropertyName("message")] public string Message { get; set; } = "";
}

public sealed class DisconnectPayload
{
    [JsonPropertyName("reason")] public string Reason { get; set; } = "";
}
