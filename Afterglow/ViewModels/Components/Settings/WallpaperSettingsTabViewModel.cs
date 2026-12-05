using System;
using System.Collections.Generic;
using System.Globalization;
using System.Runtime.InteropServices;
using Afterglow.Core;
using Afterglow.Localization;
using Afterglow.Services;
using Avalonia;
using Avalonia.Media;
using Avalonia.Media.Imaging;
using Avalonia.Platform;
using CommunityToolkit.Mvvm.Input;
using PowerKit.Extensions;

namespace Afterglow.ViewModels.Components.Settings;

/// <summary>
/// One of the colors the Windows accent color takes through the day, as it looks on the screen.
/// </summary>
public record AccentSwatch(string HourText, IBrush Brush, bool IsNow, string ToolTip);

/// <summary>
/// The dynamic sky wallpaper (and the lock screen and accent color that go with it).
/// </summary>
public partial class WallpaperSettingsTabViewModel : SettingsTabViewModelBase
{
    private readonly IDisposable? _dashboardSubscription;
    private readonly WallpaperService? _wallpaperService;

    public WallpaperSettingsTabViewModel(
        SettingsService settingsService,
        LocalizationManager localizationManager,
        // (left out in tests that don't need them)
        DashboardViewModel? dashboard = null,
        WallpaperService? wallpaperService = null
    )
        : base(settingsService, localizationManager, 3)
    {
        Dashboard = dashboard;
        _wallpaperService = wallpaperService;

        // The preview follows the time of day (refreshed once a minute, or as the sky changes
        // while stepping through the day)
        _dashboardSubscription = dashboard?.WatchProperties(
            [o => o.Instant, o => o.IsSteppingThroughDay, o => o.WallpaperStatusText],
            OnDashboardChanged
        );
    }

    public override string DisplayName => LocalizationManager.WallpaperTabName;

    protected override void ResetTabSettings(SettingsService defaults)
    {
        SettingsService.IsDynamicWallpaperEnabled = defaults.IsDynamicWallpaperEnabled;
        SettingsService.IsWallpaperSpanningMonitors = defaults.IsWallpaperSpanningMonitors;
        SettingsService.IsAccentColorMatched = defaults.IsAccentColorMatched;
        SettingsService.IsLockScreenMatched = defaults.IsLockScreenMatched;
    }

    // For stepping through the day (trying out the dynamic wallpaper)
    public DashboardViewModel? Dashboard { get; }

    public bool IsDynamicWallpaperEnabled
    {
        get => SettingsService.IsDynamicWallpaperEnabled;
        set => SettingsService.IsDynamicWallpaperEnabled = value;
    }

    public bool IsWallpaperSpanningMonitors
    {
        get => SettingsService.IsWallpaperSpanningMonitors;
        set => SettingsService.IsWallpaperSpanningMonitors = value;
    }

    public bool IsWallpaperSeparate => !IsWallpaperSpanningMonitors;

    [RelayCommand]
    private void SpanMonitors() => IsWallpaperSpanningMonitors = true;

    [RelayCommand]
    private void SeparateMonitors() => IsWallpaperSpanningMonitors = false;

    public bool IsAccentColorMatched
    {
        get => SettingsService.IsAccentColorMatched;
        set => SettingsService.IsAccentColorMatched = value;
    }

    public bool IsLockScreenMatched
    {
        get => SettingsService.IsLockScreenMatched;
        set => SettingsService.IsLockScreenMatched = value;
    }

    // The weather needs to know where the user is (set on the Schedule page)
    public bool IsLocationMissing => SettingsService.Location is not { IsValid: true };

    // ---- Preview ----

    private DateTimeOffset _lastRefresh = DateTimeOffset.MinValue;
    private readonly System.Diagnostics.Stopwatch _previewRefreshWatch = new();
    private static readonly TimeSpan MinimumPreviewRefreshInterval = TimeSpan.FromMilliseconds(250);
    private double _lastElevation = double.NaN;

    private void OnDashboardChanged()
    {
        if (Dashboard is not { } dashboard)
            return;

        // (the time moves on 20 times a second while things change, which the preview doesn't
        // need to follow: live, the sun moves less than a quarter of a degree a minute, so it's
        // refreshed once a minute, and while stepping through the day, as the sun moves visibly)
        var isDue = (dashboard.Instant - _lastRefresh).Duration() >= TimeSpan.FromMinutes(1);
        var elevation =
            isDue || dashboard.IsSteppingThroughDay ? dashboard.SunElevation : double.NaN;
        // (and while the 24-hour preview plays, the sun moves so fast that it's drawn at most a
        // few times a second, as drawing the sky takes a moment)
        var isThrottled =
            dashboard.IsCyclePreviewEnabled
            && _previewRefreshWatch.IsRunning
            && _previewRefreshWatch.Elapsed < MinimumPreviewRefreshInterval;
        if (isThrottled || (!isDue && !(Math.Abs(elevation - _lastElevation) >= 0.5)))
        {
            // (the weather changing changes the sky too)
            if (NotifySkyStatusTextIfChanged())
                RefreshSky();
            return;
        }

        _lastRefresh = dashboard.Instant;
        _lastElevation = elevation;
        _previewRefreshWatch.Restart();

        RefreshSky();
        NotifySkyStatusTextIfChanged();
        OnPropertyChanged(nameof(AccentNowBrush));
        TaskbarLook = PlatformInterop.AccentColor.GetTaskbarLook();
        OnPropertyChanged(nameof(AccentNowTaskbarBrush));
        OnPropertyChanged(nameof(AccentNowTaskbarBorderBrush));
        OnPropertyChanged(nameof(AccentNowTaskbarIconBrush));
        OnPropertyChanged(nameof(AccentNowIndicatorBrush));
        OnPropertyChanged(nameof(AccentNowText));
        OnPropertyChanged(nameof(AccentSwatches));
    }

    private string? _notifiedSkyStatusText;

    // (whether it changed)
    private bool NotifySkyStatusTextIfChanged()
    {
        var text = SkyStatusText;
        if (text == _notifiedSkyStatusText)
            return false;

        _notifiedSkyStatusText = text;
        OnPropertyChanged(nameof(SkyStatusText));
        return true;
    }

    private static Color ToColor(WallpaperColor color) =>
        Color.FromRgb(color.Red, color.Green, color.Blue);

    // The sky as the wallpaper shows it now (or at the time stepped to), drawn the same way:
    // with the weather, the moon, the glow of towns, and the glow around the sun where it is
    // (squeezed into the preview, as the whole screen is). Before the weather is known, a clear
    // sky for where the sun is.
    private SkyGradient GetPreviewGradient() =>
        _wallpaperService?.ComputeCurrentGradient()
        ?? DynamicWallpaper.ComputeSkyGradient(
            Dashboard?.SunElevation ?? 30,
            Dashboard?.SunAzimuth ?? 180,
            Dashboard?.Instant ?? DateTimeOffset.Now,
            SettingsService.Location,
            SkyConditions.Clear
        );

    // (small: it's only a preview, and it's drawn again once a minute)
    private const int PreviewWidth = 320;
    private const int PreviewHeight = 180;

    private SkyGradient? _previewGradient;
    private IBrush? _skyBrush;
    private (IBrush Left, IBrush Right)? _spannedSkyBrushes;

    private SkyGradient PreviewGradient => _previewGradient ??= GetPreviewGradient();

    // The sky drawn the way the wallpaper draws it, at the given size
    private static WriteableBitmap RenderSky(SkyGradient gradient, int width, int height)
    {
        var pixels = WallpaperService.RenderGradientPixels(gradient, width, height);
        var bitmap = new WriteableBitmap(
            new PixelSize(width, height),
            new Vector(96, 96),
            PixelFormat.Rgba8888,
            AlphaFormat.Opaque
        );

        using var buffer = bitmap.Lock();
        for (var y = 0; y < height; y++)
            Marshal.Copy(pixels, y * width * 4, buffer.Address + y * buffer.RowBytes, width * 4);

        return bitmap;
    }

    public IBrush SkyBrush =>
        _skyBrush ??= new ImageBrush(RenderSky(PreviewGradient, PreviewWidth, PreviewHeight))
        {
            Stretch = Stretch.Fill,
        };

    // The two monitors in the picture of one sky spanning them (78 and 54 wide, 2 apart, and
    // the bigger one 44 high): one sky, drawn across both, each showing its part of it
    private const double SpannedWidth = 78 + 2 + 54;
    private const double SpannedHeight = 44;

    private (IBrush Left, IBrush Right) SpannedSkyBrushes
    {
        get
        {
            if (_spannedSkyBrushes is { } brushes)
                return brushes;

            var bitmap = RenderSky(PreviewGradient, 402, 132);
            // (the smaller monitor is 32 high, lined up with the bigger one's bottom, so it shows
            // the lower part of the sky)
            IBrush At(double left, double top) =>
                new ImageBrush(bitmap)
                {
                    Stretch = Stretch.Fill,
                    DestinationRect = new RelativeRect(
                        left,
                        top,
                        SpannedWidth,
                        SpannedHeight,
                        RelativeUnit.Absolute
                    ),
                };

            brushes = (At(0, 0), At(-(78 + 2), -(44 - 32)));
            _spannedSkyBrushes = brushes;
            return brushes;
        }
    }

    public IBrush SpannedSkyLeftBrush => SpannedSkyBrushes.Left;

    public IBrush SpannedSkyRightBrush => SpannedSkyBrushes.Right;

    // (the glow around the sun, as the wallpaper shows it)
    public IBrush SkyDotBrush =>
        new SolidColorBrush(ToColor(PreviewGradient.Glow.ToWallpaperColor()));

    // Draws the preview again (for the time it's at now, and the weather)
    private void RefreshSky()
    {
        _previewGradient = null;
        _skyBrush = null;
        _spannedSkyBrushes = null;
        OnPropertyChanged(nameof(SkyBrush));
        OnPropertyChanged(nameof(SkyDotBrush));
        OnPropertyChanged(nameof(SpannedSkyLeftBrush));
        OnPropertyChanged(nameof(SpannedSkyRightBrush));
    }

    // e.g. "Live · Partly cloudy", or "Previewing 16:30 · Clear"
    public string SkyStatusText
    {
        get
        {
            var time = Dashboard is { IsSteppingThroughDay: true } dashboard
                ? dashboard.SteppedTimeText
                : LocalizationManager.LiveLabel;

            return Dashboard?.WallpaperStatusText is { } sky ? time + " · " + sky : time;
        }
    }

    private (byte Red, byte Green, byte Blue) GetAccentAt(DateTimeOffset instant) =>
        Dashboard?.GetSeenAccentAt(instant) ?? (0x52, 0x8E, 0xE0);

    private static Color ToColor((byte Red, byte Green, byte Blue) color) =>
        Color.FromRgb(color.Red, color.Green, color.Blue);

    private static string ToHex((byte Red, byte Green, byte Blue) color) =>
        $"#{color.Red:X2}{color.Green:X2}{color.Blue:X2}";

    private DateTimeOffset Now => Dashboard?.Instant ?? DateTimeOffset.Now;

    // The accent color as it looks now
    public IBrush AccentNowBrush => new SolidColorBrush(ToColor(GetAccentAt(Now)));

    // The taskbar in the preview looks as Windows' does: light or dark (as Windows is set, which
    // may differ from this app), and in dark mode tinted with the accent color a little, if
    // Windows is set to show it there
    // (read once per refresh of the preview, rather than for each of its colors)
    private (bool IsLight, bool IsAccentShown) TaskbarLook { get; set; } =
        PlatformInterop.AccentColor.GetTaskbarLook();

    public IBrush AccentNowTaskbarBrush =>
        TaskbarLook switch
        {
            { IsLight: true } => new SolidColorBrush(Color.Parse("#F0F0F0")),
            { IsAccentShown: true } => new SolidColorBrush(
                Utils.TemperatureColors.Mix(Color.Parse("#1D1D1D"), ToColor(GetAccentAt(Now)), 0.3)
            ),
            _ => new SolidColorBrush(Color.Parse("#222222")),
        };

    public IBrush AccentNowTaskbarBorderBrush =>
        new SolidColorBrush(Color.Parse(TaskbarLook.IsLight ? "#D7D7D7" : "#313131"));

    // (the app icons on it)
    public IBrush AccentNowTaskbarIconBrush =>
        new SolidColorBrush(Color.Parse(TaskbarLook.IsLight ? "#1F000000" : "#29FFFFFF"));

    // (the line under the open app, in the shade Windows uses for it: darker on a light
    // taskbar, lighter on a dark one)
    public IBrush AccentNowIndicatorBrush
    {
        get
        {
            var accent = ToColor(GetAccentAt(Now));
            return new SolidColorBrush(
                TaskbarLook.IsLight
                    ? Utils.TemperatureColors.Mix(accent, Colors.Black, 0.25)
                    : Utils.TemperatureColors.Mix(accent, Colors.White, 0.3)
            );
        }
    }

    // e.g. "Now (21:00): #2C3954"
    public string AccentNowText =>
        string.Format(
            LocalizationManager.AccentNowText,
            Now.ToString("t", CultureInfo.CurrentCulture),
            ToHex(GetAccentAt(Now))
        );

    // The accent color every two hours through today
    public IReadOnlyList<AccentSwatch> AccentSwatches
    {
        get
        {
            var now = Now;
            var dayStart = now - now.TimeOfDay;
            var swatches = new List<AccentSwatch>();

            // (the swatch closest to now, wrapping around midnight)
            var nowHour = (int)Math.Round(now.TimeOfDay.TotalHours / 2) % 12 * 2;

            for (var hour = 0; hour < 24; hour += 2)
            {
                var instant = dayStart.AddHours(hour);
                var accent = GetAccentAt(instant);
                var isNow = hour == nowHour;

                swatches.Add(
                    new AccentSwatch(
                        hour.ToString("00", CultureInfo.InvariantCulture),
                        new SolidColorBrush(ToColor(accent)),
                        isNow,
                        instant.ToString("t", CultureInfo.CurrentCulture) + " · " + ToHex(accent)
                    )
                );
            }

            return swatches;
        }
    }

    protected override void Dispose(bool disposing)
    {
        if (disposing)
            _dashboardSubscription?.Dispose();

        base.Dispose(disposing);
    }
}
