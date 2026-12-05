using System;
using System.Collections.Generic;
using System.Runtime.InteropServices;
using System.Runtime.InteropServices.Marshalling;

namespace Afterglow.PlatformInterop;

/// <summary>
/// The desktop wallpaper, set on each display separately (through the shell's IDesktopWallpaper).
/// </summary>
/// <remarks>
/// Talks to Explorer, so calls can take a moment: best made off the UI thread.
/// </remarks>
public sealed partial class DesktopWallpaper : IDisposable
{
    private static readonly Guid ClassId = new("C2CF3110-460E-4FC1-B9D0-8A1C0C9CC4BD");
    private static readonly Guid InterfaceId = new("B92B56A9-8B55-4E14-9A89-0199BBB6F93B");

    // CLSCTX_INPROC_SERVER | CLSCTX_LOCAL_SERVER
    private const uint ClassContext = 0x1 | 0x4;

    // DESKTOP_WALLPAPER_POSITION.DWPOS_FILL
    public const int FillPosition = 4;

    private readonly IDesktopWallpaper _wallpaper;

    private DesktopWallpaper(IDesktopWallpaper wallpaper) => _wallpaper = wallpaper;

    /// <summary>
    /// Connects to the shell's desktop wallpaper, or returns null if it isn't available (e.g. no
    /// Explorer running).
    /// </summary>
    public static DesktopWallpaper? TryCreate()
    {
        var result = CoCreateInstance(ClassId, 0, ClassContext, InterfaceId, out var pointer);
        if (result < 0 || pointer == 0)
            return null;

        try
        {
            var wallpaper = (IDesktopWallpaper)
                new StrategyBasedComWrappers().GetOrCreateObjectForComInstance(
                    pointer,
                    CreateObjectFlags.UniqueInstance
                );

            return new DesktopWallpaper(wallpaper);
        }
        catch
        {
            return null;
        }
        finally
        {
            Marshal.Release(pointer);
        }
    }

    /// <summary>
    /// Displays that are connected right now: their IDs (as the shell knows them) and bounds.
    /// </summary>
    public IReadOnlyList<(string Id, Rect Bounds)> GetMonitors()
    {
        var monitors = new List<(string, Rect)>();
        var count = _wallpaper.GetMonitorDevicePathCount();

        for (var i = 0u; i < count; i++)
        {
            try
            {
                var id = _wallpaper.GetMonitorDevicePathAt(i);

                // Fails for displays that the shell remembers but aren't connected
                var bounds = _wallpaper.GetMonitorRECT(id);
                if (bounds.Right > bounds.Left && bounds.Bottom > bounds.Top)
                    monitors.Add((id, bounds));
            }
            catch (COMException) { }
        }

        return monitors;
    }

    /// <summary>
    /// The image file shown on the given display, an empty string if there isn't one (a solid
    /// color), or null if it can't be told.
    /// </summary>
    public string? TryGetWallpaper(string monitorId)
    {
        try
        {
            var path = _wallpaper.GetWallpaper(monitorId);
            return string.IsNullOrWhiteSpace(path) ? "" : path;
        }
        catch (COMException)
        {
            return null;
        }
    }

    /// <summary>
    /// Shows a solid color (the background color chosen in Windows' settings) instead of an
    /// image, on every display (Windows doesn't have it per display).
    /// </summary>
    public static void ShowSolidColor()
    {
        // SPI_SETDESKWALLPAPER, with SPIF_UPDATEINIFILE | SPIF_SENDCHANGE
        const uint setDesktopWallpaper = 0x0014;
        const uint updateAndAnnounce = 0x1 | 0x2;

        SystemParametersInfo(setDesktopWallpaper, 0, "", updateAndAnnounce);
    }

    /// <summary>
    /// Windows' own default wallpaper, if it's there.
    /// </summary>
    public static string? TryGetDefaultWallpaper()
    {
        var path = System.IO.Path.Combine(
            Environment.GetFolderPath(Environment.SpecialFolder.Windows),
            "Web",
            "Wallpaper",
            "Windows",
            "img0.jpg"
        );

        return System.IO.File.Exists(path) ? path : null;
    }

    [LibraryImport(
        "user32.dll",
        EntryPoint = "SystemParametersInfoW",
        StringMarshalling = StringMarshalling.Utf16
    )]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static partial bool SystemParametersInfo(
        uint action,
        uint param,
        string value,
        uint flags
    );

    public void SetWallpaper(string monitorId, string filePath) =>
        _wallpaper.SetWallpaper(monitorId, filePath);

    /// <summary>
    /// How long a slideshow shows each picture (whether or not one is on), or null if it can't be
    /// told. Setting it keeps the slideshow's other options (e.g. shuffling).
    /// </summary>
    public TimeSpan? SlideshowInterval
    {
        get
        {
            try
            {
                _wallpaper.GetSlideshowOptions(out _, out var tick);
                return TimeSpan.FromMilliseconds(tick);
            }
            catch (COMException)
            {
                return null;
            }
        }
        set
        {
            if (value is not { } interval)
                return;

            _wallpaper.GetSlideshowOptions(out var options, out _);
            _wallpaper.SetSlideshowOptions(
                options,
                (uint)
                    Math.Clamp(
                        interval.TotalMilliseconds,
                        1,
                        LongestSlideshowInterval.TotalMilliseconds
                    )
            );
        }
    }

    /// <summary>
    /// The longest a slideshow can show each picture for (the longest a window's timer can run,
    /// about 24.8 days).
    /// </summary>
    public static TimeSpan LongestSlideshowInterval { get; } =
        TimeSpan.FromMilliseconds(int.MaxValue);

    /// <summary>
    /// The background color, as Windows' COLORREF (0x00BBGGRR): shown where there's no image, or
    /// around one that doesn't fill the display.
    /// </summary>
    public uint BackgroundColor => _wallpaper.GetBackgroundColor();

    // How images are fitted to the displays (for all of them at once); DESKTOP_WALLPAPER_POSITION:
    // center 0, tile 1, stretch 2, fit 3, fill 4, span 5
    public int Position
    {
        get => _wallpaper.GetPosition();
        set => _wallpaper.SetPosition(value);
    }

    public void Dispose()
    {
        if (_wallpaper is IDisposable disposable)
            disposable.Dispose();
    }

    [LibraryImport("ole32.dll")]
    private static partial int CoCreateInstance(
        in Guid classId,
        nint outer,
        uint classContext,
        in Guid interfaceId,
        out nint pointer
    );

    // Only the methods in use, in the interface's order (up to the last one used)
    [GeneratedComInterface(StringMarshalling = StringMarshalling.Utf16)]
    [Guid("B92B56A9-8B55-4E14-9A89-0199BBB6F93B")]
    internal partial interface IDesktopWallpaper
    {
        void SetWallpaper(string? monitorId, string wallpaper);

        string GetWallpaper(string? monitorId);

        string GetMonitorDevicePathAt(uint monitorIndex);

        uint GetMonitorDevicePathCount();

        Rect GetMonitorRECT(string monitorId);

        void SetBackgroundColor(uint color);

        uint GetBackgroundColor();

        void SetPosition(int position);

        int GetPosition();

        // (IShellItemArray, not used)
        void SetSlideshow(nint items);

        nint GetSlideshow();

        void SetSlideshowOptions(int options, uint slideshowTick);

        void GetSlideshowOptions(out int options, out uint slideshowTick);
    }
}
