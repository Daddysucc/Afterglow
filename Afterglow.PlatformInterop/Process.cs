using System;
using System.Diagnostics;
using System.Runtime.InteropServices;
using System.Text;
using Afterglow.PlatformInterop.Internal;

namespace Afterglow.PlatformInterop;

public partial class Process(nint handle) : NativeResource(handle)
{
    public string? TryGetExecutableFilePath()
    {
        var buffer = new StringBuilder(1024);
        var bufferSize = (uint)buffer.Capacity;

        return NativeMethods.QueryFullProcessImageName(Handle, 0, buffer, ref bufferSize)
            ? buffer.ToString()
            : null;
    }

    // When the process started, which tells it apart from a later process given the same ID
    public DateTimeOffset? TryGetStartTime() =>
        NativeMethods.GetProcessTimes(Handle, out var creationTime, out _, out _, out _)
        && creationTime > 0
            ? DateTimeOffset.FromFileTime(creationTime)
            : null;

    protected override void Dispose(bool disposing)
    {
        if (!NativeMethods.CloseHandle(Handle))
        {
            Debug.WriteLine(
                $"Failed to dispose process #{Handle}. " + $"Error {Marshal.GetLastWin32Error()}."
            );
        }
    }
}

public partial class Process
{
    // The only access ever asked for: limited information (the executable's path and the start
    // time), which every process grants unless it's protected, and which can't read or change it
    private const uint QueryLimitedInformation = 0x1000;

    public static Process? TryGet(int processId)
    {
        var handle = NativeMethods.OpenProcess(QueryLimitedInformation, false, (uint)processId);

        if (handle == 0)
        {
            Debug.WriteLine(
                $"Failed to open process #{processId}. " + $"Error {Marshal.GetLastWin32Error()}."
            );

            return null;
        }

        return new Process(handle);
    }
}
