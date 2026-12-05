using System.Runtime.InteropServices;
using System.Text;

namespace Afterglow.PlatformInterop.Internal;

internal static partial class NativeMethods
{
    private const string Kernel32 = "kernel32.dll";

    [DllImport(Kernel32, SetLastError = true)]
    public static extern nint OpenProcess(uint processAccess, bool bInheritHandle, uint processId);

    [DllImport(Kernel32, SetLastError = true, CharSet = CharSet.Unicode)]
    public static extern bool QueryFullProcessImageName(
        nint hPrc,
        uint dwFlags,
        StringBuilder lpExeName,
        ref uint lpdwSize
    );

    [DllImport(Kernel32, SetLastError = true)]
    public static extern bool CloseHandle(nint hObj);

    [DllImport(Kernel32, SetLastError = true)]
    public static extern bool GetProcessTimes(
        nint hProcess,
        out long lpCreationTime,
        out long lpExitTime,
        out long lpKernelTime,
        out long lpUserTime
    );

    [DllImport(Kernel32, SetLastError = true)]
    public static extern ToolhelpSnapshotHandle CreateToolhelp32Snapshot(
        uint dwFlags,
        uint th32ProcessId
    );

    [DllImport(Kernel32, SetLastError = true, EntryPoint = "Process32FirstW")]
    public static extern bool Process32First(
        ToolhelpSnapshotHandle hSnapshot,
        ref ProcessEntry32 lppe
    );

    [DllImport(Kernel32, SetLastError = true, EntryPoint = "Process32NextW")]
    public static extern bool Process32Next(
        ToolhelpSnapshotHandle hSnapshot,
        ref ProcessEntry32 lppe
    );

    [DllImport(
        Kernel32,
        SetLastError = true,
        CharSet = CharSet.Unicode,
        EntryPoint = "QueryDosDeviceW"
    )]
    public static extern uint QueryDosDevice(string lpDeviceName, char[] lpTargetPath, int ucchMax);

    [DllImport("ntdll.dll")]
    public static extern int NtQuerySystemInformation(
        int systemInformationClass,
        ref SystemProcessIdInformation systemInformation,
        int systemInformationLength,
        out int returnLength
    );

    [DllImport(Kernel32, SetLastError = true, CharSet = CharSet.Unicode)]
    public static extern nint GetModuleHandle(string? lpModuleName);
}
