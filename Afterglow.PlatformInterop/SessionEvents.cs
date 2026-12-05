using System;
using Afterglow.PlatformInterop.Internal;
using PowerKit;

namespace Afterglow.PlatformInterop;

/// <summary>
/// Notifies about the computer shutting down, restarting, signing out, or going to sleep.
/// Callbacks run on the thread that owns the app's message window (the UI thread), and the
/// system waits for them to return (but only briefly).
/// </summary>
public static partial class SessionEvents
{
    private const int QueryEndSession = 0x0011;
    private const int EndSession = 0x0016;
    private const int PowerBroadcast = 0x0218;

    private const nint PowerSuspend = 0x0004;
    private const nint PowerResumeSuspend = 0x0007;
    private const nint PowerResumeAutomatic = 0x0012;

    /// <summary>
    /// Shutting down, restarting, or signing out is about to happen (ending is true), or was
    /// cancelled after all (ending is false).
    /// </summary>
    public static IDisposable RegisterSessionEnding(Action<bool> callback)
    {
        var query = WndProcSponge.Default.Listen(QueryEndSession, _ => callback(true));

        // Sent with a WParam of zero when the shutdown was cancelled (e.g. by another app)
        var end = WndProcSponge.Default.Listen(
            EndSession,
            m =>
            {
                if (m.WParam == 0)
                    callback(false);
            }
        );

        return Disposable.Create(() =>
        {
            query.Dispose();
            end.Dispose();
        });
    }

    private static readonly System.Threading.Lock LockRegGate = new();
    private static int _lockRegistrationCount;
    private static bool _isLockRegistered;

    /// <summary>
    /// The screen was locked (locked is true), or unlocked (locked is false).
    /// </summary>
    public static IDisposable RegisterLock(Action<bool> callback)
    {
        const int sessionChange = 0x02B1;
        const nint sessionLock = 0x7;
        const nint sessionUnlock = 0x8;
        const uint thisSessionOnly = 0;

        var handle = WndProcSponge.Default.Handle;
        using (LockRegGate.EnterScope())
        {
            if (_lockRegistrationCount++ == 0)
                _isLockRegistered = WTSRegisterSessionNotification(handle, thisSessionOnly);
        }

        var listener = WndProcSponge.Default.Listen(
            sessionChange,
            m =>
            {
                if (m.WParam == sessionLock)
                    callback(true);
                else if (m.WParam == sessionUnlock)
                    callback(false);
            }
        );

        var disposed = 0;
        return Disposable.Create(() =>
        {
            if (System.Threading.Interlocked.Exchange(ref disposed, 1) != 0)
                return;

            listener.Dispose();
            using (LockRegGate.EnterScope())
            {
                if (
                    _lockRegistrationCount > 0
                    && --_lockRegistrationCount == 0
                    && _isLockRegistered
                )
                {
                    WTSUnRegisterSessionNotification(handle);
                    _isLockRegistered = false;
                }
            }
        });
    }

    [System.Runtime.InteropServices.LibraryImport("wtsapi32.dll")]
    [return: System.Runtime.InteropServices.MarshalAs(
        System.Runtime.InteropServices.UnmanagedType.Bool
    )]
    private static partial bool WTSRegisterSessionNotification(nint window, uint flags);

    [System.Runtime.InteropServices.LibraryImport("wtsapi32.dll")]
    [return: System.Runtime.InteropServices.MarshalAs(
        System.Runtime.InteropServices.UnmanagedType.Bool
    )]
    private static partial bool WTSUnRegisterSessionNotification(nint window);

    /// <summary>
    /// The computer was woken up by someone (rather than only by a timer, e.g. for Windows Update
    /// or maintenance): sent along with the wake-up, or later, once someone uses the keyboard or
    /// mouse after a wake-up that happened by itself.
    /// </summary>
    public static IDisposable RegisterUserPresentResume(Action callback) =>
        WndProcSponge.Default.Listen(
            PowerBroadcast,
            m =>
            {
                if (m.WParam == PowerResumeSuspend)
                    callback();
            }
        );

    /// <summary>
    /// The computer is going to sleep (suspending is true), or has woken up (suspending is false).
    /// </summary>
    public static IDisposable RegisterSleep(Action<bool> callback) =>
        WndProcSponge.Default.Listen(
            PowerBroadcast,
            m =>
            {
                if (m.WParam == PowerSuspend)
                    callback(true);
                // Both are sent when the user wakes it up, so this may be reported twice
                else if (m.WParam is PowerResumeAutomatic or PowerResumeSuspend)
                    callback(false);
            }
        );
}
