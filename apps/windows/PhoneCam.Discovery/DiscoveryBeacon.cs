using System.Text.Json.Serialization;

namespace PhoneCam.Discovery;

/// <summary>
/// Payload advertised by the Windows host and returned in response to a phone's
/// discovery probe. Contains everything the phone needs to open a signaling
/// connection. The pairing <see cref="Token"/> here is a short-lived discovery
/// token, not a device token, and does not by itself authorize streaming.
/// </summary>
public sealed class DiscoveryBeacon
{
    [JsonPropertyName("service")] public string Service { get; set; } = "phonecam";
    [JsonPropertyName("deviceName")] public string DeviceName { get; set; } = "";
    [JsonPropertyName("address")] public string Address { get; set; } = "";
    [JsonPropertyName("signalingPort")] public int SignalingPort { get; set; }
    [JsonPropertyName("wsPath")] public string WsPath { get; set; } = "/ws";
    [JsonPropertyName("appVersion")] public string AppVersion { get; set; } = "";
    [JsonPropertyName("hostId")] public string HostId { get; set; } = "";
    [JsonPropertyName("pairingRequired")] public bool PairingRequired { get; set; } = true;
}

/// <summary>Small request a phone broadcasts to solicit beacons.</summary>
public sealed class DiscoveryProbe
{
    [JsonPropertyName("service")] public string Service { get; set; } = "phonecam";
    [JsonPropertyName("query")] public string Query { get; set; } = "who-is-there";
}
