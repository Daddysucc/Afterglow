using System.Collections.Generic;

namespace Afterglow.Localization;

public partial class LocalizationManager
{
    private static readonly IReadOnlyDictionary<string, string> EnglishLocalization =
        new Dictionary<string, string>
        {
            // Dashboard
            [nameof(SunsetLabel)] = "Sunset",
            [nameof(SunriseLabel)] = "Sunrise",
            [nameof(BedtimeLabel)] = "Bedtime",
            [nameof(DayStateLabel)] = "Day",
            [nameof(EveningStateLabel)] = "Evening",
            [nameof(NightStateLabel)] = "Night",
            [nameof(SunriseTransitionPhaseLabel)] = "Sunrise transition",
            [nameof(SunsetTransitionPhaseLabel)] = "Sunset transition",
            [nameof(NightTransitionPhaseLabel)] = "Bedtime transition",
            // Status sentence: {0} is the temperature, {1} the brightness (in percent), {2} the target stage
            [nameof(StatusDayScheduleText)] =
                "Daytime schedule active at {0} K and {1}% brightness.",
            [nameof(StatusEveningScheduleText)] =
                "Evening schedule active at {0} K and {1}% brightness.",
            [nameof(StatusNightScheduleText)] =
                "Night schedule active at {0} K and {1}% brightness.",
            [nameof(StatusWarmingText)] = "Warming to {0} K {2}.",
            [nameof(StatusCoolingText)] = "Cooling to {0} K {2}.",
            [nameof(StatusDimmingText)] = "Dimming to {1}% {2}.",
            [nameof(StatusBrighteningText)] = "Brightening to {1}% {2}.",
            [nameof(StatusWarmingDimmingText)] = "Warming to {0} K and dimming to {1}% {2}.",
            [nameof(StatusWarmingBrighteningText)] =
                "Warming to {0} K and brightening to {1}% {2}.",
            [nameof(StatusCoolingDimmingText)] = "Cooling to {0} K and dimming to {1}% {2}.",
            [nameof(StatusCoolingBrighteningText)] =
                "Cooling to {0} K and brightening to {1}% {2}.",
            [nameof(StatusForDayText)] = "for day",
            [nameof(StatusForEveningText)] = "for evening",
            [nameof(StatusForNightText)] = "for night",
            [nameof(StatusManualOverrideText)] =
                "Manual override active at {0} K and {1}% brightness.",
            [nameof(StatusPausedRemoteStreamingText)] =
                "Paused for remote streaming with native color restored.",
            [nameof(StatusPausedFullScreenText)] =
                "Paused while a fullscreen application is active.",
            [nameof(StatusPausedScreenLockedText)] = "Paused while the screen is locked.",
            [nameof(StatusPausedManuallyText)] =
                "Paused manually with automatic schedule suspended.",
            [nameof(StatusPausedAutomaticallyText)] =
                "Paused automatically with native color restored.",
            [nameof(StatusPausedRemoteStreamingDayText)] =
                "Paused for streaming with daytime configuration restored.",
            [nameof(StatusPausedAutomaticallyDayText)] =
                "Paused automatically with daytime configuration restored.",
            [nameof(StatusGrayscaleText)] = "Grayscale active at {0} K and {1}% brightness.",
            [nameof(StatusGrayscaleNeutralText)] = "Grayscale active with neutral white point.",
            [nameof(StatusGrayscaleSnoozedText)] = "Grayscale temporarily disabled for {0}.",
            [nameof(StatusGrayscaleHeldText)] =
                "Grayscale disabled until the next schedule change.",
            [nameof(StatusPreviewText)] = "Previewing the next 24 hours…",
            [nameof(PausedRemoteStreamingLabel)] = "Paused (Remote streaming)",
            [nameof(PausedScreenLockedLabel)] = "Paused (Screen locked)",
            [nameof(PausedFullScreenLabel)] = "Paused (Fullscreen app)",
            [nameof(PausedWhitelistLabel)] = "Paused (Whitelisted app)",
            [nameof(StatusPausedGameText)] = "Paused while you play {0}.",
            [nameof(StatusPausedGameDayText)] = "Paused for {0} with daytime colors.",
            [nameof(PausedGameLabel)] = "Paused (Game)",
            [nameof(PausedCaption)] = "{0} · {1} K ({2} brightness)",
            [nameof(SolarEventPastText)] = "{0}: {1} ago",
            [nameof(SolarEventFutureText)] = "{0}: in {1}",
            [nameof(SolarEventNowText)] = "{0}: now",
            [nameof(DurationMinuteText)] = "1 minute",
            [nameof(DurationMinutesText)] = "{0} minutes",
            [nameof(DurationHourText)] = "1 hour",
            [nameof(DurationHoursText)] = "{0} hours",
            [nameof(ActivePhaseCaption)] = "Active phase: {0} · {1} K ({2} brightness)",
            [nameof(ActiveStageTemperatureTooltip)] =
                "Drag to adjust the color temperature of the current stage ({0})",
            [nameof(ManualScheduleText)] = "Manual schedule",
            [nameof(LocationNotSetText)] = "Location: not set",
            [nameof(LocationCoordinatesText)] = "Location: {0}",
            [nameof(OpenLocationSettingsTooltip)] = "Change location settings",
            [nameof(OffsetTooltipHeader)] =
                "Current temperature and brightness values are adjusted by an offset:",
            [nameof(TemperatureOffsetLabel)] = "Temperature offset:",
            [nameof(BrightnessOffsetLabel)] = "Brightness offset:",
            [nameof(ClickToResetLabel)] = "Click to reset",
            [nameof(OffsetLabel)] = "offset",
            // Main window
            [nameof(ToggleAfterglowTooltip)] = "Toggle Afterglow on/off",
            [nameof(HideToTrayTooltip)] = "Hide Afterglow to the system tray",
            [nameof(PreviewText)] = "PREVIEW",
            [nameof(StopPreviewTooltip)] = "Stop preview",
            [nameof(StartPreviewTooltip)] = "Preview 24-hour cycle",
            [nameof(OpenSettingsTooltip)] = "Open settings",
            // Settings dialog
            [nameof(ResetTooltip)] =
                "Put the settings on this tab back to their defaults (the other tabs keep theirs)",
            [nameof(ResetTabSettingsButton)] = "Reset {0} settings",
            // Settings tabs
            // Advanced settings tab
            [nameof(LanguageLabel)] = "Language",
            [nameof(LanguageTooltip)] = "Preferred user interface language",
            [nameof(WallpaperSeparateMonitorsTooltip)] =
                "Draws a separate sky on each display, each with its own horizon",
            [nameof(DynamicWallpaperStopTooltip)] =
                "Stop stepping through the day and go back to the live sky",
            [nameof(HueAllLightsFilterTooltip)] = "Show all the lights in the chosen rooms",
            [nameof(HueAttentionFilterTooltip)] = "Show only the lights that need attention",
            [nameof(ThemeLabel)] = "Theme",
            [nameof(ThemeTooltip)] =
                "Dark or light windows, the same as Windows, or light by day and dark after sunset",
            [nameof(ThemeSystemOption)] = "Same as Windows",
            [nameof(ThemeLightOption)] = "Light",
            [nameof(ThemeDarkOption)] = "Dark",
            [nameof(ThemeSunOption)] = "With the sun",
            [nameof(StartWithWindowsLabel)] = "Start with Windows",
            [nameof(StartWithWindowsTooltip)] = "Launch Afterglow at Windows startup",
            [nameof(DefaultToDayConfigLabel)] = "Use day colors while off or paused",
            [nameof(DefaultToDayConfigTooltip)] =
                "When Afterglow is off or paused, use your day temperature and brightness instead of the screen's normal colors",
            [nameof(PauseWhenFullscreenLabel)] = "Pause when fullscreen",
            [nameof(PauseWhenFullscreenTooltip)] =
                "Pause Afterglow when any fullscreen window is in the foreground",
            [nameof(GammaSmoothingLabel)] = "Fade in and out",
            [nameof(GammaSmoothingTooltip)] =
                "Fade gently when Afterglow turns on or off, so your eyes can adjust",
            [nameof(GammaPollingLabel)] = "Keep colors applied",
            [nameof(GammaPollingTooltip)] =
                "Reapply the colors regularly, in case another program or a game resets them",
            // General settings tab
            [nameof(DayTemperatureTooltip)] = "Color temperature during the day",
            [nameof(NightTemperatureTooltip)] = "Color temperature during the night",
            [nameof(DayBrightnessTooltip)] = """
                Brightness during the day

                Note that this brightness setting applies to the color gamma, not to the actual brightness of the monitor.
                If your computer is already capable of auto-adjusting screen brightness based on lighting conditions (common for laptops), then it's recommended to disable Afterglow's brightness control by keeping both brightness settings at 100%.
                """,
            [nameof(NightBrightnessTooltip)] = """
                Brightness during the night

                Note that this brightness setting applies to the color gamma, not to the actual brightness of the monitor.
                If your computer is already capable of auto-adjusting screen brightness based on lighting conditions (common for laptops), then it's recommended to disable Afterglow's brightness control by keeping both brightness settings at 100%.
                """,
            [nameof(TransitionDurationTooltip)] =
                "Duration of time it takes to switch between day-time and night-time configurations",
            [nameof(TransitionOffsetTooltip)] =
                "Offset that specifies how early or late the transition starts, relative to the sunrise and sunset",
            [nameof(EveningStageTooltip)] =
                "Use an intermediate evening configuration from sunset until the night start time, instead of switching straight to the night-time configuration at sunset",
            [nameof(EveningTemperatureTooltip)] =
                "Color temperature between the sunset and the night start time",
            [nameof(EveningBrightnessTooltip)] = """
                Brightness between the sunset and the night start time

                Note that this brightness setting applies to the color gamma, not to the actual brightness of the monitor.
                """,
            [nameof(NightStartTimeTooltip)] = """
                Time when the transition from the evening configuration to the night-time configuration begins (adjusted by the transition offset, the same way as the sunset)

                If the night starts before the sunset transition has finished, the evening stage is skipped for that day.
                """,
            // Location settings tab
            [nameof(ManualLabel)] = "Manual",
            [nameof(ManualTooltip)] = "Configure sunrise and sunset manually",
            [nameof(LocationBasedLabel)] = "Location-based",
            [nameof(LocationBasedTooltip)] =
                "Configure your location and use it to automatically calculate the sunrise and sunset times",
            [nameof(YourLocationLabel)] = "Your location:",
            [nameof(AutoDetectLocationTooltip)] =
                "Try to detect the location automatically based on your IP address",
            [nameof(LocationQueryTooltip)] = """
                Specify your location using geographic coordinates or a search query

                Examples of valid inputs:
                **41.25, -120.9762**
                **41.25°N, 120.9762°W**
                **New York, USA**
                **Germany**
                """,
            [nameof(SetLocationTooltip)] = "Set location",
            [nameof(LocationErrorText)] = "Error resolving location, try again",
            // Hot key settings tab
            [nameof(ToggleAfterglowHotkeyLabel)] = "Toggle Afterglow",
            [nameof(ToggleAfterglowHotkeyTooltip)] = "Global hotkey to toggle Afterglow on/off",
            [nameof(ToggleWindowLabel)] = "Toggle window",
            [nameof(ToggleWindowHotkeyTooltip)] =
                "Global hotkey to show/hide Afterglow's main window",
            [nameof(IncreaseTemperatureOffsetLabel)] = "Temperature offset ↑",
            [nameof(IncreaseTemperatureOffsetTooltip)] =
                "Global hotkey to increase the current temperature offset",
            [nameof(DecreaseTemperatureOffsetLabel)] = "Temperature offset ↓",
            [nameof(DecreaseTemperatureOffsetTooltip)] =
                "Global hotkey to decrease the current temperature offset",
            [nameof(IncreaseBrightnessOffsetLabel)] = "Brightness offset ↑",
            [nameof(IncreaseBrightnessOffsetTooltip)] =
                "Global hotkey to increase the current brightness offset",
            [nameof(DecreaseBrightnessOffsetLabel)] = "Brightness offset ↓",
            [nameof(DecreaseBrightnessOffsetTooltip)] =
                "Global hotkey to decrease the current brightness offset",
            [nameof(ResetOffsetLabel)] = "Reset offset",
            [nameof(ResetOffsetHotkeyTooltip)] =
                "Global hotkey to reset the current temperature and brightness offsets",
            // Application whitelist settings tab
            [nameof(AppWhitelistLabel)] = "Application whitelist",
            [nameof(RefreshAppsTooltip)] = "Refresh running applications",
            [nameof(PauseForWhitelistedTooltip)] =
                "Pause Afterglow when one of the selected applications or window titles is in the foreground",
            // Tray icon context menu
            [nameof(TraySettingsMenuItem)] = "Settings",
            [nameof(TrayDisableUntilSunriseMenuItem)] = "Sunrise",
            [nameof(TrayExitMenuItem)] = "Exit",
            [nameof(TrayTooltipDisabled)] = "Disabled",
            // Dialog messages
            [nameof(CloseButton)] = "Close",
            [nameof(UnstableBuildTitle)] = "Unstable build warning",
            [nameof(UnstableBuildMessage)] = """
                You're using a development build of {0}. These builds are not thoroughly tested and may contain bugs.

                If you want to switch to a stable release, you can download one from the releases page.
                """,
            [nameof(SeeReleasesButton)] = "See releases",
            [nameof(LimitedGammaRangeTitle)] = "Limited gamma range",
            [nameof(LimitedGammaRangeMessage)] = """
                {0} has detected that extended gamma range controls are not enabled on this system.
                This may cause some color configurations to not work correctly.

                Press FIX to unlock the gamma range. Administrator privileges may be required.
                """,
            [nameof(FixButton)] = "Fix",
            [nameof(WelcomeTitle)] = "Welcome!",
            [nameof(WelcomeMessage)] = """
                Thank you for installing {0}!
                To get the most personalized experience, please set your preferred solar configuration.

                Press OK to open settings.
                """,
            [nameof(OkButton)] = "OK",
            [nameof(AlreadyRunningTitle)] = "Already running",
            [nameof(AlreadyRunningMessage)] =
                "Another copy of {0}, or the original {1}, is already running. Close it from its icon in the system tray, then start {0} again.",
            [nameof(TemporaryLocationNote)] =
                "{0} is running from a temporary folder (such as Downloads), so it won't start with Windows from there. To keep it, use the installer, or move {1} to a permanent folder and run it from there.",
            // Settings page
            [nameof(BackTooltip)] = "Back to the dashboard (changes are saved)",
            [nameof(ProjectPageTooltip)] = "Afterglow on GitHub",
            [nameof(CycleTabName)] = "Cycle & colors",
            [nameof(ScheduleTabName)] = "Schedule & location",
            [nameof(RulesTabName)] = "Pausing",
            [nameof(ControlsTabName)] = "App & controls",
            // Cycle & colors
            [nameof(DayCardSubtitle)] = "Sunrise to sunset",
            [nameof(EveningCardSubtitle)] = "Sunset to bedtime",
            [nameof(NightCardSubtitle)] = "{0} to sunrise",
            [nameof(TemperatureLabel)] = "Temperature",
            [nameof(BrightnessLabel)] = "Brightness",
            [nameof(BedtimeNightStartLabel)] = "Bedtime (night start)",
            [nameof(TransitionsCardTitle)] = "Transitions",
            [nameof(DurationLabel)] = "Duration",
            [nameof(TransitionOffsetShortLabel)] = "Offset",
            // Schedule & location
            [nameof(LocationCardTitle)] = "Location & coordinates",
            [nameof(LocationCardSubtitle)] =
                "Used to calculate sunrise and sunset. Search for a place, enter coordinates, or detect it automatically.",
            [nameof(LocationInUseText)] = "Using {0}, {1}",
            [nameof(SolarScheduleCardTitle)] = "Solar schedule",
            [nameof(SolarScheduleCardSubtitle)] =
                "Calculate sunrise and sunset from your location, or set them manually.",
            [nameof(OffLabel)] = "Off",
            // Rules & whitelist
            [nameof(AutoPauseCardTitle)] = "Smart auto-pause",
            [nameof(AutoPauseCardSubtitle)] =
                "Temporarily restore normal colors in these situations.",
            [nameof(PauseWhenScreenLockedLabel)] = "Pause when the screen is locked",
            [nameof(PauseWhenScreenLockedTooltip)] =
                "Pause Afterglow while the workstation is locked",
            [nameof(WhitelistCardSubtitle)] =
                "Pause Afterglow while a selected program or matching window is in the foreground.",
            [nameof(UpdateAvailableButton)] = "Update available",
            [nameof(UpdateAvailableTooltip)] = "{0} {1} is available. Click to update.",
            [nameof(UpdateAvailableTitle)] = "{0} {1} is available",
            [nameof(UpdateNotificationText)] = "Click to see what's new and update.",
            [nameof(UpdateNoNotesText)] = "This version doesn't say what has changed.",
            [nameof(UpdateChangesHeading)] = "New in {0}",
            [nameof(UpdateNowButton)] = "Update",
            [nameof(LaterButton)] = "Later",
            [nameof(UpdateDownloadingText)] = "Downloading update… {0}",
            [nameof(UpdateInstallingText)] = "Installing update…",
            [nameof(UpdateFailedButton)] = "Update manually",
            [nameof(UpdateFailedTooltip)] =
                "{0} couldn't update itself. Click to open the download page instead.",
            [nameof(CheckForUpdatesLabel)] = "Check for updates",
            [nameof(CheckForUpdatesTooltip)] =
                "Look for a newer version on GitHub now and then. Nothing is downloaded by itself.",
            [nameof(CheckForUpdatesNowTooltip)] = "Check for updates now",
            [nameof(CheckNowButton)] = "Check now",
            [nameof(UpdateCheckNeverOption)] = "Never",
            [nameof(UpdateCheckDailyOption)] = "Every day",
            [nameof(UpdateCheckWeeklyOption)] = "Every week",
            [nameof(UpdateCheckEveryTwoWeeksOption)] = "Every two weeks",
            [nameof(CurrentVersionText)] = "Version {0}",
            [nameof(LastUpdateCheckText)] = "Last checked: {0}",
            [nameof(HueCardTitle)] = "Philips Hue",
            [nameof(HueCardSubtitle)] =
                "Make Hue lights follow the color cycle while this PC is on and look as warm as the screen.",
            [nameof(HueEnabledLabel)] = "Control Hue lights",
            [nameof(HueEnabledTooltip)] =
                "Lights in the chosen rooms follow the color cycle while they're on. Lights are never turned on, and go back to how they were when Afterglow stops (also when the PC shuts down or goes to sleep). A light you change yourself is left alone until it's turned off and on again.",
            [nameof(HueBridgeLabel)] = "Bridge address",
            [nameof(HueBridgeTooltip)] =
                "The IP address of your Hue bridge (shown in the Hue app, under Settings, Bridges). Leave it empty to find the bridge automatically.",
            [nameof(HueBridgePlaceholder)] = "Find automatically",
            [nameof(HueConnectButton)] = "Connect",
            [nameof(HueReconnectButton)] = "Reconnect",
            [nameof(HueDisconnectButton)] = "Disconnect",
            [nameof(HueDisconnectTooltip)] =
                "Put the lights back and forget this bridge (connecting again takes another press of its button)",
            [nameof(HueForgetBridgeButton)] = "Forget bridge",
            [nameof(HueForgetBridgeTooltip)] =
                "Disconnect, and also forget the bridge's address and the chosen rooms and lights, to start over",
            [nameof(HueCancelButton)] = "Cancel",
            [nameof(HueConnectTooltip)] =
                "Connect to the bridge: after clicking, press the button on top of the bridge within 30 seconds",
            [nameof(HueRoomsLabel)] = "Rooms",
            [nameof(HueFollowTemperatureLabel)] = "Follow temperature",
            [nameof(HueFollowTemperatureTooltip)] =
                "Lights take on the color temperature of the cycle (as far as they can, from about 2000 K to 6500 K)",
            [nameof(LightWarmthLabel)] = "Warmth",
            [nameof(LightWarmthTooltip)] =
                "How much warmer lights are set than the screen, to look as warm as it does. Lights that show colors turn amber and orange once they run out of warm whites.",
            [nameof(HueFollowBrightnessLabel)] = "Follow brightness",
            [nameof(HueFollowBrightnessTooltip)] =
                "Lights take on the brightness of the cycle (Afterglow's 100% is full brightness)",
            [nameof(HuePauseWithScreenLabel)] = "Pause with the screen",
            [nameof(HuePauseWithScreenTooltip)] =
                "Lights also go back to how they were while the screen is paused on its own (fullscreen applications, whitelisted applications, remote streaming, a locked screen)",
            [nameof(LightDimmingLabel)] = "Dimming",
            [nameof(LightDimmingTooltip)] =
                "How strongly lights dim as the screen dims. At ×2.0 they balance cozy evening dimming with full daytime brightness (a warm, dimmed screen gives off much less light than its brightness suggests); lower values keep them brighter, higher values dim them more. Full brightness of an untinted screen always stays full.",
            [nameof(DynamicWallpaperCardTitle)] = "Dynamic wallpaper",
            [nameof(DynamicWallpaperCardSubtitle)] =
                "A live spectral sky behind your desktop icons that follows the sun and weather with virtually zero load.",
            [nameof(DynamicWallpaperEnabledLabel)] = "Draw the wallpaper",
            [nameof(DynamicWallpaperEnabledTooltip)] =
                "Renders a smooth physical sky directly behind your desktop icons while leaving your own wallpaper untouched underneath, automatically following the sun, moon, and local weather with 0% GPU usage when settled.",
            [nameof(WallpaperSpanMonitorsLabel)] = "Span one sky across all monitors",
            [nameof(WallpaperSpanMonitorsTooltip)] =
                "Draws a single continuous sky across your entire multi-monitor desktop—aligned from the topmost monitor edge to the bottommost—instead of repeating a separate horizon on each display. Uses zero extra resources when turned off.",
            [nameof(LockScreenMatchedLabel)] = "Show it on the lock screen too",
            [nameof(LockScreenMatchedTooltip)] =
                "Sets the lock screen picture to the primary display's sky, weather included. It follows the sky every 10 minutes or so, and as you lock the screen. Your own lock screen picture comes back when this is turned off (Windows Spotlight or a slideshow comes back as its current picture, so turn it back on in Settings › Personalization › Lock screen).",
            [nameof(AccentColorMatchedLabel)] = "Set the accent color to match",
            [nameof(AccentColorMatchedTooltip)] =
                "Sets the Windows accent color to match the sky: cobalt blue by day, warm amber around sunrise, sunset, and evening, and deep indigo at night. It only changes while unseen or after you step away from your PC so Windows re-theming never causes hitches. Your own accent color comes back when this is turned off.",
            [nameof(SkyWeatherLocationMissingHint)] =
                "Set your location on the Schedule & Location tab to show the weather.",
            // What the dynamic wallpaper shows, on the dashboard
            [nameof(WallpaperWaitingText)] = "Waiting for the weather",
            [nameof(SkyKindClear)] = "Clear sky",
            [nameof(SkyKindHighClouds)] = "High clouds",
            [nameof(SkyKindPartlyCloudy)] = "Partly cloudy",
            [nameof(SkyKindMostlyCloudy)] = "Mostly cloudy",
            [nameof(SkyKindOvercast)] = "Overcast",
            [nameof(SkyKindFog)] = "Fog",
            [nameof(SkyKindHaze)] = "Haze",
            [nameof(SkyKindDust)] = "Dust",
            [nameof(SkyKindLightRain)] = "Light rain",
            [nameof(SkyKindRain)] = "Rain",
            [nameof(SkyKindHeavyRain)] = "Heavy rain",
            [nameof(SkyKindSnow)] = "Snow",
            [nameof(SkyKindHeavySnow)] = "Heavy snow",
            [nameof(SkyKindThunderstorm)] = "Thunderstorm",
            [nameof(DynamicWallpaperStepButton)] = "Next time of day",
            [nameof(DynamicWallpaperStepTooltip)] =
                "For trying it out: jumps ahead 90 minutes at a time, setting the screen, the lights, the wallpaper and the accent color to that time of day",
            [nameof(DynamicWallpaperStopButton)] = "Stop",
            [nameof(DynamicWallpaperPreviewingText)] = "Previewing {0}",
            [nameof(HueNotConnectedText)] =
                "Click Connect, then press the button on your Hue bridge.",
            [nameof(HueSearchingText)] = "Looking for your Hue bridge…",
            [nameof(HueNoBridgeFoundText)] =
                "No Hue bridge was found. Enter its IP address, then click Connect.",
            [nameof(HueWaitingForButtonText)] = "Press the button on top of your Hue bridge…",
            [nameof(HueButtonNotPressedText)] =
                "The bridge's button wasn't pressed in time. Click Connect to try again.",
            [nameof(HueConnectedText)] = "Connected to the Hue bridge.",
            [nameof(HueNoRoomsText)] = "Connected. Choose the rooms whose lights follow Afterglow.",
            [nameof(HuePausedText)] =
                "Connected. Lights follow Afterglow again once it's turned back on.",
            [nameof(HuePausedWithScreenText)] =
                "Connected. Lights are paused along with the screen, and follow Afterglow again once it resumes.",
            [nameof(HueFollowingText)] = "Lights following Afterglow: {0}",
            [nameof(HueFollowingUnresponsiveText)] =
                "Lights following Afterglow: {0} ({1} not responding, so tried again now and then)",
            [nameof(HueShowLightsTooltip)] =
                "Show or hide the lights in the chosen rooms, to choose which of them follow Afterglow",
            [nameof(HueUnnamedLightText)] = "Unnamed light",
            [nameof(HueLightFollowingText)] = "Following",
            [nameof(HueLightNotRespondingText)] = "Not responding, tried again now and then",
            [nameof(HueLightLeftAloneText)] =
                "Changed elsewhere, left alone until it's turned off and on",
            [nameof(HueLightOffText)] = "Off",
            [nameof(HueLightExcludedText)] = "Left out",
            [nameof(HueLightWaitingText)] = "Not following yet",
            [nameof(HueFollowAgainButton)] = "Follow again",
            [nameof(HueFollowAgainTooltip)] = "Make this light follow Afterglow again",
            [nameof(HuePausedUntilText)] =
                "Lights are paused until {0}, and back to how they were meanwhile.",
            [nameof(HuePausedUntilResumedText)] =
                "Lights are paused until they're resumed from the tray, and back to how they were meanwhile.",
            [nameof(TrayPauseLightsMenuItem)] = "Pause lights",
            [nameof(TrayResumeLightsMenuItem)] = "Resume lights",
            [nameof(TrayTurnOnLightsMenuItem)] = "Turn on lights ({0})",
            [nameof(HueLightNotAdjustableText)] = "Can't be adjusted (only turned on and off)",
            [nameof(HueLightNothingFollowedText)] =
                "Nothing to follow (it can only do what isn't followed)",
            [nameof(HueLightPausedText)] = "Paused",
            [nameof(HueFollowingNoneText)] =
                "No lights are following right now. Lights in the chosen rooms follow Afterglow once they're turned on.",
            [nameof(HueShutdownLabel)] = "When the PC shuts down or sleeps",
            [nameof(HueShutdownTooltip)] =
                "What happens to the lights following Afterglow when this PC shuts down, restarts, signs out, or goes to sleep. Lights that Afterglow turned on are turned off (unless you set a custom look), and lights you changed yourself are left alone.",
            [nameof(HueShutdownLeaveOption)] = "Leave lights as they are",
            [nameof(HueShutdownRestoreOption)] = "Put lights back as they were",
            [nameof(HueShutdownTurnOffOption)] = "Turn lights off",
            [nameof(HuePauseActionLabel)] = "When lights are paused",
            [nameof(HuePauseActionTooltip)] =
                "What the lights following Afterglow do while they're paused: from the tray or with a hotkey, while Afterglow is paused, or along with the screen. Lights turned off for a pause are turned back on afterwards.",
            [nameof(HueCustomOption)] = "Set custom",
            [nameof(HueLookTemperatureLabel)] = "Temperature",
            [nameof(HueLookTemperatureTooltip)] =
                "The color temperature of the lights themselves (lights that show colors go a little warmer than white lights can). Hold the mouse button down on the slider to see it on the lights; they go back as soon as you let go.",
            [nameof(HueLookBrightnessLabel)] = "Brightness",
            [nameof(HueLookBrightnessTooltip)] =
                "How bright the lights are. Hold the mouse button down on the slider to see it on the lights; they go back as soon as you let go.",
            [nameof(HueTurnOnAtStartLabel)] = "Turn on lights when Afterglow starts",
            [nameof(HueTurnOnAtStartTooltip)] =
                "Turns on all the lights in the chosen rooms (except those left out) when Afterglow starts, as when the PC starts or you sign in, and when the PC wakes up from sleep",
            [nameof(HueReclaimLabel)] = "When lights are changed elsewhere",
            [nameof(HueReclaimTooltip)] =
                "When a light is changed outside of Afterglow (in the Hue app, with a switch, a scene, or a voice assistant), it's left alone; this is how long, counted from when it was last changed. \"Follow again\" in the list of lights follows it again right away.",
            [nameof(HueReclaimNeverOption)] = "Leave alone until turned off and on",
            [nameof(HueLightLeftAloneUntilText)] = "Changed elsewhere, followed again at {0}",
            [nameof(SmartLightsTabName)] = "Wallpaper & lights",
            [nameof(HueReclaimAfterOption)] = "Follow again after a set time",
            [nameof(HueReclaimAfterLabel)] = "After",
            [nameof(MinutesValueText)] = "{0} min",
            [nameof(HoursValueText)] = "{0} h",
            [nameof(HoursMinutesValueText)] = "{0} h {1} min",
            [nameof(HueFollowingCardTitle)] = "Following",
            [nameof(HueFollowingCardSubtitle)] =
                "What the lights take on from the screen, and how warm and dim they get next to it.",
            [nameof(HueReclaimCardTitle)] = "Changes made elsewhere",
            [nameof(HueReclaimCardSubtitle)] =
                "Lights changed in the Hue app, with a switch, a scene, or a voice assistant are left alone for a while.",
            [nameof(HuePausingCardTitle)] = "Pausing",
            [nameof(HuePausingCardSubtitle)] = "What the lights do while they're paused.",
            [nameof(HueStartupCardTitle)] = "Starting up and shutting down",
            [nameof(HueStartupCardSubtitle)] =
                "What the lights do when Afterglow starts, and when the PC shuts down or goes to sleep.",
            [nameof(HueUnreachableText)] = "Couldn't reach the Hue bridge. Trying again shortly.",
            [nameof(HueUnauthorizedText)] =
                "The Hue bridge no longer accepts Afterglow. Click Reconnect, then press the bridge's button.",
            [nameof(HueCertificateChangedText)] =
                "Something other than your Hue bridge answered at this address. If you replaced the bridge, click Reconnect.",
            [nameof(NeverCheckedText)] = "Not checked yet",
            [nameof(UpdateCheckingText)] = "Checking for updates…",
            [nameof(UpToDateText)] = "{0} {1} is the latest version.",
            [nameof(UpdateCheckFailedText)] =
                "Couldn't check for updates. Check your internet connection and try again.",
            [nameof(UpdateCheckUnavailableText)] = "Development builds don't check for updates.",
            [nameof(WhitelistedApplicationsPauseLabel)] = "Pause for whitelisted applications",
            [nameof(WhitelistedApplicationsPauseTooltip)] =
                "Pause while the window in the foreground belongs to one of the selected applications",
            [nameof(WhitelistedWindowTitlesPauseLabel)] = "Pause for whitelisted window titles",
            [nameof(WhitelistedWindowTitlesPauseTooltip)] =
                "Pause while the title of the window in the foreground contains one of the keywords (not case-sensitive)",
            [nameof(WindowTitleKeywordPlaceholder)] = "Title keyword, e.g. Netflix",
            [nameof(AddButton)] = "ADD",
            [nameof(RemoveWindowTitleTooltip)] = "Remove keyword",
            [nameof(PerMonitorWhitelistPauseLabel)] =
                "Pause only the monitor with the matching window",
            [nameof(PerMonitorWhitelistPauseTooltip)] =
                "Keep the other monitors adjusted, and keep the matching window's monitor paused while you use another app. When off, all monitors are paused while a matching window is in the foreground.",
            [nameof(PerMonitorFullscreenPauseLabel)] = "Pause only the monitor running fullscreen",
            [nameof(PerMonitorFullscreenPauseTooltip)] =
                "When a fullscreen application is in the foreground, restore normal colors only on the display that runs it, and keep the other displays on the cycle",
            [nameof(PauseWhenGamingLabel)] = "Pause while playing games",
            [nameof(PauseWhenGamingTooltip)] =
                "Restore normal colors while a game is in the foreground, whether it runs fullscreen or in a window. Games are recognized from Game Bar and the Steam, Epic, EA, Ubisoft, GOG, Riot and Xbox libraries.",
            [nameof(PerMonitorGamePauseLabel)] = "Pause only the monitor showing the game",
            [nameof(PerMonitorGamePauseTooltip)] =
                "Keep the other monitors adjusted, and keep the game's monitor paused while you use another app. When off, all monitors are paused while a game is in the foreground.",
            [nameof(RecentGamesLabel)] = "Recent detections",
            [nameof(RecentGamesEmptyText)] =
                "No games detected yet. Games you play will show up here.",
            [nameof(NotAGameButton)] = "Not a game",
            [nameof(NotAGameTooltip)] = "Stop pausing for this app",
            [nameof(NonGamesLabel)] = "Not games",
            [nameof(RemoveNonGameTooltip)] = "Treat as a game again",
            [nameof(GameReasonKnownText)] = "Known to {0}",
            [nameof(GameReasonFolderText)] = "{0} folder",
            [nameof(GameReasonLauncherText)] = "Launched by {0}",
            [nameof(GamePathHiddenText)] = "Path hidden by the game",
            [nameof(StreamingAutoPauseLabel)] = "Pause during remote streaming (Sunshine / RDP)",
            [nameof(StreamingAutoPauseTooltip)] =
                "Restore normal colors on all displays while this computer is being streamed with Sunshine or accessed with Remote Desktop",
            [nameof(StreamingPortsLabel)] = "Streaming TCP ports",
            [nameof(StreamingPortsTooltip)] =
                "Remote Desktop is detected automatically, on any port. Sunshine and other streaming apps are detected by an active connection on one of these local TCP ports, separated by commas (e.g. 48010 for Sunshine, or 48010, 27036 to also include Steam Remote Play).",
            [nameof(DisplaysCardTitle)] = "Connected displays",
            [nameof(DisplaysCardSubtitle)] =
                "Exclude displays or fine-tune their warmth individually. Displays are recognized again when reconnected.",
            [nameof(IdentifyButton)] = "IDENTIFY",
            [nameof(IdentifyTooltip)] = "Show each display's number on its screen",
            [nameof(OffsetScalingLabel)] = "Offset scaling",
            [nameof(OffsetScalingTooltip)] =
                "How each display's temperature offset is applied as the cycle moves from day to night",
            [nameof(PerceptualOffsetScalingOption)] = "Perceptual",
            [nameof(FixedOffsetScalingOption)] = "Fixed",
            [nameof(PerceptualOffsetScalingDescription)] =
                "Temperature offsets are exact at your day temperature and scale perceptually toward evening and night, so different panel types stay visually matched.",
            [nameof(FixedOffsetScalingDescription)] =
                "Temperature offsets are applied as the same fixed number of Kelvin at all times, without day-to-night scaling.",
            [nameof(NoDisplaysText)] = "No displays detected.",
            [nameof(PrimaryBadge)] = "PRIMARY",
            [nameof(DisplayEnabledTooltip)] =
                "Apply Afterglow to this display. When excluded, the display is kept at neutral colors.",
            [nameof(MonitorTemperatureOffsetLabel)] = "Temperature offset",
            [nameof(MonitorTemperatureOffsetTooltip)] =
                "Shifts the color temperature on this display only. With perceptual scaling, this is the shift at your day temperature.",
            [nameof(MonitorBrightnessOffsetLabel)] = "Brightness offset",
            [nameof(MonitorBrightnessOffsetTooltip)] =
                "Added to the current brightness on this display only",
            [nameof(ResetOffsetsTooltip)] = "Reset offsets",
            [nameof(ReferenceDisplayNote)] =
                "Reference display · Follows main Cycle & Colors schedule",
            [nameof(EffectiveNowText)] = "Effective now: {0} K · {1}",
            [nameof(ExcludedNeutralText)] = "Excluded · Neutral 6600 K",
            [nameof(DisconnectedDisplaysLabel)] = "Saved disconnected displays ({0})",
            [nameof(ForgetButton)] = "Forget",
            [nameof(ForgetDisplayTooltip)] = "Remove the saved preferences for this display",
            // Controls & app
            [nameof(HotkeysCardTitle)] = "Global hotkeys",
            [nameof(HotkeysCardSubtitle)] =
                "Click a field and press a key combination to assign it.",
            [nameof(AppCardTitle)] = "App",
            [nameof(AdvancedCardTitle)] = "Advanced",
            [nameof(BedtimeSummaryTooltip)] =
                "Bedtime is set along with the evening colors, on the Cycle & Colors tab.",
            [nameof(StartMinimizedLabel)] = "Start minimized",
            [nameof(StartMinimizedTooltip)] =
                "Hide Afterglow to the system tray when it starts, even when launched manually",
            [nameof(ExtendedGammaRangeLabel)] = "Allow warmer and dimmer colors",
            [nameof(ExtendedGammaRangeTooltip)] =
                "Lets Windows go warmer and dimmer than its usual limit. Changing this needs administrator rights.",
            [nameof(GammaPollingIntervalLabel)] = "Reapply every",
            [nameof(GammaPollingIntervalTooltip)] = "How often the colors are reapplied",
            [nameof(SecondsValueText)] = "{0} s",
            // Tray menu
            [nameof(TrayOpenMenuItem)] = "Open Afterglow",
            [nameof(TrayPauseMenuItem)] = "Pause",
            [nameof(TrayResumeMenuItem)] = "Resume",
            [nameof(TrayPreviewMenuItem)] = "Preview 24h cycle",
            [nameof(PauseFor15MinutesChip)] = "15 min",
            [nameof(PauseFor1HourChip)] = "1 hr",
            [nameof(PauseFor3HoursChip)] = "3 hrs",
            [nameof(PausedStateLabel)] = "Paused",
            // Grayscale
            [nameof(TrayGrayscaleMenuItem)] = "Grayscale",
            [nameof(ToggleGrayscaleHotkeyLabel)] = "Toggle grayscale",
            [nameof(ToggleGrayscaleHotkeyTooltip)] = "Global hotkey to turn grayscale mode on/off",
            [nameof(ToggleLightsPauseHotkeyLabel)] = "Pause/resume Hue lights",
            [nameof(ToggleLightsPauseHotkeyTooltip)] =
                "Global hotkey to pause the Hue lights (back to how they were), or to resume them",
            [nameof(GrayscaleCardTitle)] = "Grayscale",
            [nameof(GrayscaleCardSubtitle)] =
                "Remove colors from the screen, manually or on a schedule.",
            [nameof(GrayscaleScheduleLabel)] = "Automatic grayscale",
            [nameof(GrayscaleScheduleTooltip)] =
                "When grayscale turns on by itself. It can always be toggled manually, and a manual choice lasts until the schedule next changes.",
            [nameof(GrayscaleScheduleOffOption)] = "Off",
            [nameof(GrayscaleScheduleNightOption)] = "Night only",
            [nameof(GrayscaleScheduleEveningAndNightOption)] = "Evening & night",
            [nameof(GrayscaleTemperatureShiftLabel)] = "Shift color temperature in grayscale mode",
            [nameof(GrayscaleTemperatureShiftTooltip)] =
                "Keep applying the color temperature on top of grayscale, for a warm amber monochrome look. When off, grayscale uses a neutral white point, and brightness still applies.",
            [nameof(GrayscaleScheduleOnOption)] = "On",
            [nameof(TrayResumeGrayscaleMenuItem)] = "Resume grayscale",
            [nameof(ActiveStateLabel)] = "Active",
            [nameof(DashboardLightsFollowingText)] = "Lights following · {0}",
            [nameof(DashboardTurnOnLightsText)] = "Turn on {0}",
            [nameof(AllLightsOnText)] = "All on",
            [nameof(CycleChartTitle)] = "24-hour cycle",
            [nameof(PreviewDayButton)] = "Preview 24h",
            [nameof(ResetPageButton)] = "Reset page",
            [nameof(MinimizeTooltip)] = "Minimize",
            [nameof(CloseSettingsTooltip)] = "Close settings (changes are saved)",
            [nameof(WallpaperTabName)] = "Sky wallpaper",
            [nameof(LiveLabel)] = "Live",
            [nameof(AccentNowText)] = "Now ({0}): {1}",
            [nameof(SkyWeatherHint)] =
                "Clouds, rain, snow, fog and haze follow the live weather where you are.",
            [nameof(MultipleMonitorsCardTitle)] = "Multiple monitors",
            [nameof(WallpaperSeparateLabel)] = "A sky on each monitor",
            [nameof(WallpaperSeparateHint)] = "Each display gets its own sky",
            [nameof(WallpaperSpanHint)] = "A single continuous horizon",
            [nameof(WindowsCardTitle)] = "Windows",
            [nameof(LockScreenMatchedHint)] = "Uses the primary display's sky",
            [nameof(AccentColorMatchedHint)] =
                "The taskbar, Start and window accents take the sky's color",
            [nameof(AccentThroughDayHint)] = "Through the day, as it looks on your tinted screen",
            [nameof(NightCardSubtitleWithoutEvening)] = "Sunset to sunrise",
            [nameof(StageLabel)] = "Stage",
            [nameof(GrayscaleTemperatureShiftHint)] =
                "Warm amber monochrome; off uses neutral white",
            [nameof(IdentifyLabel)] = "Identify",
            [nameof(EveningUntilLabel)] = "Sunset to",
            [nameof(EveningSkippedText)] =
                "Bedtime ({0}) is too close to sunset today: the sunset transition runs until {1}, so the cycle goes straight from day to night.",
            [nameof(GrayscaleSummaryOffText)] =
                "Only when turned on from the dashboard, tray or a hotkey",
            [nameof(GrayscaleSummaryRangeText)] = "From {0} until {1}",
            [nameof(GrayscaleSummaryAlwaysText)] = "All the time",
            [nameof(AllDaySunDoesntSetText)] = "All day today: the sun doesn't set",
            [nameof(NotTodaySunDoesntSetText)] = "Not today: the sun doesn't set",
            [nameof(AllDaySunDoesntRiseText)] = "All day today: the sun doesn't rise",
            [nameof(NotTodaySunDoesntRiseText)] = "Not today: the sun doesn't rise",
            [nameof(BedtimeEveningOffNote)] = "Evening is off, so night begins at sunset",
            [nameof(BedtimeNote)] = "Night begins · same as on Cycle & colors",
            [nameof(SetByYouNote)] = "Set by you",
            [nameof(FromYourLocationNote)] = "From your location",
            [nameof(SearchButton)] = "Search",
            [nameof(DetectButton)] = "Detect",
            [nameof(AddLabel)] = "Add",
            [nameof(RemovePortTooltip)] = "Remove this port",
            [nameof(StreamingPortPlaceholder)] = "Add a port, e.g. 27036",
            [nameof(StreamingPortInvalidText)] = "Not a port: {0} (ports go from 1 to 65535)",
            [nameof(HueLightOnOffOnlyText)] = "On/off only",
            [nameof(HueLightNotRespondingShortText)] = "Not responding",
            [nameof(HueLightChangedElsewhereText)] = "Changed elsewhere",
            [nameof(HueLightNothingToFollowText)] = "Nothing to follow",
            [nameof(HueNeedsAttentionText)] = "Needs attention",
            [nameof(HueNeedsAttentionCountText)] = "Needs attention ({0})",
            [nameof(HueAllLightsFilter)] = "All",
            [nameof(HueNoLightsNeedAttentionText)] = "Every light is following normally.",
            [nameof(HueLightsLabel)] = "Lights",
            [nameof(HueLightsHint)] = "Untick a light to leave it out.",
            [nameof(LocationInUseNamedText)] = "Using {0} ({1}, {2})",
            [nameof(FollowLocationTooltip)] =
                "Follow your location: find it from your internet connection now, at startup, and whenever the PC wakes up (for when you travel or move). Click again to stop, keeping the location found.",
        };
}
