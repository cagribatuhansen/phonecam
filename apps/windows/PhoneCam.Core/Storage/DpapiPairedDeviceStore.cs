using System.Runtime.Versioning;
using System.Security.Cryptography;
using System.Text.Json;
using PhoneCam.Core.Security;

namespace PhoneCam.Core.Storage;

/// <summary>
/// Persists paired devices to a DPAPI-encrypted JSON file scoped to the current
/// Windows user. Only token *hashes* are stored, and the whole payload is
/// additionally encrypted at rest with <see cref="DataProtectionScope.CurrentUser"/>.
/// </summary>
[SupportedOSPlatform("windows")]
public sealed class DpapiPairedDeviceStore : IPairedDeviceStore
{
    private static readonly byte[] Entropy = "PhoneCam.PairedDevices.v1"u8.ToArray();
    private readonly string _path;
    private readonly object _gate = new();
    private Dictionary<string, PairedDevice> _cache;

    public DpapiPairedDeviceStore(string? path = null)
    {
        _path = path ?? Path.Combine(
            Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
            "PhoneCam", "paired-devices.dat");
        _cache = Load();
    }

    public IReadOnlyList<PairedDevice> GetAll()
    {
        lock (_gate) return _cache.Values.ToList();
    }

    public PairedDevice? Find(string deviceId)
    {
        lock (_gate) return _cache.TryGetValue(deviceId, out var d) ? d : null;
    }

    public void Upsert(PairedDevice device)
    {
        lock (_gate) { _cache[device.DeviceId] = device; Persist(); }
    }

    public bool Remove(string deviceId)
    {
        lock (_gate)
        {
            bool removed = _cache.Remove(deviceId);
            if (removed) Persist();
            return removed;
        }
    }

    private Dictionary<string, PairedDevice> Load()
    {
        try
        {
            if (!File.Exists(_path)) return new();
            byte[] encrypted = File.ReadAllBytes(_path);
            byte[] json = ProtectedData.Unprotect(encrypted, Entropy, DataProtectionScope.CurrentUser);
            var list = JsonSerializer.Deserialize<List<PairedDevice>>(json) ?? new();
            return list.ToDictionary(d => d.DeviceId);
        }
        catch (Exception ex) when (ex is IOException or CryptographicException or JsonException)
        {
            // Corrupt or unreadable store: start clean rather than crash.
            return new();
        }
    }

    private void Persist()
    {
        Directory.CreateDirectory(Path.GetDirectoryName(_path)!);
        byte[] json = JsonSerializer.SerializeToUtf8Bytes(_cache.Values.ToList());
        byte[] encrypted = ProtectedData.Protect(json, Entropy, DataProtectionScope.CurrentUser);
        // Write-then-rename for atomicity.
        string tmp = _path + ".tmp";
        File.WriteAllBytes(tmp, encrypted);
        File.Move(tmp, _path, overwrite: true);
    }
}
