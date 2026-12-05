using System.Runtime.InteropServices;

namespace Afterglow.PlatformInterop;

/// <summary>
/// The system's power state.
/// </summary>
public static partial class SystemPower
{
    [StructLayout(LayoutKind.Sequential)]
    private struct SystemPowerStatus
    {
        public byte AcLineStatus;
        public byte BatteryFlag;
        public byte BatteryLifePercent;
        public byte SystemStatusFlag;
        public uint BatteryLifeTime;
        public uint BatteryFullLifeTime;
    }

    [LibraryImport("kernel32.dll")]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static partial bool GetSystemPowerStatus(out SystemPowerStatus status);

    /// <summary>
    /// Whether Windows' energy saver (battery saver) is on, which turns off Mica and other
    /// see-through materials.
    /// </summary>
    public static bool IsEnergySaverOn() =>
        GetSystemPowerStatus(out var status) && status.SystemStatusFlag == 1;
}
