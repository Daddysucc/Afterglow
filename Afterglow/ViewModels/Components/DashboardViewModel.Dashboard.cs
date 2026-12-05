using System;
using System.ComponentModel;
using System.Globalization;
using System.Linq;
using Afterglow.Core;
using Afterglow.Services;
using Afterglow.Utils;
using Avalonia.Threading;
using CommunityToolkit.Mvvm.Input;
using Material.Icons;
using PowerKit;
using PowerKit.Extensions;

namespace Afterglow.ViewModels.Components;

// What the dashboard window shows besides what's shared with the tray: the 24-hour cycle chart,
// the state next to the title, the stage being adjusted, and the lights control
public partial class DashboardViewModel
{
    // ---- 24-hour cycle chart ----

    // Fractions of the day, where 0 is 00:00 and 1 is 24:00
    public double SunriseFraction => SolarTimes.Sunrise.ToTimeSpan().TotalDays;

    public double SunsetFraction => SolarTimes.Sunset.ToTimeSpan().TotalDays;

    // Whether the sun rises and sets today, or stays up (or down) all day near the poles
    public SolarDayKind SolarDayKind => SolarTimes.Kind;

    // Whether there's a sunrise to pause (or snooze grayscale) until: not on a day the sun stays
    // up or down
    public bool HasSunriseToday => SolarDayKind == SolarDayKind.Normal;

    // Null without an evening stage (night then starts at sunset), including when it's left out
    // because bedtime comes before the sunset transition has finished
    public double? BedtimeFraction =>
        EffectiveNightStartTime is { } bedtime && Schedule.IsEveningIncluded
            ? bedtime.ToTimeSpan().TotalDays
            : null;

    // The stages' color temperatures (which color the stage bar under the chart)
    public double DayStageTemperature => _settingsService.DayConfiguration.Temperature;

    public double EveningStageTemperature => _settingsService.EveningConfiguration.Temperature;

    public double NightStageTemperature => _settingsService.NightConfiguration.Temperature;

    // Where the chart is at, next to its title (also while the preview plays through the day)
    // (to the minute, so that the chart is only redrawn as often as it can change, other than
    // while the preview plays through the day)
    public double ChartProgress =>
        IsCyclePreviewEnabled ? Instant.TimeOfDay.TotalDays : DayProgress;

    // e.g. "21:00"
    public string ClockText => Instant.ToString("t", CultureInfo.CurrentCulture);

    // ---- Status line ----

    // e.g. "5011 K"
    public string CurrentTemperatureText =>
        CurrentConfiguration.Temperature.ToString("F0", CultureInfo.CurrentCulture) + " K";

    // e.g. "· 85%"
    public string CurrentBrightnessText =>
        "· " + CurrentConfiguration.Brightness.ToString("P0", CultureInfo.CurrentCulture);

    // What the location is called (e.g. "Seattle"), if it was found by name or detected
    public string? LocationName =>
        _settingsService.Location is null ? null : _settingsService.LocationName;

    // The weather now, as the chip's icon (the sun or the moon for a clear or partly cloudy sky,
    // as it's day or night), from the same weather as the chip's text; a pin while the weather
    // isn't known (e.g. while it's loading for a new location), which the chip then shows instead
    public MaterialIconKind WeatherChipIcon =>
        CurrentWeatherSource?.Invoke() is { } weather
            ? GetSkyIcon(weather.Kind, SunElevation > 0)
            : MaterialIconKind.MapMarkerOutline;

    internal static MaterialIconKind GetSkyIcon(SkyKind kind, bool isDay) =>
        (kind, isDay) switch
        {
            (SkyKind.Clear, true) => MaterialIconKind.WeatherSunny,
            (SkyKind.Clear, false) => MaterialIconKind.WeatherNight,
            (SkyKind.HighClouds or SkyKind.PartlyCloudy, true) =>
                MaterialIconKind.WeatherPartlyCloudy,
            (SkyKind.HighClouds or SkyKind.PartlyCloudy, false) =>
                MaterialIconKind.WeatherNightPartlyCloudy,
            (SkyKind.MostlyCloudy or SkyKind.Overcast, _) => MaterialIconKind.WeatherCloudy,
            (SkyKind.Fog, _) => MaterialIconKind.WeatherFog,
            (SkyKind.Haze, _) => MaterialIconKind.WeatherHazy,
            (SkyKind.Dust, _) => MaterialIconKind.WeatherDust,
            (SkyKind.LightRain, _) => MaterialIconKind.WeatherPartlyRainy,
            (SkyKind.Rain, _) => MaterialIconKind.WeatherRainy,
            (SkyKind.HeavyRain, _) => MaterialIconKind.WeatherPouring,
            (SkyKind.Snow, _) => MaterialIconKind.WeatherSnowy,
            (SkyKind.HeavySnow, _) => MaterialIconKind.WeatherSnowyHeavy,
            (SkyKind.Thunderstorm, _) => MaterialIconKind.WeatherLightningRainy,
            _ => MaterialIconKind.WeatherCloudy,
        };

    private static readonly PropertyChangedEventArgs[] WeatherPropertyArgs =
    [
        new(nameof(WeatherChipText)),
        new(nameof(WeatherChipIcon)),
        new(nameof(LocationText)),
        new(nameof(TrayWeatherText)),
        new(nameof(TrayTemperatureText)),
        new(nameof(WallpaperStatusText)),
        new(nameof(WallpaperStatusIcon)),
    ];

    /// <summary>
    /// Refreshes everything that says what the weather is, together (when the weather changes, or
    /// starts loading for a new location), so that nothing shows the old weather with the new.
    /// </summary>
    public void NotifyWeatherChanged()
    {
        foreach (var args in WeatherPropertyArgs)
            OnPropertyChanged(args);
    }

    // e.g. "42°F · Overcast · Seattle" (null while the weather isn't known)
    public string? WeatherChipText =>
        string.Join(" · ", new[] { TrayTemperatureText, TrayWeatherText }.Where(t => t is not null))
            is { Length: > 0 } weather
            ? LocationName is { } name
                ? weather + " · " + name
                : weather
            : null;

    // e.g. "−300 K · −10%", the offset set with hotkeys (clicking it resets it)
    public string OffsetChipText =>
        FormatSigned(TemperatureOffset, "F0")
        + " K · "
        + FormatSigned(BrightnessOffset * 100, "F0")
        + "%";

    private static string FormatSigned(double value, string format)
    {
        var rounded = Math.Round(value);
        var text = Math.Abs(rounded).ToString(format, CultureInfo.CurrentCulture);
        return rounded > 0 ? "+" + text
            : rounded < 0 ? "−" + text
            : text;
    }

    // ---- State next to the title ----

    // Whether the screen shows its normal colors right now (off, paused, or paused on its own)
    public bool IsShownAsPaused => !IsCyclePreviewEnabled && (!IsEnabled || IsPaused);

    // e.g. "Active", "Paused · 14 min", or "Paused (Fullscreen app)"
    public string StateText =>
        IsCyclePreviewEnabled ? LocalizationManager.ActiveStateLabel
        : !IsEnabled ? PauseBadgeText
        : IsPaused ? PausedLabel
        : LocalizationManager.ActiveStateLabel;

    // ---- Pausing from the dashboard ----

    // How the user paused Afterglow, so that the dashboard can show which chip did it (and that
    // chip resumes it when clicked again)
    public static class PauseChoice
    {
        public const string Indefinitely = "indefinitely";
        public const string FifteenMinutes = "15min";
        public const string OneHour = "1h";
        public const string ThreeHours = "3h";
        public const string UntilSunrise = "sunrise";
        public const string Other = "other";
    }

    private string? _pauseChoice;

    private static string GetPauseChoice(TimeSpan duration) =>
        duration == TimeSpan.FromMinutes(15) ? PauseChoice.FifteenMinutes
        : duration == TimeSpan.FromHours(1) ? PauseChoice.OneHour
        : duration == TimeSpan.FromHours(3) ? PauseChoice.ThreeHours
        : PauseChoice.Other;

    // The way Afterglow is paused by the user right now (null while it isn't): indefinitely,
    // unless it's set to resume by itself
    public string? CurrentPauseChoice =>
        IsEnabled ? null
        : _enableAt is null ? PauseChoice.Indefinitely
        : _pauseChoice ?? PauseChoice.Other;

    public bool IsPausedIndefinitely => CurrentPauseChoice == PauseChoice.Indefinitely;

    public bool IsPausedForFifteenMinutes => CurrentPauseChoice == PauseChoice.FifteenMinutes;

    public bool IsPausedForOneHour => CurrentPauseChoice == PauseChoice.OneHour;

    public bool IsPausedForThreeHours => CurrentPauseChoice == PauseChoice.ThreeHours;

    public bool IsPausedUntilSunrise => CurrentPauseChoice == PauseChoice.UntilSunrise;

    // Pauses Afterglow the chosen way, or resumes it if it's already paused that way
    [RelayCommand]
    private void TogglePause(string choice)
    {
        if (CurrentPauseChoice == choice)
        {
            IsEnabled = true;
            NotifyPauseChoiceChanged();
            return;
        }

        switch (choice)
        {
            case PauseChoice.Indefinitely:
                _enableAt = null;
                _pauseChoice = null;
                IsEnabled = false;
                break;
            case PauseChoice.FifteenMinutes:
                DisableTemporarily(TimeSpan.FromMinutes(15));
                break;
            case PauseChoice.OneHour:
                DisableTemporarily(TimeSpan.FromHours(1));
                break;
            case PauseChoice.ThreeHours:
                DisableTemporarily(TimeSpan.FromHours(3));
                break;
            case PauseChoice.UntilSunrise:
                DisableUntilSunrise();
                break;
        }

        NotifyPauseChoiceChanged();
    }

    private static readonly PropertyChangedEventArgs[] PauseChoicePropertyArgs =
    [
        new(nameof(CurrentPauseChoice)),
        new(nameof(IsPausedIndefinitely)),
        new(nameof(IsPausedForFifteenMinutes)),
        new(nameof(IsPausedForOneHour)),
        new(nameof(IsPausedForThreeHours)),
        new(nameof(IsPausedUntilSunrise)),
        new(nameof(StateText)),
        new(nameof(IsShownAsPaused)),
    ];

    private void NotifyPauseChoiceChanged()
    {
        foreach (var args in PauseChoicePropertyArgs)
            OnPropertyChanged(args);
    }

    // ---- Stage adjusted from the dashboard ----

    // The stage the warmth and brightness sliders adjust: the one the cycle is in (or heading
    // into), until another one is picked
    private CycleStage? _pickedStage;

    public CycleStage EditedStage =>
        _pickedStage is { } stage
        && (stage != CycleStage.Evening || _settingsService.IsEveningConfigurationEnabled)
            ? stage
            : Phase.Stage;

    public bool IsDayEdited => EditedStage == CycleStage.Day;

    public bool IsEveningEdited => EditedStage == CycleStage.Evening;

    public bool IsNightEdited => EditedStage == CycleStage.Night;

    public bool IsEveningEnabled => _settingsService.IsEveningConfigurationEnabled;

    [RelayCommand]
    private void EditStage(CycleStage stage)
    {
        _pickedStage = stage;
        _notifiedStage = EditedStage;
        NotifyEditedStageChanged();
    }

    public double EditedStageTemperature
    {
        get => _settingsService.GetStageConfiguration(EditedStage).Temperature;
        set
        {
            _settingsService.SetStageTemperature(EditedStage, value);
            QueueSave();
            OnEditedStageConfigurationChanged();
        }
    }

    public double EditedStageBrightness
    {
        get => _settingsService.GetStageConfiguration(EditedStage).Brightness;
        set
        {
            _settingsService.SetStageBrightness(EditedStage, value);
            QueueSave();
            OnEditedStageConfigurationChanged();
        }
    }

    // What the warmth slider shows (a temperature typed in beyond the slider's range, in the
    // settings, leaves it at its end)
    public double EditedStageSliderTemperature
    {
        get => SliderTemperature.ToSlider(EditedStageTemperature);
        set
        {
            if (SliderTemperature.IsChange(value, EditedStageTemperature))
                EditedStageTemperature = value;
        }
    }

    // e.g. "4500 K" and "80%"
    public string EditedStageTemperatureText =>
        EditedStageTemperature.ToString("F0", CultureInfo.CurrentCulture) + " K";

    public string EditedStageBrightnessText =>
        EditedStageBrightness.ToString("P0", CultureInfo.CurrentCulture);

    private void OnEditedStageConfigurationChanged()
    {
        NotifyEditedStageChanged();
        OnPropertyChanged(nameof(ActiveStageTemperature));
        OnPropertyChanged(nameof(TargetConfiguration));
        OnPropertyChanged(nameof(CycleCurve));
    }

    private static readonly PropertyChangedEventArgs[] EditedStagePropertyArgs =
    [
        new(nameof(EditedStage)),
        new(nameof(IsDayEdited)),
        new(nameof(IsEveningEdited)),
        new(nameof(IsNightEdited)),
        new(nameof(IsEveningEnabled)),
        new(nameof(EditedStageTemperature)),
        new(nameof(EditedStageSliderTemperature)),
        new(nameof(EditedStageBrightness)),
        new(nameof(EditedStageTemperatureText)),
        new(nameof(EditedStageBrightnessText)),
    ];

    private void NotifyEditedStageChanged()
    {
        foreach (var args in EditedStagePropertyArgs)
            OnPropertyChanged(args);
    }

    // ---- Lights ----

    // e.g. "Lights following · 9", or "Paused · 14 min" while they're paused
    public string LightsButtonText =>
        Hue.IsPausedByUser
            ? LightsBadgeText
            : string.Format(
                CultureInfo.CurrentCulture,
                LocalizationManager.DashboardLightsFollowingText,
                Hue.FollowedLightCount
            );

    // e.g. "Turn on 2", or "All on" once every light in the chosen rooms is on
    public string TurnOnLightsShortText =>
        Hue.CanTurnOnLights
            ? string.Format(
                CultureInfo.CurrentCulture,
                LocalizationManager.DashboardTurnOnLightsText,
                Hue.TurnOnLightCount
            )
            : LocalizationManager.AllLightsOnText;

    // ---- Grayscale ----

    // The dashboard's grayscale switch (turning it off while it's scheduled snoozes it, and
    // turning it on again resumes it, as the tray does)
    public bool IsGrayscaleOn
    {
        get => IsGrayscaleActive;
        set
        {
            if (value == IsGrayscaleActive)
                return;

            ToggleOrResumeGrayscale();

            // (shows what it actually is now, even if that didn't change)
            OnPropertyChanged();
        }
    }

    partial void OnIsGrayscaleActiveChanged(bool value) => OnPropertyChanged(nameof(IsGrayscaleOn));

    // ---- Dynamic wallpaper ----

    // How high the sun is at a moment of today (in degrees, negative below the horizon), as the
    // sky follows it
    public double GetSunElevationAt(DateTimeOffset instant) =>
        _settingsService
            is { IsManualSunriseSunsetEnabled: false, Location: { IsValid: true } location }
            ? DynamicWallpaper.GetSunElevation(location, instant)
            : DynamicWallpaper.GetSunElevation(
                SolarTimes,
                instant,
                _settingsService.Location?.Latitude
            );

    /// <summary>
    /// The Windows accent color the dynamic wallpaper sets at a moment of today, as it looks on the
    /// screen at that moment (tinted to its color temperature and dimmed to its brightness).
    /// </summary>
    public (byte Red, byte Green, byte Blue) GetSeenAccentAt(DateTimeOffset instant)
    {
        var solarTimes = SolarTimes;
        var stage = Cycle
            .GetPhase(
                solarTimes,
                _settingsService.ConfigurationTransitionDuration,
                _settingsService.ConfigurationTransitionOffset,
                EffectiveNightStartTime,
                instant
            )
            .Stage;

        var accent = DynamicWallpaper.GetAccentColor(
            DynamicWallpaper.GetAccentTime(stage, GetSunElevationAt(instant))
        );

        var screen = GetCycleConfiguration(solarTimes, instant);
        var (red, green, blue) = WhitePoint.GetRgb(screen.Temperature);

        static byte Scale(byte value, double factor) =>
            (byte)Math.Round(Math.Clamp(value * factor, 0, 255));

        return (
            Scale(accent.Red, red * screen.Brightness),
            Scale(accent.Green, green * screen.Brightness),
            Scale(accent.Blue, blue * screen.Brightness)
        );
    }

    // ---- Notifications ----

    private static readonly PropertyChangedEventArgs[] DashboardStatePropertyArgs =
    [
        new(nameof(IsShownAsPaused)),
        new(nameof(StateText)),
    ];

    private static readonly PropertyChangedEventArgs[] DashboardTimePropertyArgs =
    [
        new(nameof(SunriseFraction)),
        new(nameof(SunsetFraction)),
        new(nameof(SolarDayKind)),
        new(nameof(HasSunriseToday)),
        new(nameof(BedtimeFraction)),
        new(nameof(ChartProgress)),
        new(nameof(ClockText)),
        new(nameof(WeatherChipText)),
        new(nameof(WeatherChipIcon)),
        new(nameof(TrayWeatherText)),
        new(nameof(TrayTemperatureText)),
        new(nameof(StateText)),
    ];

    private static readonly PropertyChangedEventArgs[] CurrentConfigurationPropertyArgs =
    [
        new(nameof(CurrentTemperatureText)),
        new(nameof(CurrentBrightnessText)),
    ];

    // What the time-dependent values were last notified for: they only change from minute to
    // minute (or as the stage moves on), while updates come up to 20 times a second
    private long _notifiedMinute = -1;
    private CycleStage? _notifiedStage;

    private void NotifyDashboardTimeChanged()
    {
        var minute = Instant.ToUnixTimeSeconds() / 60;
        if (minute != _notifiedMinute || IsCyclePreviewEnabled)
        {
            _notifiedMinute = minute;
            foreach (var args in DashboardTimePropertyArgs)
                OnPropertyChanged(args);
        }

        // (the stage the cycle is in moves on with the time of day, unless one was picked)
        var stage = EditedStage;
        if (stage != _notifiedStage)
        {
            _notifiedStage = stage;
            NotifyEditedStageChanged();
        }
    }

    private void NotifyCurrentConfigurationChanged()
    {
        foreach (var args in CurrentConfigurationPropertyArgs)
            OnPropertyChanged(args);
    }

    private void NotifyDashboardStateChanged()
    {
        foreach (var args in DashboardStatePropertyArgs)
            OnPropertyChanged(args);
    }

    // Keeps what the dashboard shows up to date with the settings, the lights, and the state
    private IDisposable WatchDashboardSources(
        SettingsService settingsService,
        HueService hueService
    ) =>
        Disposable.Merge(
            settingsService.WatchProperties(
                [
                    o => o.DayConfiguration,
                    o => o.EveningConfiguration,
                    o => o.NightConfiguration,
                    o => o.IsEveningConfigurationEnabled,
                    o => o.NightStartTime,
                    o => o.Location,
                    o => o.LocationName,
                    o => o.IsManualSunriseSunsetEnabled,
                    o => o.ManualSunrise,
                    o => o.ManualSunset,
                    o => o.ConfigurationTransitionDuration,
                    o => o.ConfigurationTransitionOffset,
                ],
                () =>
                {
                    NotifyEditedStageChanged();
                    OnPropertyChanged(nameof(DayStageTemperature));
                    OnPropertyChanged(nameof(EveningStageTemperature));
                    OnPropertyChanged(nameof(NightStageTemperature));
                    // (sunrise, sunset and bedtime move with the location and the times, right
                    // away rather than with the next minute)
                    foreach (var args in DashboardTimePropertyArgs)
                        OnPropertyChanged(args);
                    // (after the weather service has let go of the old location's weather, as it
                    // hears of the change too)
                    Dispatcher.UIThread.Post(NotifyWeatherChanged);
                    OnPropertyChanged(nameof(CycleCurve));
                }
            ),
            hueService.WatchProperties(
                [
                    o => o.Status,
                    o => o.PausedUntil,
                    o => o.FollowedLightCount,
                    o => o.TurnOnLightCount,
                    o => o.IsAvailable,
                ],
                () =>
                {
                    OnPropertyChanged(nameof(LightsButtonText));
                    OnPropertyChanged(nameof(TurnOnLightsShortText));
                }
            ),
            this.WatchProperties(
                [
                    o => o.IsEnabled,
                    o => o.IsPaused,
                    o => o.PauseReason,
                    o => o.IsCyclePreviewEnabled,
                ],
                () =>
                {
                    NotifyDashboardStateChanged();
                    NotifyPauseChoiceChanged();
                }
            ),
            this.WatchProperties(
                [o => o.TemperatureOffset, o => o.BrightnessOffset],
                () => OnPropertyChanged(nameof(OffsetChipText))
            )
        );
}
