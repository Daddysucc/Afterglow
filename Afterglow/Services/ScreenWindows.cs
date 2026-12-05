using System;
using System.Collections.Generic;
using System.IO;
using Afterglow.Core;
using Afterglow.PlatformInterop;
using Process = Afterglow.PlatformInterop.Process;

namespace Afterglow.Services;

/// <summary>
/// The windows on screen and the processes behind them, as game detection and the whitelist
/// see them. Only reads what Windows hands out to every application: windows, processes' paths
/// by ID (without opening them), and, where a process allows it, its path and start time (opened
/// only to query limited information, and closed right after). Never reads a process's memory or
/// modules.
/// </summary>
internal static class ScreenWindows
{
    /// <summary>
    /// The visible top-level windows of other applications, front to back (which may still be
    /// minimized, cloaked, or off screen). Tool windows (floating palettes, overlays) are left
    /// out, and so are this app's own windows.
    /// </summary>
    public static IReadOnlyList<IScreenWindow> GetVisible()
    {
        var windows = Window.GetAllVisible();
        var result = new List<IScreenWindow>(windows.Count);

        foreach (var window in windows)
        {
            var (processId, threadId) = window.GetProcessAndThreadId();
            if (processId <= 0 || processId == Environment.ProcessId)
                continue;

            if (window.IsToolWindow())
                continue;

            result.Add(new Win32ScreenWindow(window, processId, threadId));
        }

        return result;
    }

    /// <summary>
    /// The process a window shows: its own, or, for a Microsoft Store app's frame (owned by
    /// <c>ApplicationFrameHost.exe</c>), the app's. <c>null</c> if the app can't be found (it's
    /// starting, closing, or suspended).
    /// </summary>
    public static int? TryResolveAppProcessId(Window window, int processId) =>
        UwpWindows.IsFrame(window.TryGetClassName())
            ? UwpWindows.ResolveAppProcessId(processId, window.GetChildWindows())
            : processId;
}

/// <summary>
/// What can be learned about processes without reading their memory, shared by everything that
/// looks at them.
/// </summary>
internal sealed class Win32Processes : IProcessDetailsSource
{
    // Drives are looked up again for a path on an unknown device, but not more often
    private readonly DevicePathMap _devicePaths = new(
        DosDevices.GetDriveDevices,
        () => DateTimeOffset.Now,
        TimeSpan.FromSeconds(30)
    );

    public static Win32Processes Instance { get; } = new();

    public ProcessDetails GetProcessDetails(int processId)
    {
        string? path = null;
        DateTimeOffset? startTime = null;

        // Limited information only; protected processes refuse even that, which is expected
        using (var process = Process.TryGet(processId))
        {
            if (process is not null)
            {
                path = process.TryGetExecutableFilePath();
                startTime = process.TryGetStartTime();
            }
        }

        // Processes that refuse to be opened (e.g. games protected by anti-cheat) still have
        // their path looked up by ID, in the kernel's form, turned into an ordinary one if its
        // drive can be told, or else at least the file name
        string? exeFileName = null;
        if (path is null && ProcessSnapshot.TryGetImagePath(processId) is { } imagePath)
        {
            path = _devicePaths.TryConvert(imagePath);
            if (path is null)
                exeFileName = Path.GetFileName(imagePath);
        }

        return new ProcessDetails(exeFileName, path, startTime);
    }

    /// <summary>
    /// The full path of the application a window shows (for a Microsoft Store app's frame, the
    /// app's own), or <c>null</c> if it can't be found.
    /// </summary>
    public string? TryGetAppExecutableFilePath(Window window)
    {
        var processId = window.GetProcessId();
        if (processId <= 0)
            return null;

        return ScreenWindows.TryResolveAppProcessId(window, processId) is > 0 and var appId
            ? GetProcessDetails(appId).ExecutableFilePath
            : null;
    }
}

internal sealed class Win32ScreenWindow(Window window, int processId, int threadId) : IScreenWindow
{
    // Windows smaller than this (in either direction) are helpers, not where anything is shown
    private const int MinShownSize = 64;

    public nint Handle => window.Handle;

    public int ProcessId => processId;

    public int ThreadId => threadId;

    public int? TryResolveAppProcessId() => ScreenWindows.TryResolveAppProcessId(window, processId);

    public string? TryGetTitle() => window.TryGetTitle();

    public string? TryGetMonitor() => window.TryGetMonitorDeviceName();

    public ScreenRect? TryGetBounds() =>
        window.TryGetFrameBounds() is { } rect
            ? new ScreenRect(rect.Left, rect.Top, rect.Right, rect.Bottom)
            : null;

    public ScreenRect? TryGetMonitorBounds() =>
        window.TryGetMonitor()?.TryGetBounds() is { } rect
            ? new ScreenRect(rect.Left, rect.Top, rect.Right, rect.Bottom)
            : null;

    // Opacity is only read for layered windows that aren't click-through already
    public CoverStyle GetCoverStyle()
    {
        var (isClickThrough, isLayered, isTopmost, isNoActivate) = window.GetOverlayStyles();
        if (!isLayered || isClickThrough)
            return new CoverStyle(isClickThrough, isLayered, isTopmost, isNoActivate);

        var attributes = window.TryGetLayeredAttributes();
        return new CoverStyle(
            isClickThrough,
            IsLayered: true,
            isTopmost,
            isNoActivate,
            attributes is { } known ? known.Alpha ?? (byte)255 : null,
            attributes?.IsColorKeyed ?? false
        );
    }

    public bool IsShellWindow() => window.IsSystemWindow();

    public nint GetRootOwnerHandle() => window.GetRootOwnerHandle();

    public bool IsShown() =>
        window.IsShown()
        && window.TryGetRect() is { } rect
        && rect.Right - rect.Left >= MinShownSize
        && rect.Bottom - rect.Top >= MinShownSize;
}
