using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Runtime.CompilerServices;
using Afterglow.Services;
using CommunityToolkit.Mvvm.ComponentModel;
using PowerKit;
using PowerKit.Extensions;

namespace Afterglow.Localization;

public partial class LocalizationManager : ObservableObject, IDisposable
{
    private readonly IDisposable _eventSubscription;

    public LocalizationManager(SettingsService settingsService)
    {
        _eventSubscription = Disposable.Merge(
            settingsService.WatchProperty(o => o.Language, v => Language = v, true),
            this.WatchProperty(
                o => o.Language,
                _ =>
                {
                    foreach (var propertyName in EnglishLocalization.Keys)
                        OnPropertyChanged(propertyName);
                }
            )
        );
    }

    [ObservableProperty]
    public partial Language Language { get; set; } = Language.System;

    // The language chosen for the interface, as an IETF tag (e.g. "fr"), or null for the system's
    // (for services that name things, e.g. places found by searching)
    public string? GetLanguageTag() =>
        Language switch
        {
            Language.English => "en",
            Language.Ukrainian => "uk",
            Language.German => "de",
            Language.French => "fr",
            Language.Spanish => "es",
            Language.ChineseSimplified => "zh-Hans",
            Language.ChineseTraditional => "zh-Hant",
            _ => null,
        };

    private string Get([CallerMemberName] string? key = null) =>
        string.IsNullOrWhiteSpace(key) ? string.Empty : Resolve(GetLocalization(Language), key);

    // Translations for the given language (or, for the system language, the one that matches the
    // current UI culture). Keys that a translation doesn't have fall back to English.
    internal static IReadOnlyDictionary<string, string> GetLocalization(Language language) =>
        language switch
        {
            Language.System =>
                CultureInfo.CurrentUICulture.ThreeLetterISOLanguageName.ToLowerInvariant() switch
                {
                    "ukr" => UkrainianLocalization,
                    "deu" => GermanLocalization,
                    "fra" => FrenchLocalization,
                    "spa" => SpanishLocalization,
                    "zho"
                        when CultureInfo
                            .CurrentUICulture.GetSelfAndParents()
                            .Any(c =>
                                string.Equals(c.Name, "zh-Hans", StringComparison.OrdinalIgnoreCase)
                            ) => ChineseSimplifiedLocalization,
                    "zho"
                        when CultureInfo
                            .CurrentUICulture.GetSelfAndParents()
                            .Any(c =>
                                string.Equals(c.Name, "zh-Hant", StringComparison.OrdinalIgnoreCase)
                            ) => ChineseTraditionalLocalization,
                    _ => EnglishLocalization,
                },
            Language.Ukrainian => UkrainianLocalization,
            Language.German => GermanLocalization,
            Language.French => FrenchLocalization,
            Language.Spanish => SpanishLocalization,
            Language.ChineseSimplified => ChineseSimplifiedLocalization,
            Language.ChineseTraditional => ChineseTraditionalLocalization,
            _ => EnglishLocalization,
        };

    internal static IReadOnlyDictionary<string, string> EnglishStrings => EnglishLocalization;

    // Falls back to English for keys that are missing (or blank) in the given translation,
    // so that a partially translated language never shows empty labels
    internal static string Resolve(IReadOnlyDictionary<string, string> localization, string key)
    {
        if (localization.TryGetValue(key, out var value) && !string.IsNullOrWhiteSpace(value))
            return value;

        if (EnglishLocalization.TryGetValue(key, out value))
            return value;

        return $"Missing localization for '{key}'";
    }

    public void Dispose() => _eventSubscription.Dispose();
}

public partial class LocalizationManager
{
    // ---- Dashboard ----

    public string SunsetLabel => Get();
    public string SunriseLabel => Get();
    public string BedtimeLabel => Get();
    public string DayStateLabel => Get();
    public string EveningStateLabel => Get();
    public string NightStateLabel => Get();
    public string SunriseTransitionPhaseLabel => Get();
    public string SunsetTransitionPhaseLabel => Get();
    public string NightTransitionPhaseLabel => Get();
    public string StatusDayScheduleText => Get();
    public string StatusEveningScheduleText => Get();
    public string StatusNightScheduleText => Get();
    public string StatusWarmingText => Get();
    public string StatusCoolingText => Get();
    public string StatusDimmingText => Get();
    public string StatusBrighteningText => Get();
    public string StatusWarmingDimmingText => Get();
    public string StatusWarmingBrighteningText => Get();
    public string StatusCoolingDimmingText => Get();
    public string StatusCoolingBrighteningText => Get();
    public string StatusForDayText => Get();
    public string StatusForEveningText => Get();
    public string StatusForNightText => Get();
    public string StatusManualOverrideText => Get();
    public string StatusPausedRemoteStreamingText => Get();
    public string StatusPausedFullScreenText => Get();
    public string StatusPausedScreenLockedText => Get();
    public string StatusPausedManuallyText => Get();
    public string StatusPausedAutomaticallyText => Get();
    public string StatusPausedRemoteStreamingDayText => Get();
    public string StatusPausedAutomaticallyDayText => Get();
    public string StatusPausedGameText => Get();
    public string StatusPausedGameDayText => Get();
    public string StatusGrayscaleText => Get();
    public string StatusGrayscaleNeutralText => Get();
    public string StatusGrayscaleSnoozedText => Get();
    public string StatusGrayscaleHeldText => Get();
    public string StatusPreviewText => Get();
    public string PausedRemoteStreamingLabel => Get();
    public string PausedScreenLockedLabel => Get();
    public string PausedFullScreenLabel => Get();
    public string PausedWhitelistLabel => Get();
    public string PausedGameLabel => Get();
    public string PausedCaption => Get();
    public string SolarEventPastText => Get();
    public string SolarEventFutureText => Get();
    public string SolarEventNowText => Get();
    public string DurationMinuteText => Get();
    public string DurationMinutesText => Get();
    public string DurationHourText => Get();
    public string DurationHoursText => Get();
    public string ActivePhaseCaption => Get();
    public string ActiveStageTemperatureTooltip => Get();
    public string ManualScheduleText => Get();
    public string LocationNotSetText => Get();
    public string LocationCoordinatesText => Get();
    public string OpenLocationSettingsTooltip => Get();
    public string OffsetTooltipHeader => Get();
    public string TemperatureOffsetLabel => Get();
    public string BrightnessOffsetLabel => Get();
    public string ClickToResetLabel => Get();
    public string OffsetLabel => Get();

    // ---- Main window ----

    public string ToggleAfterglowTooltip => Get();
    public string HideToTrayTooltip => Get();
    public string PreviewText => Get();
    public string StopPreviewTooltip => Get();
    public string StartPreviewTooltip => Get();
    public string OpenSettingsTooltip => Get();

    // ---- Settings dialog ----

    public string ResetTooltip => Get();
    public string ResetTabSettingsButton => Get();

    // ---- Settings tabs ----

    // ---- Advanced settings tab ----

    public string LanguageLabel => Get();
    public string LanguageTooltip => Get();
    public string WallpaperSeparateMonitorsTooltip => Get();
    public string DynamicWallpaperStopTooltip => Get();
    public string HueAllLightsFilterTooltip => Get();
    public string HueAttentionFilterTooltip => Get();
    public string ThemeLabel => Get();
    public string ThemeTooltip => Get();
    public string ThemeSystemOption => Get();
    public string ThemeLightOption => Get();
    public string ThemeDarkOption => Get();
    public string ThemeSunOption => Get();
    public string StartWithWindowsLabel => Get();
    public string StartWithWindowsTooltip => Get();
    public string DefaultToDayConfigLabel => Get();
    public string DefaultToDayConfigTooltip => Get();
    public string PauseWhenFullscreenLabel => Get();
    public string PauseWhenFullscreenTooltip => Get();
    public string GammaSmoothingLabel => Get();
    public string GammaSmoothingTooltip => Get();
    public string GammaPollingLabel => Get();
    public string GammaPollingTooltip => Get();

    // ---- General settings tab ----

    public string DayTemperatureTooltip => Get();
    public string NightTemperatureTooltip => Get();
    public string DayBrightnessTooltip => Get();
    public string NightBrightnessTooltip => Get();
    public string TransitionDurationTooltip => Get();
    public string TransitionOffsetTooltip => Get();
    public string EveningStageTooltip => Get();
    public string EveningTemperatureTooltip => Get();
    public string EveningBrightnessTooltip => Get();
    public string NightStartTimeTooltip => Get();

    // ---- Location settings tab ----

    public string ManualLabel => Get();
    public string ManualTooltip => Get();
    public string LocationBasedLabel => Get();
    public string LocationBasedTooltip => Get();
    public string YourLocationLabel => Get();
    public string AutoDetectLocationTooltip => Get();
    public string LocationQueryTooltip => Get();
    public string SetLocationTooltip => Get();
    public string LocationErrorText => Get();

    // ---- Hot key settings tab ----

    public string ToggleAfterglowHotkeyLabel => Get();
    public string ToggleAfterglowHotkeyTooltip => Get();
    public string ToggleWindowLabel => Get();
    public string ToggleWindowHotkeyTooltip => Get();
    public string IncreaseTemperatureOffsetLabel => Get();
    public string IncreaseTemperatureOffsetTooltip => Get();
    public string DecreaseTemperatureOffsetLabel => Get();
    public string DecreaseTemperatureOffsetTooltip => Get();
    public string IncreaseBrightnessOffsetLabel => Get();
    public string IncreaseBrightnessOffsetTooltip => Get();
    public string DecreaseBrightnessOffsetLabel => Get();
    public string DecreaseBrightnessOffsetTooltip => Get();
    public string ResetOffsetLabel => Get();
    public string ResetOffsetHotkeyTooltip => Get();

    // ---- Application whitelist settings tab ----

    public string AppWhitelistLabel => Get();
    public string RefreshAppsTooltip => Get();
    public string PauseForWhitelistedTooltip => Get();

    // ---- Tray icon context menu ----

    public string TraySettingsMenuItem => Get();
    public string TrayDisableUntilSunriseMenuItem => Get();
    public string TrayExitMenuItem => Get();

    public string TrayTooltipDisabled => Get();

    // ---- Dialog messages ----

    public string CloseButton => Get();
    public string UnstableBuildTitle => Get();
    public string UnstableBuildMessage => Get();
    public string SeeReleasesButton => Get();
    public string LimitedGammaRangeTitle => Get();
    public string LimitedGammaRangeMessage => Get();
    public string FixButton => Get();
    public string WelcomeTitle => Get();
    public string WelcomeMessage => Get();
    public string OkButton => Get();
    public string AlreadyRunningTitle => Get();
    public string AlreadyRunningMessage => Get();
    public string TemporaryLocationNote => Get();

    // ---- Settings page ----

    public string BackTooltip => Get();
    public string ProjectPageTooltip => Get();
    public string CycleTabName => Get();
    public string ScheduleTabName => Get();
    public string RulesTabName => Get();
    public string ControlsTabName => Get();

    // Cycle & colors
    public string DayCardSubtitle => Get();
    public string EveningCardSubtitle => Get();
    public string NightCardSubtitle => Get();
    public string TemperatureLabel => Get();
    public string BrightnessLabel => Get();
    public string BedtimeNightStartLabel => Get();
    public string TransitionsCardTitle => Get();
    public string DurationLabel => Get();
    public string TransitionOffsetShortLabel => Get();

    // Schedule & location
    public string LocationCardTitle => Get();
    public string LocationCardSubtitle => Get();
    public string LocationInUseText => Get();
    public string SolarScheduleCardTitle => Get();
    public string SolarScheduleCardSubtitle => Get();
    public string OffLabel => Get();

    // Rules & whitelist
    public string AutoPauseCardTitle => Get();
    public string AutoPauseCardSubtitle => Get();
    public string PauseWhenScreenLockedLabel => Get();
    public string PauseWhenScreenLockedTooltip => Get();
    public string WhitelistCardSubtitle => Get();
    public string WhitelistedApplicationsPauseLabel => Get();
    public string WhitelistedApplicationsPauseTooltip => Get();
    public string WhitelistedWindowTitlesPauseLabel => Get();
    public string WhitelistedWindowTitlesPauseTooltip => Get();
    public string WindowTitleKeywordPlaceholder => Get();
    public string AddButton => Get();
    public string RemoveWindowTitleTooltip => Get();
    public string PerMonitorWhitelistPauseLabel => Get();
    public string PerMonitorWhitelistPauseTooltip => Get();
    public string UpdateAvailableButton => Get();
    public string UpdateAvailableTooltip => Get();

    public string UpdateAvailableTitle => Get();

    public string UpdateNotificationText => Get();

    public string UpdateNoNotesText => Get();

    public string UpdateChangesHeading => Get();

    public string UpdateNowButton => Get();

    public string LaterButton => Get();
    public string UpdateDownloadingText => Get();
    public string UpdateInstallingText => Get();
    public string UpdateFailedButton => Get();
    public string UpdateFailedTooltip => Get();
    public string CheckForUpdatesLabel => Get();
    public string CheckForUpdatesTooltip => Get();
    public string CheckForUpdatesNowTooltip => Get();
    public string CheckNowButton => Get();
    public string UpdateCheckNeverOption => Get();
    public string UpdateCheckDailyOption => Get();
    public string UpdateCheckWeeklyOption => Get();
    public string UpdateCheckEveryTwoWeeksOption => Get();
    public string CurrentVersionText => Get();
    public string LastUpdateCheckText => Get();
    public string NeverCheckedText => Get();

    public string HueCardTitle => Get();
    public string HueCardSubtitle => Get();
    public string HueEnabledLabel => Get();
    public string HueEnabledTooltip => Get();
    public string HueBridgeLabel => Get();
    public string HueBridgeTooltip => Get();
    public string HueBridgePlaceholder => Get();
    public string HueConnectButton => Get();
    public string HueReconnectButton => Get();
    public string HueDisconnectButton => Get();
    public string HueDisconnectTooltip => Get();
    public string HueForgetBridgeButton => Get();
    public string HueForgetBridgeTooltip => Get();
    public string HueCancelButton => Get();
    public string HueConnectTooltip => Get();
    public string HueRoomsLabel => Get();
    public string HueFollowTemperatureLabel => Get();
    public string HueFollowTemperatureTooltip => Get();
    public string LightWarmthLabel => Get();
    public string LightWarmthTooltip => Get();
    public string HueFollowBrightnessLabel => Get();
    public string HueFollowBrightnessTooltip => Get();
    public string LightDimmingLabel => Get();
    public string LightDimmingTooltip => Get();
    public string DynamicWallpaperCardTitle => Get();
    public string DynamicWallpaperCardSubtitle => Get();
    public string DynamicWallpaperEnabledLabel => Get();
    public string DynamicWallpaperEnabledTooltip => Get();
    public string WallpaperSpanMonitorsLabel => Get();
    public string WallpaperSpanMonitorsTooltip => Get();
    public string LockScreenMatchedLabel => Get();
    public string LockScreenMatchedTooltip => Get();
    public string AccentColorMatchedLabel => Get();
    public string AccentColorMatchedTooltip => Get();
    public string SkyWeatherLocationMissingHint => Get();
    public string WallpaperWaitingText => Get();
    public string SkyKindClear => Get();
    public string SkyKindHighClouds => Get();
    public string SkyKindPartlyCloudy => Get();
    public string SkyKindMostlyCloudy => Get();
    public string SkyKindOvercast => Get();
    public string SkyKindFog => Get();
    public string SkyKindHaze => Get();
    public string SkyKindDust => Get();
    public string SkyKindLightRain => Get();
    public string SkyKindRain => Get();
    public string SkyKindHeavyRain => Get();
    public string SkyKindSnow => Get();
    public string SkyKindHeavySnow => Get();
    public string SkyKindThunderstorm => Get();

    public string GetSkyKindName(Afterglow.Core.SkyKind kind) =>
        kind switch
        {
            Afterglow.Core.SkyKind.Clear => SkyKindClear,
            Afterglow.Core.SkyKind.HighClouds => SkyKindHighClouds,
            Afterglow.Core.SkyKind.PartlyCloudy => SkyKindPartlyCloudy,
            Afterglow.Core.SkyKind.MostlyCloudy => SkyKindMostlyCloudy,
            Afterglow.Core.SkyKind.Overcast => SkyKindOvercast,
            Afterglow.Core.SkyKind.Fog => SkyKindFog,
            Afterglow.Core.SkyKind.Haze => SkyKindHaze,
            Afterglow.Core.SkyKind.Dust => SkyKindDust,
            Afterglow.Core.SkyKind.LightRain => SkyKindLightRain,
            Afterglow.Core.SkyKind.Rain => SkyKindRain,
            Afterglow.Core.SkyKind.HeavyRain => SkyKindHeavyRain,
            Afterglow.Core.SkyKind.Snow => SkyKindSnow,
            Afterglow.Core.SkyKind.HeavySnow => SkyKindHeavySnow,
            Afterglow.Core.SkyKind.Thunderstorm => SkyKindThunderstorm,
            _ => SkyKindClear,
        };

    public string DynamicWallpaperStepButton => Get();
    public string DynamicWallpaperStepTooltip => Get();
    public string DynamicWallpaperStopButton => Get();
    public string DynamicWallpaperPreviewingText => Get();
    public string HuePauseWithScreenLabel => Get();
    public string HuePauseWithScreenTooltip => Get();
    public string HueShutdownLabel => Get();
    public string HueShutdownTooltip => Get();
    public string HueShutdownLeaveOption => Get();
    public string HueShutdownRestoreOption => Get();
    public string HueShutdownTurnOffOption => Get();
    public string HuePauseActionLabel => Get();
    public string HuePauseActionTooltip => Get();
    public string HueCustomOption => Get();
    public string HueLookTemperatureLabel => Get();
    public string HueLookTemperatureTooltip => Get();
    public string HueLookBrightnessLabel => Get();
    public string HueLookBrightnessTooltip => Get();
    public string HueTurnOnAtStartLabel => Get();
    public string HueTurnOnAtStartTooltip => Get();
    public string HueNotConnectedText => Get();
    public string HueSearchingText => Get();
    public string HueNoBridgeFoundText => Get();
    public string HueWaitingForButtonText => Get();
    public string HueButtonNotPressedText => Get();
    public string HueConnectedText => Get();
    public string HueNoRoomsText => Get();
    public string HuePausedText => Get();
    public string HuePausedUntilText => Get();
    public string HuePausedUntilResumedText => Get();
    public string TrayPauseLightsMenuItem => Get();
    public string TrayResumeLightsMenuItem => Get();
    public string TrayTurnOnLightsMenuItem => Get();
    public string HuePausedWithScreenText => Get();
    public string HueFollowingText => Get();
    public string HueFollowingUnresponsiveText => Get();
    public string HueShowLightsTooltip => Get();
    public string HueUnnamedLightText => Get();
    public string HueLightFollowingText => Get();
    public string HueLightNotRespondingText => Get();
    public string HueLightLeftAloneText => Get();
    public string HueLightOffText => Get();
    public string HueLightExcludedText => Get();
    public string HueLightWaitingText => Get();
    public string HueReclaimLabel => Get();
    public string HueReclaimTooltip => Get();
    public string HueReclaimNeverOption => Get();
    public string SmartLightsTabName => Get();
    public string HueFollowingCardTitle => Get();
    public string HueFollowingCardSubtitle => Get();
    public string HueReclaimCardTitle => Get();
    public string HueReclaimCardSubtitle => Get();
    public string HuePausingCardTitle => Get();
    public string HuePausingCardSubtitle => Get();
    public string HueStartupCardTitle => Get();
    public string HueStartupCardSubtitle => Get();
    public string HueReclaimAfterOption => Get();
    public string HueReclaimAfterLabel => Get();
    public string MinutesValueText => Get();
    public string HoursValueText => Get();
    public string HoursMinutesValueText => Get();
    public string HueLightLeftAloneUntilText => Get();
    public string HueLightNotAdjustableText => Get();
    public string HueLightNothingFollowedText => Get();
    public string HueLightPausedText => Get();
    public string HueFollowingNoneText => Get();
    public string HueFollowAgainButton => Get();
    public string HueFollowAgainTooltip => Get();
    public string HueUnreachableText => Get();
    public string HueUnauthorizedText => Get();
    public string HueCertificateChangedText => Get();
    public string UpdateCheckingText => Get();
    public string UpToDateText => Get();
    public string UpdateCheckFailedText => Get();
    public string UpdateCheckUnavailableText => Get();
    public string PerMonitorFullscreenPauseLabel => Get();
    public string PerMonitorFullscreenPauseTooltip => Get();
    public string PauseWhenGamingLabel => Get();
    public string PauseWhenGamingTooltip => Get();
    public string PerMonitorGamePauseLabel => Get();
    public string PerMonitorGamePauseTooltip => Get();
    public string RecentGamesLabel => Get();
    public string RecentGamesEmptyText => Get();
    public string NotAGameButton => Get();
    public string NotAGameTooltip => Get();
    public string NonGamesLabel => Get();
    public string RemoveNonGameTooltip => Get();
    public string GameReasonKnownText => Get();
    public string GameReasonFolderText => Get();
    public string GameReasonLauncherText => Get();
    public string GamePathHiddenText => Get();
    public string StreamingAutoPauseLabel => Get();
    public string StreamingAutoPauseTooltip => Get();
    public string StreamingPortsLabel => Get();
    public string StreamingPortsTooltip => Get();
    public string DisplaysCardTitle => Get();
    public string DisplaysCardSubtitle => Get();
    public string IdentifyButton => Get();
    public string IdentifyTooltip => Get();
    public string OffsetScalingLabel => Get();
    public string OffsetScalingTooltip => Get();
    public string PerceptualOffsetScalingOption => Get();
    public string FixedOffsetScalingOption => Get();
    public string PerceptualOffsetScalingDescription => Get();
    public string FixedOffsetScalingDescription => Get();
    public string NoDisplaysText => Get();
    public string PrimaryBadge => Get();
    public string DisplayEnabledTooltip => Get();
    public string MonitorTemperatureOffsetLabel => Get();
    public string MonitorTemperatureOffsetTooltip => Get();
    public string MonitorBrightnessOffsetLabel => Get();
    public string MonitorBrightnessOffsetTooltip => Get();
    public string ResetOffsetsTooltip => Get();
    public string ReferenceDisplayNote => Get();
    public string EffectiveNowText => Get();
    public string ExcludedNeutralText => Get();
    public string DisconnectedDisplaysLabel => Get();
    public string ForgetButton => Get();
    public string ForgetDisplayTooltip => Get();

    // Controls & app
    public string HotkeysCardTitle => Get();
    public string HotkeysCardSubtitle => Get();
    public string AppCardTitle => Get();

    public string AdvancedCardTitle => Get();

    public string BedtimeSummaryTooltip => Get();

    public string StartMinimizedLabel => Get();
    public string StartMinimizedTooltip => Get();
    public string ExtendedGammaRangeLabel => Get();
    public string ExtendedGammaRangeTooltip => Get();
    public string GammaPollingIntervalLabel => Get();
    public string GammaPollingIntervalTooltip => Get();
    public string SecondsValueText => Get();

    // ---- Tray menu ----

    public string TrayOpenMenuItem => Get();
    public string TrayPauseMenuItem => Get();
    public string TrayResumeMenuItem => Get();
    public string TrayPreviewMenuItem => Get();
    public string PauseFor15MinutesChip => Get();
    public string PauseFor1HourChip => Get();
    public string PauseFor3HoursChip => Get();
    public string PausedStateLabel => Get();

    // ---- Grayscale ----

    public string TrayGrayscaleMenuItem => Get();
    public string ToggleGrayscaleHotkeyLabel => Get();
    public string ToggleGrayscaleHotkeyTooltip => Get();
    public string ToggleLightsPauseHotkeyLabel => Get();
    public string ToggleLightsPauseHotkeyTooltip => Get();
    public string GrayscaleCardTitle => Get();
    public string GrayscaleCardSubtitle => Get();
    public string GrayscaleScheduleLabel => Get();
    public string GrayscaleScheduleTooltip => Get();
    public string GrayscaleScheduleOffOption => Get();
    public string GrayscaleScheduleNightOption => Get();
    public string GrayscaleScheduleEveningAndNightOption => Get();
    public string GrayscaleTemperatureShiftLabel => Get();
    public string GrayscaleTemperatureShiftTooltip => Get();
    public string GrayscaleScheduleOnOption => Get();
    public string TrayResumeGrayscaleMenuItem => Get();
    public string ActiveStateLabel => Get();
    public string DashboardLightsFollowingText => Get();
    public string DashboardTurnOnLightsText => Get();
    public string AllLightsOnText => Get();
    public string CycleChartTitle => Get();
    public string PreviewDayButton => Get();
    public string ResetPageButton => Get();
    public string MinimizeTooltip => Get();
    public string CloseSettingsTooltip => Get();
    public string WallpaperTabName => Get();
    public string LiveLabel => Get();
    public string AccentNowText => Get();
    public string SkyWeatherHint => Get();
    public string MultipleMonitorsCardTitle => Get();
    public string WallpaperSeparateLabel => Get();
    public string WallpaperSeparateHint => Get();
    public string WallpaperSpanHint => Get();
    public string WindowsCardTitle => Get();
    public string LockScreenMatchedHint => Get();
    public string AccentColorMatchedHint => Get();
    public string AccentThroughDayHint => Get();
    public string NightCardSubtitleWithoutEvening => Get();
    public string StageLabel => Get();
    public string GrayscaleTemperatureShiftHint => Get();
    public string IdentifyLabel => Get();
    public string EveningUntilLabel => Get();
    public string EveningSkippedText => Get();
    public string GrayscaleSummaryOffText => Get();
    public string GrayscaleSummaryRangeText => Get();
    public string GrayscaleSummaryAlwaysText => Get();

    // On a day the sun doesn't set (or rise), e.g. for the day and the night stages
    public string AllDaySunDoesntSetText => Get();

    public string NotTodaySunDoesntSetText => Get();

    public string AllDaySunDoesntRiseText => Get();

    public string NotTodaySunDoesntRiseText => Get();
    public string BedtimeEveningOffNote => Get();
    public string BedtimeNote => Get();
    public string SetByYouNote => Get();
    public string FromYourLocationNote => Get();
    public string SearchButton => Get();
    public string DetectButton => Get();
    public string AddLabel => Get();
    public string RemovePortTooltip => Get();
    public string StreamingPortPlaceholder => Get();
    public string StreamingPortInvalidText => Get();
    public string HueLightOnOffOnlyText => Get();
    public string HueLightNotRespondingShortText => Get();
    public string HueLightChangedElsewhereText => Get();
    public string HueLightNothingToFollowText => Get();
    public string HueNeedsAttentionText => Get();
    public string HueNeedsAttentionCountText => Get();
    public string HueAllLightsFilter => Get();
    public string HueNoLightsNeedAttentionText => Get();
    public string HueLightsLabel => Get();
    public string HueLightsHint => Get();
    public string LocationInUseNamedText => Get();
    public string FollowLocationTooltip => Get();
}
