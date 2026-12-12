namespace FinalProjectFleetLink.Helpers;

/// <summary>
/// Provides a persistent installation identifier used for sync logging, conflict attribution,
/// and collision-free offline reference number generation.
/// </summary>
public static class DeviceIdentity
{
    private static readonly object LockObj = new();
    private static Guid? _cachedDeviceId;

    private static string DeviceIdFilePath => Path.Combine(
        Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData),
        "FleetLink",
        "device.id");

    public static Guid GetDeviceId()
    {
        var envValue = Environment.GetEnvironmentVariable("FLEETLINK_DEVICE_ID");
        if (!string.IsNullOrWhiteSpace(envValue) && Guid.TryParse(envValue.Trim(), out var envGuid) && envGuid != Guid.Empty)
        {
            return envGuid;
        }

        lock (LockObj)
        {
            if (_cachedDeviceId.HasValue && _cachedDeviceId.Value != Guid.Empty)
            {
                return _cachedDeviceId.Value;
            }

            try
            {
                if (File.Exists(DeviceIdFilePath))
                {
                    var text = File.ReadAllText(DeviceIdFilePath).Trim();
                    if (Guid.TryParse(text, out var existing) && existing != Guid.Empty)
                    {
                        _cachedDeviceId = existing;
                        return existing;
                    }
                }
            }
            catch (IOException)
            {
                // Fall back to generating a new ID if the stored file cannot be read.
            }

            var created = Guid.NewGuid();
            try
            {
                Directory.CreateDirectory(Path.GetDirectoryName(DeviceIdFilePath)!);
                File.WriteAllText(DeviceIdFilePath, created.ToString("D"));
            }
            catch (IOException)
            {
                // Keep the generated ID in memory if the profile directory is read-only.
            }

            _cachedDeviceId = created;
            return created;
        }
    }

    public static string GetDeviceTag(Guid? deviceId = null)
    {
        var id = deviceId ?? GetDeviceId();
        return id.ToString("N")[..6].ToUpperInvariant();
    }
}
