namespace PhoneCam.Core.Security;

/// <summary>A device that has completed pairing and may reconnect silently.</summary>
public sealed record PairedDevice(
    string DeviceId,
    string DeviceName,
    string Platform,
    string TokenHash,
    DateTimeOffset PairedAt,
    DateTimeOffset LastSeen);

/// <summary>
/// Persistence boundary for paired devices. Concrete implementations back this
/// with DPAPI-encrypted storage on Windows (see PhoneCam.Core.Storage). Only the
/// token *hash* is ever persisted, never the raw token.
/// </summary>
public interface IPairedDeviceStore
{
    IReadOnlyList<PairedDevice> GetAll();
    PairedDevice? Find(string deviceId);
    void Upsert(PairedDevice device);
    bool Remove(string deviceId);
}
