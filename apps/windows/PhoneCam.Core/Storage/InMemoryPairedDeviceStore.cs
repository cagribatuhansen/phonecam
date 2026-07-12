using System.Collections.Concurrent;
using PhoneCam.Core.Security;

namespace PhoneCam.Core.Storage;

/// <summary>Volatile store used by tests and as a fallback when no disk store is configured.</summary>
public sealed class InMemoryPairedDeviceStore : IPairedDeviceStore
{
    private readonly ConcurrentDictionary<string, PairedDevice> _devices = new();

    public IReadOnlyList<PairedDevice> GetAll() => _devices.Values.ToList();
    public PairedDevice? Find(string deviceId) => _devices.TryGetValue(deviceId, out var d) ? d : null;
    public void Upsert(PairedDevice device) => _devices[device.DeviceId] = device;
    public bool Remove(string deviceId) => _devices.TryRemove(deviceId, out _);
}
