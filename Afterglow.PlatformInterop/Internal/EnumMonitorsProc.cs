namespace Afterglow.PlatformInterop.Internal;

internal delegate bool EnumMonitorsProc(
    nint hMonitor,
    nint hdcMonitor,
    nint lprcMonitor,
    nint dwData
);
