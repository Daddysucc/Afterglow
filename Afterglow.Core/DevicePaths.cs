using System;
using System.Collections.Generic;
using System.Linq;

namespace Afterglow.Core;

/// <summary>
/// Turns paths in the kernel's own form (<c>\Device\HarddiskVolume3\Games\game.exe</c>), which
/// Windows hands out for any process without opening it, into ordinary ones
/// (<c>D:\Games\game.exe</c>), given which device each drive letter stands for. The devices are
/// looked up once, and again when a path on a device that isn't known turns up (e.g. a drive was
/// plugged in), though not more often than every so often.
/// </summary>
public sealed class DevicePathMap(
    Func<IReadOnlyDictionary<string, string>> loadDriveDevices,
    Func<DateTimeOffset> getNow,
    TimeSpan minRefreshInterval
)
{
    private const string DevicePrefix = @"\Device\";
    private const string NetworkDevice = @"\Device\Mup";

    private readonly System.Threading.Lock _lock = new();
    private IReadOnlyDictionary<string, string>? _driveDevices;
    private DateTimeOffset _loadedAt;

    // How many times the devices were looked up (to check that it isn't done needlessly)
    public int LoadCount { get; private set; }

    /// <summary>
    /// The ordinary path for a kernel path, or <c>null</c> if it's on a device that no drive
    /// letter stands for (or the devices can't be looked up).
    /// </summary>
    public string? TryConvert(string? kernelPath)
    {
        if (string.IsNullOrWhiteSpace(kernelPath))
            return null;

        using (_lock.EnterScope())
        {
            var now = getNow();

            if (_driveDevices is null)
                Load(now);

            if (Convert(kernelPath, _driveDevices) is { } path)
                return path;

            // A device that wasn't there when they were looked up, e.g. a drive plugged in since
            if (IsOnUnknownDevice(kernelPath) && (now - _loadedAt).Duration() >= minRefreshInterval)
            {
                Load(now);
                return Convert(kernelPath, _driveDevices);
            }

            return null;
        }
    }

    private void Load(DateTimeOffset now)
    {
        LoadCount++;
        _loadedAt = now;

        try
        {
            _driveDevices = loadDriveDevices();
        }
        catch (Exception ex) when (ex is not OutOfMemoryException)
        {
            _driveDevices = new Dictionary<string, string>();
        }
    }

    private static bool IsOnUnknownDevice(string kernelPath) =>
        kernelPath.StartsWith(DevicePrefix, StringComparison.OrdinalIgnoreCase)
        && !IsOnDevice(kernelPath, NetworkDevice);

    /// <summary>
    /// The ordinary path for a kernel path, given which device each drive letter stands for
    /// (e.g. <c>C:</c> → <c>\Device\HarddiskVolume3</c>), or <c>null</c> if none does. Paths on
    /// the network (<c>\Device\Mup\server\share\...</c>) become network paths, and paths that are
    /// already ordinary are kept as they are.
    /// </summary>
    public static string? Convert(
        string? kernelPath,
        IReadOnlyDictionary<string, string>? driveDevices
    )
    {
        if (string.IsNullOrWhiteSpace(kernelPath))
            return null;

        var path = kernelPath.Trim();

        // \??\C:\... and \\?\C:\... name a drive already
        foreach (var prefix in new[] { @"\??\", @"\\?\" })
        {
            if (path.StartsWith(prefix, StringComparison.Ordinal))
            {
                path = path[prefix.Length..];
                break;
            }
        }

        if (path.Length >= 3 && char.IsAsciiLetter(path[0]) && path[1] == ':' && path[2] == '\\')
            return path;

        if (!path.StartsWith(DevicePrefix, StringComparison.OrdinalIgnoreCase))
            return null;

        if (IsOnDevice(path, NetworkDevice))
            return @"\\" + path[(NetworkDevice.Length + 1)..];

        if (driveDevices is null)
            return null;

        // The longest device that the path is on, should one device's name start another's
        var match = driveDevices
            .Where(d => IsDriveLetter(d.Key) && IsOnDevice(path, d.Value))
            .OrderByDescending(d => d.Value.TrimEnd('\\').Length)
            .Select(d => (Drive: d.Key, Device: d.Value.TrimEnd('\\')))
            .FirstOrDefault();

        return match.Drive is null
            ? null
            : char.ToUpperInvariant(match.Drive[0]) + ":" + path[match.Device.Length..];
    }

    // Whether the path is on the device: right after its name comes a separator (so that
    // HarddiskVolume1 doesn't take in HarddiskVolume10)
    private static bool IsOnDevice(string path, string device)
    {
        device = device.TrimEnd('\\');
        return device.Length > 0
            && path.Length > device.Length + 1
            && path.StartsWith(device, StringComparison.OrdinalIgnoreCase)
            && path[device.Length] == '\\';
    }

    private static bool IsDriveLetter(string drive) =>
        drive.Length >= 2 && char.IsAsciiLetter(drive[0]) && drive[1] == ':';
}
