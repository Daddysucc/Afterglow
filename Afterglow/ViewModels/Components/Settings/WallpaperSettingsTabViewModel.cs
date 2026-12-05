using System;
using System.Collections.Generic;
using System.Globalization;
using Afterglow.Core;
using Afterglow.Localization;
using Afterglow.Services;
using Avalonia;
using Avalonia.Media;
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

    public WallpaperSettingsTabViewModel(
        SettingsService settingsService,
        LocalizationManager localizationManager,
        // (left out in tests that don't need it)
        DashboardViewModel? dashboard = null
    )
        : base(settingsService, localizationManager, 3)
    {
        Dashboard = dashboard;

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
        if (!isDue && !(Math.Abs(elevation - _lastElevation) >= 0.5))
        {
            NotifySkyStatusTextIfChanged();
            return;
        }

        _lastRefresh = dashboard.Instant;
        _lastElevation = elevation;

        OnPropertyChanged(nameof(SkyBrush));
        OnPropertyChanged(nameof(SkyDotBrush));
        NotifySkyStatusTextIfChanged();
        OnPropertyChanged(nameof(AccentNowBrush));
        OnPropertyChanged(nameof(AccentNowTaskbarBrush));
        OnPropertyChanged(nameof(AccentNowText));
        OnPropertyChanged(nameof(AccentSwatches));
    }

    private string? _notifiedSkyStatusText;

    private void NotifySkyStatusTextIfChanged()
    {
        var text = SkyStatusText;
        if (text == _notifiedSkyStatusText)
            return;

        _notifiedSkyStatusText = text;
        OnPropertyChanged(nameof(SkyStatusText));
    }

    private static Color ToColor(WallpaperColor color) =>
        Color.FromRgb(color.Red, color.Green, color.Blue);

    // The sky as it is now (or at the time stepped to), from the top down to the horizon
    public IBrush SkyBrush
    {
        get
        {
            var palette = DynamicWallpaper.GetPalette(Dashboard?.SunElevation ?? 30);

            var brush = new LinearGradientBrush
            {
                StartPoint = new RelativePoint(0.5, 0, RelativeUnit.Relative),
                EndPoint = new RelativePoint(0.5, 1, RelativeUnit.Relative),
            };
            brush.GradientStops.Add(new GradientStop(ToColor(palette.SkyTop), 0));
            brush.GradientStops.Add(new GradientStop(ToColor(palette.SkyMiddle), 0.5));
            brush.GradientStops.Add(new GradientStop(ToColor(palette.SkyHorizon), 0.88));
            brush.GradientStops.Add(
                new GradientStop(
                    Utils.TemperatureColors.Mix(
                        ToColor(palette.SkyHorizon),
                        ToColor(palette.Glow),
                        Math.Clamp(palette.GlowStrength, 0, 1)
                    ),
                    1
                )
            );

            return brush;
        }
    }

    public IBrush SkyDotBrush =>
        new SolidColorBrush(
            ToColor(DynamicWallpaper.GetPalette(Dashboard?.SunElevation ?? 30).Glow)
        );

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

    // (the taskbar in the preview, tinted with it a little)
    public IBrush AccentNowTaskbarBrush =>
        new SolidColorBrush(
            Utils.TemperatureColors.Mix(Color.Parse("#1A1D22"), ToColor(GetAccentAt(Now)), 0.3)
        );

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
