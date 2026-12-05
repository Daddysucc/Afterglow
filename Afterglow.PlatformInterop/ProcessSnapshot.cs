using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Runtime.InteropServices;
using Afterglow.PlatformInterop.Internal;
using Microsoft.Win32.SafeHandles;

namespace Afterglow.PlatformInterop;

/// <param name="ExeFileName">The executable's file name (e.g. <c>game.exe</c>), without its folder.</param>
public readonly record struct ProcessSnapshotEntry(
    int ProcessId,
    int ParentProcessId,
    string ExeFileName
);

/// <summary>
/// Lists running processes, and names a process by its ID, without opening any of them: only
/// what Windows hands out to every application (no access to the processes is asked for, so
/// processes protected by anti-cheat are listed like any other).
/// </summary>
public static class ProcessSnapshot
{
    private const uint SnapProcess = 0x00000002;

    /// <summary>
    /// Takes a snapshot of the running processes, with their parents and executables' file names.
    /// Returns <c>null</c> if it can't be taken.
    /// </summary>
    public static IReadOnlyList<ProcessSnapshotEntry>? TryTake()
    {
        try
        {
            using var snapshot = NativeMethods.CreateToolhelp32Snapshot(SnapProcess, 0);
            if (snapshot.IsInvalid)
            {
                Debug.WriteLine(
                    "Failed to take a process snapshot. " + $"Error {Marshal.GetLastWin32Error()}."
                );

                return null;
            }

            var entries = new List<ProcessSnapshotEntry>(256);
            var entry = new ProcessEntry32 { Size = (uint)Marshal.SizeOf<ProcessEntry32>() };

            if (!NativeMethods.Process32First(snapshot, ref entry))
                return entries;

            do
            {
                entries.Add(
                    new ProcessSnapshotEntry(
                        (int)entry.ProcessId,
                        (int)entry.ParentProcessId,
                        entry.ExeFile ?? ""
                    )
                );
            } while (NativeMethods.Process32Next(snapshot, ref entry));

            return entries;
        }
        catch (Exception ex) when (ex is DllNotFoundException or EntryPointNotFoundException)
        {
            return null;
        }
    }

    /// <summary>
    /// The file name of a process's executable (e.g. <c>game.exe</c>), by its ID, without
    /// opening the process, or <c>null</c> if it isn't running or can't be named.
    /// </summary>
    public static string? TryGetExeFileName(int processId) =>
        TryGetImagePath(processId) is { } imagePath
        && Path.GetFileName(imagePath) is { Length: > 0 } fileName
            ? fileName
            : null;

    /// <summary>
    /// The full path of a process's executable, by its ID, without opening the process, in the
    /// kernel's own form (e.g. <c>\Device\HarddiskVolume3\Games\game.exe</c>), or <c>null</c>
    /// if it isn't running or can't be looked up. See <see cref="DosDevices"/> to turn it into
    /// an ordinary path.
    /// </summary>
    public static string? TryGetImagePath(int processId)
    {
        if (processId <= 0)
            return null;

        const int systemProcessIdInformation = 88;
        const int statusInfoLengthMismatch = unchecked((int)0xC0000004);

        // Enough for most paths; grown once if Windows asks for more
        var bufferSize = 1024;

        for (var attempt = 0; attempt < 2; attempt++)
        {
            var buffer = Marshal.AllocHGlobal(bufferSize);
            try
            {
                var information = new SystemProcessIdInformation
                {
                    ProcessId = processId,
                    ImageName = new UnicodeString
                    {
                        Length = 0,
                        MaximumLength = (ushort)bufferSize,
                        Buffer = buffer,
                    },
                };

                var status = NativeMethods.NtQuerySystemInformation(
                    systemProcessIdInformation,
                    ref information,
                    Marshal.SizeOf<SystemProcessIdInformation>(),
                    out _
                );

                if (
                    status == statusInfoLengthMismatch
                    && information.ImageName.MaximumLength > bufferSize
                )
                {
                    bufferSize = information.ImageName.MaximumLength;
                    continue;
                }

                if (status != 0 || information.ImageName.Length == 0)
                    return null;

                var imagePath = Marshal.PtrToStringUni(buffer, information.ImageName.Length / 2);
                return string.IsNullOrWhiteSpace(imagePath) ? null : imagePath;
            }
            catch (Exception ex) when (ex is DllNotFoundException or EntryPointNotFoundException)
            {
                return null;
            }
            finally
            {
                Marshal.FreeHGlobal(buffer);
            }
        }

        return null;
    }
}

/// <summary>
/// Which device each drive letter stands for (e.g. <c>C:</c> → <c>\Device\HarddiskVolume3</c>),
/// to turn the kernel's paths into ordinary ones. Drives that stand for a folder on another drive
/// (made with <c>subst</c>) aren't devices, and are left out.
/// </summary>
public static class DosDevices
{
    public static IReadOnlyDictionary<string, string> GetDriveDevices()
    {
        var devices = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
        var buffer = new char[1024];

        foreach (var root in Environment.GetLogicalDrives())
        {
            if (root.Length < 2 || root[1] != ':')
                continue;

            var drive = root[..2];

            try
            {
                var length = NativeMethods.QueryDosDevice(drive, buffer, buffer.Length);
                if (length == 0)
                    continue;

                // Several names may come back, each ending with a null; the first is in use
                var target = new string(buffer, 0, (int)length).Split((char)0)[0];
                if (target.StartsWith(@"\Device\", StringComparison.OrdinalIgnoreCase))
                    devices[drive] = target;
            }
            catch (Exception ex) when (ex is DllNotFoundException or EntryPointNotFoundException)
            {
                break;
            }
        }

        return devices;
    }
}

internal sealed class ToolhelpSnapshotHandle() : SafeHandleZeroOrMinusOneIsInvalid(true)
{
    protected override bool ReleaseHandle() => NativeMethods.CloseHandle(handle);
}

[StructLayout(LayoutKind.Sequential, CharSet = CharSet.Unicode)]
internal struct ProcessEntry32
{
    public uint Size;
    public uint Usage;
    public uint ProcessId;
    public nuint DefaultHeapId;
    public uint ModuleId;
    public uint Threads;
    public uint ParentProcessId;
    public int PriorityClassBase;
    public uint Flags;

    [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 260)]
    public string? ExeFile;
}

[StructLayout(LayoutKind.Sequential)]
internal struct UnicodeString
{
    public ushort Length;
    public ushort MaximumLength;
    public nint Buffer;
}

[StructLayout(LayoutKind.Sequential)]
internal struct SystemProcessIdInformation
{
    public nint ProcessId;
    public UnicodeString ImageName;
}
