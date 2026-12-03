using System;
using System.Diagnostics;
using System.Runtime.InteropServices;
using Afterglow.PlatformInterop.Internal;

namespace Afterglow.PlatformInterop;

public partial class PowerSettingNotification(
    nint handle,
    Guid powerSettingId,
    Action<uint> callback
) : NativeResource(handle)
{
    private readonly IDisposable _wndProcRegistration = WndProcSponge.Default.Listen(
        0x218,
        m =>
        {
            const nint pbtPowerSettingChange = 0x8013;
            if (m.WParam != pbtPowerSettingChange || m.LParam == 0)
                return;

            var id = Marshal.PtrToStructure<Guid>(m.LParam);
            if (id != powerSettingId)
                return;

            var dataLength = unchecked((uint)Marshal.ReadInt32(m.LParam, 16));
            var data =
                dataLength >= sizeof(uint) ? unchecked((uint)Marshal.ReadInt32(m.LParam, 20)) : 0u;
            callback(data);
        }
    );

    protected override void Dispose(bool disposing)
    {
        if (disposing)
            _wndProcRegistration.Dispose();

        if (!NativeMethods.UnregisterPowerSettingNotification(Handle))
        {
            Debug.WriteLine(
                $"Failed to dispose power setting notification #{Handle}. "
                    + $"Error {Marshal.GetLastWin32Error()}."
            );
        }
    }
}

public partial class PowerSettingNotification
{
    public static PowerSettingNotification? TryRegister(Guid powerSettingId, Action callback) =>
        TryRegister(powerSettingId, _ => callback());

    /// <summary>
    /// Registers for a power setting's changes, with its new value (e.g. for
    /// <see cref="Ids.ConsoleDisplayStateChanged" />: 0 when the display is off, 1 when it's on,
    /// 2 when it's dimmed). Windows also reports the current value right away.
    /// </summary>
    public static PowerSettingNotification? TryRegister(Guid powerSettingId, Action<uint> callback)
    {
        var handle = NativeMethods.RegisterPowerSettingNotification(
            WndProcSponge.Default.Handle,
            in powerSettingId,
            0
        );

        if (handle == 0)
        {
            Debug.WriteLine(
                $"Failed to register power setting notification #{powerSettingId}. "
                    + $"Error {Marshal.GetLastWin32Error()}."
            );

            return null;
        }

        return new PowerSettingNotification(handle, powerSettingId, callback);
    }
}

public partial class PowerSettingNotification
{
    public static class Ids
    {
        public static Guid ConsoleDisplayStateChanged { get; } =
            Guid.Parse("6FE69556-704A-47A0-8F24-C28D936FDA47");
        public static Guid MonitorPowerStateChanged { get; } =
            Guid.Parse("02731015-4510-4526-99E6-E5A17EBD1AEA");
        public static Guid PowerSavingStatusChanged { get; } =
            Guid.Parse("E00958C0-C213-4ACE-AC77-FECCED2EEEA5");
        public static Guid SessionDisplayStatusChanged { get; } =
            Guid.Parse("2B84C20E-AD23-4ddf-93DB-05FFBD7EFCA5");
        public static Guid AwayModeChanged { get; } =
            Guid.Parse("98A7F580-01F7-48AA-9C0F-44352C29E5C0");
    }
}
