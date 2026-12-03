using System;
using System.Diagnostics;
using System.Runtime.InteropServices;
using System.Threading;

namespace Afterglow.PlatformInterop;

/// <summary>
/// The lock screen's picture (through Windows.System.UserProfile.LockScreen, without the Windows
/// Runtime projections, which would weigh much more than this).
/// </summary>
/// <remarks>
/// Windows keeps a copy of the picture, so the file can change or go away afterwards. There's no
/// way for an app to turn Windows Spotlight (or a slideshow) back on: only the user can, in
/// Windows' settings.
/// </remarks>
public static unsafe partial class LockScreenImage
{
    private const string ClassName = "Windows.System.UserProfile.LockScreen";

    private static readonly Guid StaticsInterfaceId = new("3EE9D3AD-B607-40AE-B426-7631D9821269");
    private static readonly Guid RandomAccessStreamInterfaceId = new(
        "905A0FE1-BC53-11DF-8C49-001E4FC686DA"
    );
    private static readonly Guid AsyncInfoInterfaceId = new("00000036-0000-0000-C000-000000000046");
    private static readonly Guid StreamInterfaceId = new("0000000C-0000-0000-C000-000000000046");

    // Slots in the interfaces' tables, after IInspectable's six (QueryInterface, AddRef, Release,
    // GetIids, GetRuntimeClassName, GetTrustLevel)
    private const int GetImageStreamSlot = 7; // ILockScreenStatics
    private const int SetImageStreamAsyncSlot = 9; // ILockScreenStatics
    private const int GetStatusSlot = 7; // IAsyncInfo
    private const int GetErrorCodeSlot = 8; // IAsyncInfo

    // (after IUnknown's three)
    private const int ReadSlot = 3; // ISequentialStream

    // STGM_READ | STGM_SHARE_DENY_WRITE
    private const uint ReadMode = 0x0 | 0x20;

    // AsyncStatus
    private const int StartedStatus = 0;
    private const int CompletedStatus = 1;

    private static readonly TimeSpan Timeout = TimeSpan.FromSeconds(30);

    /// <summary>
    /// Sets the lock screen's picture to the given image file, and returns whether it took.
    /// </summary>
    /// <remarks>
    /// Waits until Windows has taken it in (usually a moment), so it's best called off the UI
    /// thread.
    /// </remarks>
    public static bool TrySet(string filePath) =>
        RunInMultithreadedApartment(() => TrySetCore(filePath));

    /// <summary>
    /// Saves the lock screen's current picture to the given file (as Windows has it, in whatever
    /// format that is), and returns whether it could.
    /// </summary>
    public static bool TrySave(string filePath) =>
        RunInMultithreadedApartment(() => TrySaveCore(filePath));

    // Windows finishes these calls in the background, which a single-threaded apartment (e.g. the
    // main thread, as when the desktop is restored before uninstalling) would have to pump
    // messages for while it waits, so from one of those they're made on a thread of their own
    private static bool RunInMultithreadedApartment(Func<bool> action)
    {
        if (Thread.CurrentThread.GetApartmentState() != ApartmentState.STA)
            return action();

        var result = false;
        var thread = new Thread(() => result = action()) { IsBackground = true };
        thread.SetApartmentState(ApartmentState.MTA);
        thread.Start();
        thread.Join();
        return result;
    }

    private static bool TrySetCore(string filePath)
    {
        nint stream = 0,
            randomAccessStream = 0,
            className = 0,
            statics = 0,
            action = 0,
            info = 0;

        try
        {
            if (
                SHCreateStreamOnFileEx(filePath, ReadMode, 0, false, 0, out stream) < 0
                || CreateRandomAccessStreamOverStream(
                    stream,
                    0,
                    RandomAccessStreamInterfaceId,
                    out randomAccessStream
                ) < 0
                || WindowsCreateString(ClassName, (uint)ClassName.Length, out className) < 0
                || RoGetActivationFactory(className, StaticsInterfaceId, out statics) < 0
            )
                return false;

            var setImageStreamAsync = (delegate* unmanaged[Stdcall]<nint, nint, nint*, int>)
                (*(void***)statics)[SetImageStreamAsyncSlot];
            if (setImageStreamAsync(statics, randomAccessStream, &action) < 0 || action == 0)
                return false;

            if (Marshal.QueryInterface(action, AsyncInfoInterfaceId, out info) < 0)
                return false;

            var getStatus = (delegate* unmanaged[Stdcall]<nint, int*, int>)
                (*(void***)info)[GetStatusSlot];
            var getErrorCode = (delegate* unmanaged[Stdcall]<nint, int*, int>)
                (*(void***)info)[GetErrorCodeSlot];

            // (it's quick, so it's waited for in small steps, rather than told when it's done)
            var stopwatch = Stopwatch.StartNew();
            var status = StartedStatus;
            while (
                getStatus(info, &status) >= 0
                && status == StartedStatus
                && stopwatch.Elapsed < Timeout
            )
                Thread.Sleep(50);

            if (status == CompletedStatus)
                return true;

            var errorCode = 0;
            getErrorCode(info, &errorCode);
            Debug.WriteLine($"Lock screen: status {status}, error 0x{errorCode:X8}");
            return false;
        }
        catch (Exception ex)
        {
            Debug.WriteLine($"Lock screen: {ex}");
            return false;
        }
        finally
        {
            foreach (var pointer in new[] { info, action, statics, randomAccessStream, stream })
            {
                if (pointer != 0)
                    Marshal.Release(pointer);
            }

            if (className != 0)
                WindowsDeleteString(className);
        }
    }

    private static bool TrySaveCore(string filePath)
    {
        nint className = 0,
            statics = 0,
            randomAccessStream = 0,
            stream = 0;
        string? tempFilePath = null;

        try
        {
            if (
                WindowsCreateString(ClassName, (uint)ClassName.Length, out className) < 0
                || RoGetActivationFactory(className, StaticsInterfaceId, out statics) < 0
            )
                return false;

            var getImageStream = (delegate* unmanaged[Stdcall]<nint, nint*, int>)
                (*(void***)statics)[GetImageStreamSlot];
            if (
                getImageStream(statics, &randomAccessStream) < 0
                || randomAccessStream == 0
                || CreateStreamOverRandomAccessStream(
                    randomAccessStream,
                    StreamInterfaceId,
                    out stream
                ) < 0
            )
                return false;

            var read = (delegate* unmanaged[Stdcall]<nint, byte*, uint, uint*, int>)
                (*(void***)stream)[ReadSlot];

            // (written next to it first, so that a picture is never left half-saved)
            tempFilePath = filePath + ".tmp";
            var length = 0L;
            using (var file = System.IO.File.Create(tempFilePath))
            {
                var buffer = new byte[81920];
                fixed (byte* pointer = buffer)
                {
                    while (true)
                    {
                        uint count = 0;
                        if (read(stream, pointer, (uint)buffer.Length, &count) < 0 || count == 0)
                            break;

                        file.Write(buffer, 0, (int)count);
                        length += count;
                    }
                }
            }

            if (length == 0)
            {
                System.IO.File.Delete(tempFilePath);
                return false;
            }

            System.IO.File.Move(tempFilePath, filePath, true);
            return true;
        }
        catch (Exception ex)
        {
            if (tempFilePath is not null)
            {
                try
                {
                    if (System.IO.File.Exists(tempFilePath))
                        System.IO.File.Delete(tempFilePath);
                }
                catch
                {
                    // Ignore cleanup errors
                }
            }

            Debug.WriteLine($"Lock screen: {ex}");
            return false;
        }
        finally
        {
            foreach (var pointer in new[] { stream, randomAccessStream, statics })
            {
                if (pointer != 0)
                    Marshal.Release(pointer);
            }

            if (className != 0)
                WindowsDeleteString(className);
        }
    }

    [LibraryImport("shlwapi.dll", StringMarshalling = StringMarshalling.Utf16)]
    private static partial int SHCreateStreamOnFileEx(
        string file,
        uint mode,
        uint attributes,
        [MarshalAs(UnmanagedType.Bool)] bool create,
        nint template,
        out nint stream
    );

    [LibraryImport("shcore.dll")]
    private static partial int CreateRandomAccessStreamOverStream(
        nint stream,
        int options,
        in Guid interfaceId,
        out nint randomAccessStream
    );

    [LibraryImport("shcore.dll")]
    private static partial int CreateStreamOverRandomAccessStream(
        nint randomAccessStream,
        in Guid interfaceId,
        out nint stream
    );

    [LibraryImport("combase.dll", StringMarshalling = StringMarshalling.Utf16)]
    private static partial int WindowsCreateString(string source, uint length, out nint value);

    [LibraryImport("combase.dll")]
    private static partial int WindowsDeleteString(nint value);

    [LibraryImport("combase.dll")]
    private static partial int RoGetActivationFactory(
        nint className,
        in Guid interfaceId,
        out nint factory
    );
}
