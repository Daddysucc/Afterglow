using Afterglow.PlatformInterop.Internal;

namespace Afterglow.PlatformInterop;

/// <summary>
/// The corners of the app's own windows, which Windows 11 only rounds by itself for windows with
/// a regular title bar or a resizable frame.
/// </summary>
public static class WindowCorners
{
    // DWMWA_WINDOW_CORNER_PREFERENCE (Windows 11 and later; ignored before)
    private const int CornerPreferenceAttribute = 33;

    // DWMWCP_ROUND
    private const int RoundPreference = 2;

    /// <summary>
    /// Rounds the window's corners as Windows 11 does for its own windows (doing nothing on
    /// versions of Windows that don't round corners).
    /// </summary>
    public static void Round(nint handle)
    {
        if (handle == 0)
            return;

        var preference = RoundPreference;
        NativeMethods.DwmSetWindowAttribute(
            handle,
            CornerPreferenceAttribute,
            ref preference,
            sizeof(int)
        );
    }
}
