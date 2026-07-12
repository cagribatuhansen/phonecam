using System.Text.Json;
using System.Text.Json.Serialization;

namespace PhoneCam.Core.Security;

/// <summary>
/// Content encoded into the QR code shown on the PC. Scanning it gives the phone
/// the host address, signaling port and the current PIN in one step, so the user
/// does not type anything. Encoded as compact JSON.
/// </summary>
public sealed class QrPairingPayload
{
    [JsonPropertyName("v")] public int Version { get; set; } = 1;
    [JsonPropertyName("host")] public string Host { get; set; } = "";
    [JsonPropertyName("port")] public int Port { get; set; }
    [JsonPropertyName("path")] public string Path { get; set; } = "/ws";
    [JsonPropertyName("pin")] public string Pin { get; set; } = "";
    [JsonPropertyName("name")] public string DeviceName { get; set; } = "";

    public string ToJson() => JsonSerializer.Serialize(this);

    public static QrPairingPayload? FromJson(string json)
    {
        try { return JsonSerializer.Deserialize<QrPairingPayload>(json); }
        catch (JsonException) { return null; }
    }
}
