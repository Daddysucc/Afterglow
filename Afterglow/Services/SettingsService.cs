using System;
using System.Collections.Generic;
using System.ComponentModel;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Security;
using System.Text.Json;
using System.Text.Json.Serialization;
using System.Threading;
using Afterglow.Core;
using Afterglow.Framework;
using Afterglow.Localization;
using Afterglow.Models;
using Afterglow.PlatformInterop;
using Cogwheel;
using CommunityToolkit.Mvvm.ComponentModel;
using Microsoft.Win32;

namespace Afterglow.Services;

[ObservableObject]
public partial class SettingsService : SettingsBase, IDisposable
{
    private readonly string _filePath;

    public SettingsService()
        : this(StartOptions.Current.SettingsPath) { }

    // Allows loading settings from a specific file (e.g. in tests)
    internal SettingsService(string filePath)
        : base(filePath, SettingsSerializerContext.Default)
    {
        _filePath = filePath;
        PropertyChanged += (_, args) => TrackPropertyChanged(args.PropertyName);
    }

    private readonly RegistrySwitch<int> _extendedGammaRangeSwitch = new(
        RegistryHive.LocalMachine,
        @"Software\Microsoft\Windows NT\CurrentVersion\ICM",
        "GdiICMGammaRange",
        256
    );

    // What the startup entry runs
    internal static string AutoStartCommand { get; } =
        $"\"{Program.ExecutableFilePath}\" {StartOptions.IsInitiallyHiddenArgument}";

    private readonly RegistrySwitch<string> _autoStartSwitch = new(
        RegistryHive.CurrentUser,
        @"Software\Microsoft\Windows\CurrentVersion\Run",
        Program.Name,
        AutoStartCommand,
        // Paths aren't case-sensitive, and the installer may write the entry with a differently
        // cased path (e.g. the folder name as the user typed it)
        StringComparer.OrdinalIgnoreCase
    );

    [ObservableProperty]
    public partial bool IsFirstTimeExperienceEnabled { get; set; } = true;

    // The limited gamma range is only pointed out once: it can also be unlocked in the settings
    // later, and the installer unlocks it anyway
    [ObservableProperty]
    public partial bool IsGammaRangePromptEnabled { get; set; } = true;

    [ObservableProperty]
    [JsonIgnore] // comes from registry
    public partial bool IsExtendedGammaRangeUnlocked { get; set; }

    // General

    public double MinimumTemperature => 500;

    public double MaximumTemperature => 20_000;

    public double MinimumBrightness => 0.1;

    public double MaximumBrightness => 1;

    [ObservableProperty]
    public partial ColorConfiguration DayConfiguration { get; set; } = new(6600, 1);

    [ObservableProperty]
    public partial ColorConfiguration NightConfiguration { get; set; } = new(3900, 0.85);

    [ObservableProperty]
    public partial bool IsEveningConfigurationEnabled { get; set; } = true;

    [ObservableProperty]
    public partial ColorConfiguration EveningConfiguration { get; set; } = new(4500, 0.95);

    [ObservableProperty]
    public partial TimeOnly NightStartTime { get; set; } = new(22, 00);

    // Always kept within 0-3 hours, whether it's set from the UI or loaded from the file
    public TimeSpan ConfigurationTransitionDuration
    {
        get;
        set => SetProperty(ref field, Cycle.ClampTransitionDuration(value));
    } = TimeSpan.FromMinutes(40);

    [ObservableProperty]
    public partial double ConfigurationTransitionOffset { get; set; }

    [ObservableProperty]
    public partial TimeSpan ConfigurationSmoothingMaxDuration { get; set; } =
        TimeSpan.FromSeconds(5);

    // Location

    [ObservableProperty]
    public partial bool IsManualSunriseSunsetEnabled { get; set; } = true;

    [ObservableProperty]
    [JsonPropertyName("ManualSunriseTime")]
    public partial TimeOnly ManualSunrise { get; set; } = new(07, 20);

    [ObservableProperty]
    [JsonPropertyName("ManualSunsetTime")]
    public partial TimeOnly ManualSunset { get; set; } = new(16, 30);

    [ObservableProperty]
    public partial GeoLocation? Location { get; set; }

    // What the location is called (e.g. "Seattle"), when it was found by searching for it or
    // detecting it; null for coordinates typed in, which are shown as they are
    [ObservableProperty]
    public partial string? LocationName { get; set; }

    // Whether the location follows wherever this PC is (detected from its internet connection at
    // startup and when it wakes up), for those who travel or move
    [ObservableProperty]
    public partial bool IsLocationFollowed { get; set; }

    public const int MaximumLocationNameLength = 80;

    // Advanced

    [ObservableProperty]
    public partial Language Language { get; set; }

    // Dark or light windows, or the same as Windows' app mode
    [ObservableProperty]
    public partial AppTheme Theme { get; set; }

    [ObservableProperty]
    [JsonIgnore] // comes from registry
    public partial bool IsAutoStartEnabled { get; set; }

    // Hide to the system tray on launch, even when not started automatically with Windows
    [ObservableProperty]
    public partial bool IsStartMinimizedEnabled { get; set; }

    // Size of the settings window, as the user last left it
    public const double DefaultSettingsWindowWidth = 1000;
    public const double DefaultSettingsWindowHeight = 700;
    public const double MinimumSettingsWindowWidth = 860;
    public const double MinimumSettingsWindowHeight = 520;

    [ObservableProperty]
    public partial double SettingsWindowWidth { get; set; } = DefaultSettingsWindowWidth;

    [ObservableProperty]
    public partial double SettingsWindowHeight { get; set; } = DefaultSettingsWindowHeight;

    // Look for newer releases on GitHub now and then. Stored under the name the original
    // LightBulb used for its updates, so that turning them off there carries over.
    [ObservableProperty]
    [JsonPropertyName("IsAutoUpdateEnabled")]
    public partial bool IsUpdateCheckEnabled { get; set; } = true;

    // How often to look for newer releases, when that's turned on. Weekly by default: releases
    // don't come out more often, and a fix for a new release has time to come out before most
    // copies even see that release.
    [ObservableProperty]
    public partial UpdateCheckFrequency UpdateCheckFrequency { get; set; } =
        UpdateCheckFrequency.Weekly;

    // When the last check for updates succeeded, and the newer version it found (if any). They're
    // remembered between launches, so that checks follow the chosen frequency rather than happening
    // on every launch, and so that an update that was found is offered again after a restart.
    [ObservableProperty]
    public partial DateTimeOffset? LastUpdateCheckTime { get; set; }

    [ObservableProperty]
    public partial string? AvailableUpdateVersion { get; set; }

    // The newest version a notification was shown for (so that each one is only announced once)
    [ObservableProperty]
    public partial string? NotifiedUpdateVersion { get; set; }

    // The version whose update was put off ("Later"), which isn't brought up again by itself
    [ObservableProperty]
    public partial string? DismissedUpdateVersion { get; set; }

    // Philips Hue lights following the cycle directly (off unless turned on)
    [ObservableProperty]
    public partial bool IsHueEnabled { get; set; }

    // The bridge's IP address (or host name), and its ID (to find it again if its address changes)
    [ObservableProperty]
    public partial string? HueBridgeAddress { get; set; }

    [ObservableProperty]
    public partial string? HueBridgeId { get; set; }

    // The application key the bridge gave when its button was pressed, encrypted for this
    // Windows user (see SecretProtection)
    [ObservableProperty]
    public partial string? HueProtectedAppKey { get; set; }

    // The bridge's certificate (SHA-256), as first seen when connecting, so that nothing else can
    // pose as it later
    [ObservableProperty]
    public partial string? HueCertificateHash { get; set; }

    // Rooms (and zones) whose lights follow the cycle
    [ObservableProperty]
    public partial IReadOnlyList<string>? HueRoomIds { get; set; }

    // Lights in the chosen rooms that are left out (by their ID)
    [ObservableProperty]
    public partial IReadOnlyList<string>? HueExcludedLightIds { get; set; }

    [ObservableProperty]
    public partial bool IsHueTemperatureFollowed { get; set; } = true;

    [ObservableProperty]
    public partial bool IsHueBrightnessFollowed { get; set; }

    [ObservableProperty]
    public partial bool IsHuePausedWithScreen { get; set; }

    // Whether a light changed by something else is followed again after a while (rather than left
    // alone until it's turned off and on), and how long after it was last changed
    [ObservableProperty]
    public partial bool IsHueReclaimEnabled { get; set; } = true;

    [ObservableProperty]
    public partial TimeSpan HueReclaimDuration { get; set; } = TimeSpan.FromHours(1);

    // What happens to the lights while they're paused
    [ObservableProperty]
    public partial HuePauseAction HuePauseAction { get; set; } = HuePauseAction.Restore;

    // The look lights are set to while paused (with a custom look): the color temperature of the
    // light itself, and its brightness (0 to 1)
    [ObservableProperty]
    public partial double HuePauseTemperature { get; set; } = 2700;

    [ObservableProperty]
    public partial double HuePauseBrightness { get; set; } = 1;

    // What happens to the lights when the PC shuts down or goes to sleep
    [ObservableProperty]
    public partial HueShutdownAction HueShutdownAction { get; set; }

    // The look lights are set to when the PC shuts down or goes to sleep (with a custom look)
    [ObservableProperty]
    public partial double HueShutdownTemperature { get; set; } = 2200;

    [ObservableProperty]
    public partial double HueShutdownBrightness { get; set; } = 0.3;

    // All the lights in the chosen rooms are turned on when Afterglow starts (and when the PC
    // wakes up)
    [ObservableProperty]
    public partial bool IsHueTurnedOnAtStart { get; set; }

    // How much warmer lights are set than the screen's tint, to look about as warm as it
    [ObservableProperty]
    public partial double LightWarmth { get; set; } = HueLightController.DefaultWarmth;

    // How strongly lights dim as the screen dims
    [ObservableProperty]
    public partial double LightDimming { get; set; } = HueLightController.DefaultDimming;

    // The desktop wallpaper is drawn as a sky in the screen's color temperature and brightness,
    // through sunrise and sunset (and the user's own wallpaper comes back when it's turned off)
    [ObservableProperty]
    public partial bool IsDynamicWallpaperEnabled { get; set; }

    // Draws one continuous sky spanning the entire multi-monitor desktop bounding box instead of
    // repeating a separate sky and horizon on each display
    [ObservableProperty]
    public partial bool IsWallpaperSpanningMonitors { get; set; }

    // Along with the dynamic wallpaper, the Windows accent color is set to the light's color and
    // brightness exactly (for Windows Dynamic Lighting), rather than picked from the wallpaper
    [ObservableProperty]
    public partial bool IsAccentColorMatched { get; set; } = true;

    // Along with the dynamic wallpaper, the lock screen shows the primary display's sky (off
    // unless the user turns it on, as it replaces their own lock screen, e.g. Windows Spotlight)
    [ObservableProperty]
    public partial bool IsLockScreenMatched { get; set; }

    [ObservableProperty]
    public partial bool IsDefaultToDayConfigurationEnabled { get; set; }

    [ObservableProperty]
    public partial bool IsConfigurationSmoothingEnabled { get; set; } = true;

    [ObservableProperty]
    public partial bool IsPauseWhenFullScreenEnabled { get; set; }

    [ObservableProperty]
    public partial bool IsPauseWhenScreenLockedEnabled { get; set; }

    // When pausing for fullscreen applications, only pause the display that runs it
    [ObservableProperty]
    public partial bool IsPerMonitorFullscreenPauseEnabled { get; set; } = true;

    // Pause on all displays while the computer is being streamed (Sunshine) or accessed remotely (RDP)
    // Opt-in, so that Afterglow never pauses unexpectedly
    [ObservableProperty]
    public partial bool IsStreamingAutoPauseEnabled { get; set; }

    // Local TCP ports of streaming hosts (e.g. Sunshine's RTSP port), separated by commas.
    // Remote Desktop is detected regardless of these.
    [ObservableProperty]
    public partial string StreamingPorts { get; set; } = StreamingPortList.Default;

    // Displays

    // Stored as a list (rather than a dictionary keyed by device path) to keep the file readable
    [ObservableProperty]
    public partial IReadOnlyList<MonitorProfile>? MonitorProfiles { get; set; }

    // Whether display temperature offsets scale perceptually (in mireds) across the cycle, so that
    // dissimilar panels stay matched at night, rather than being fixed Kelvin values.
    // Offsets are stored in Kelvin either way, so switching never changes the saved values.
    [ObservableProperty]
    public partial bool IsPerceptualMonitorOffsetEnabled { get; set; } = true;

    [JsonIgnore]
    public MonitorOffsetScaling MonitorOffsetScaling =>
        IsPerceptualMonitorOffsetEnabled
            ? MonitorOffsetScaling.Perceptual
            : MonitorOffsetScaling.Fixed;

    [ObservableProperty]
    public partial bool IsGammaPollingEnabled { get; set; }

    [ObservableProperty]
    public partial TimeSpan GammaPollingInterval { get; set; } = TimeSpan.FromSeconds(1);

    // Application whitelist

    [ObservableProperty]
    public partial bool IsApplicationWhitelistEnabled { get; set; }

    [ObservableProperty]
    public partial IReadOnlyList<ExternalApplication>? WhitelistedApplications { get; set; }

    // Words that pause when they're part of the foreground window's title (ignoring case)
    [ObservableProperty]
    public partial IReadOnlyList<string>? WhitelistedWindowTitles { get; set; }

    // Each kind of whitelist match can be turned off on its own, without losing its list
    [ObservableProperty]
    public partial bool IsWhitelistedApplicationPauseEnabled { get; set; } = true;

    [ObservableProperty]
    public partial bool IsWhitelistedWindowTitlePauseEnabled { get; set; } = true;

    // Only pause the displays that show whitelisted windows, rather than all of them
    [ObservableProperty]
    public partial bool IsPerMonitorWhitelistPauseEnabled { get; set; } = true;

    // Games

    // Pause while a game is played, telling games by what Windows and the game stores know
    // about them (rather than by being fullscreen, as many are played in a window)
    [ObservableProperty]
    public partial bool IsPauseWhenGamingEnabled { get; set; }

    // Only pause the displays that show games, rather than all of them
    [ObservableProperty]
    public partial bool IsPerMonitorGamePauseEnabled { get; set; } = true;

    // What the user said isn't a game: executables' full paths, or file names for games that
    // hide their path
    [ObservableProperty]
    public partial IReadOnlyList<string>? NonGameApplications { get; set; }

    // HotKeys

    [ObservableProperty]
    public partial HotKey ToggleHotKey { get; set; }

    [ObservableProperty]
    [JsonPropertyName("FocusWindowHotKey")]
    public partial HotKey ToggleWindowHotKey { get; set; }

    [ObservableProperty]
    public partial HotKey IncreaseTemperatureOffsetHotKey { get; set; }

    [ObservableProperty]
    public partial HotKey DecreaseTemperatureOffsetHotKey { get; set; }

    [ObservableProperty]
    public partial HotKey IncreaseBrightnessOffsetHotKey { get; set; }

    [ObservableProperty]
    public partial HotKey DecreaseBrightnessOffsetHotKey { get; set; }

    [ObservableProperty]
    public partial HotKey ResetConfigurationOffsetHotKey { get; set; }

    [ObservableProperty]
    public partial HotKey ToggleGrayscaleHotKey { get; set; }

    [ObservableProperty]
    public partial HotKey ToggleLightsPauseHotKey { get; set; }

    // Grayscale

    [ObservableProperty]
    public partial GrayscaleSchedule GrayscaleSchedule { get; set; } = GrayscaleSchedule.Off;

    // When disabled, grayscale uses a neutral white point instead of the color temperature
    [ObservableProperty]
    public partial bool IsGrayscaleTemperatureShiftEnabled { get; set; } = true;

    // Grayscale state chosen manually, which applies until the schedule next changes it
    // (null when grayscale simply follows the schedule)
    [ObservableProperty]
    public partial bool? GrayscaleOverride { get; set; }

    // When the manual grayscale state was chosen, so that a schedule change that happened while
    // the app wasn't running (or the computer was asleep) still ends it
    [ObservableProperty]
    public partial DateTimeOffset? GrayscaleOverrideSetAt { get; set; }

    /// <summary>
    /// Settings with nothing but their defaults (e.g. to reset only some of them from).
    /// </summary>
    public SettingsService CreateDefaults() => new(_filePath);

    public override void Reset()
    {
        var isGammaRangePromptEnabled = IsGammaRangePromptEnabled;

        // The connection to the Hue bridge is kept, as making it again takes more than a click
        // (pressing the button on the bridge). What it's used for is reset like everything else
        // (Hue control is turned off).
        var hueBridgeAddress = HueBridgeAddress;
        var hueBridgeId = HueBridgeId;
        var hueProtectedAppKey = HueProtectedAppKey;
        var hueCertificateHash = HueCertificateHash;

        base.Reset();

        // Don't reset the first-time experience, or bring back prompts that were already shown
        IsFirstTimeExperienceEnabled = false;
        IsGammaRangePromptEnabled = isGammaRangePromptEnabled;

        HueBridgeAddress = hueBridgeAddress;
        HueBridgeId = hueBridgeId;
        HueProtectedAppKey = hueProtectedAppKey;
        HueCertificateHash = hueCertificateHash;

        // Trigger UI updates
        OnPropertyChanged(string.Empty);
    }

    public override void Save()
    {
        CancelPendingAutoSave();

        // Disallow auto-start in debug mode to make things simpler
#if DEBUG
        Interlocked.Increment(ref _dirtyTrackingSuppressionDepth);
        try
        {
            IsAutoStartEnabled = false;
        }
        finally
        {
            Interlocked.Decrement(ref _dirtyTrackingSuppressionDepth);
        }
#endif

        TrySaveToFile();
        _hasUnsavedExtendedGammaChange = false;
        _hasUnsavedAutoStartChange = false;

        // Update values in the registry. Each one separately, so that failing to update one (e.g.
        // when privilege elevation for the gamma range is declined) doesn't skip the other.
        // Failures can happen if the user doesn't have the necessary permissions to update the
        // corresponding registry keys, and privilege elevation has failed or isn't possible.
        // Saving happens at any time (including during shutdown), so it must never throw.
        // https://github.com/Tyrrrz/LightBulb/issues/335
        if (
            !TryUpdateRegistry(() => _extendedGammaRangeSwitch.IsSet = IsExtendedGammaRangeUnlocked)
        )
        {
            Interlocked.Increment(ref _dirtyTrackingSuppressionDepth);
            try
            {
                IsExtendedGammaRangeUnlocked = _extendedGammaRangeSwitch.IsSet;
            }
            finally
            {
                Interlocked.Decrement(ref _dirtyTrackingSuppressionDepth);
            }
        }

        if (!TryUpdateRegistry(() => _autoStartSwitch.IsSet = IsAutoStartEnabled))
        {
            Interlocked.Increment(ref _dirtyTrackingSuppressionDepth);
            try
            {
                IsAutoStartEnabled = _autoStartSwitch.IsSet;
            }
            finally
            {
                Interlocked.Decrement(ref _dirtyTrackingSuppressionDepth);
            }
        }

        // Trigger UI updates
        OnPropertyChanged(string.Empty);
    }

    private static bool TryUpdateRegistry(Action update)
    {
        try
        {
            update();
            return true;
        }
        catch (Exception ex)
        {
            Debug.WriteLine($"Failed to update registry: {ex}");
            return false;
        }
    }

    // Errors that mean the file can't be accessed right now, as opposed to it having invalid contents
    private static bool IsFileAccessError(Exception ex) =>
        ex
            is UnauthorizedAccessException
                or SecurityException
                or (IOException and not (FileNotFoundException or DirectoryNotFoundException));

    // Set when the settings file exists but couldn't be read, so that it doesn't get overwritten
    private bool _isFileUnreadable;
    private readonly Lock _fileSaveLock = new();
    private readonly Lock _autoSaveLock = new();
    private System.Threading.Timer? _autoSaveTimer;
    private bool _isAutoSaveEnabled;
    private bool _syncAutoStartOnAutoSave;
    private bool _isDisposed;
    private int _dirtyTrackingSuppressionDepth;
    private long _fileChangeVersion;
    private long _lastSavedFileVersion;
    private volatile bool _hasUnsavedAutoStartChange;
    private volatile bool _hasUnsavedExtendedGammaChange;
    private string? _lastChangedPropertyName;
    private DateTimeOffset _lastChangedAt;

    internal TimeSpan AutoSaveDelay { get; set; } = TimeSpan.FromMilliseconds(400);

    internal bool HasUnsavedFileChanges =>
        Volatile.Read(ref _fileChangeVersion) != Volatile.Read(ref _lastSavedFileVersion);

    internal static int FileAccessAttempts => 5;

    internal static TimeSpan FileAccessRetryDelay { get; } = TimeSpan.FromMilliseconds(100);

    private void TrackPropertyChanged(string? propertyName)
    {
        if (
            Volatile.Read(ref _dirtyTrackingSuppressionDepth) > 0
            || string.IsNullOrEmpty(propertyName)
            || string.Equals(propertyName, nameof(MonitorOffsetScaling), StringComparison.Ordinal)
        )
        {
            return;
        }

        if (string.Equals(propertyName, nameof(IsAutoStartEnabled), StringComparison.Ordinal))
        {
            _hasUnsavedAutoStartChange = true;
            ScheduleAutoSave();
            return;
        }

        if (
            string.Equals(
                propertyName,
                nameof(IsExtendedGammaRangeUnlocked),
                StringComparison.Ordinal
            )
        )
        {
            // Requires UAC elevation, so only flush explicitly (e.g. Back or window hide)
            _hasUnsavedExtendedGammaChange = true;
            return;
        }

        Interlocked.Increment(ref _fileChangeVersion);
        _lastChangedPropertyName = propertyName;
        _lastChangedAt = DateTimeOffset.UtcNow;
        ScheduleAutoSave();
    }

    internal void EnableAutoSave(bool syncUserRegistry = false)
    {
        using (_autoSaveLock.EnterScope())
        {
            if (_isDisposed)
                return;

            _isAutoSaveEnabled = true;
            _syncAutoStartOnAutoSave = syncUserRegistry;
        }
    }

    private void ScheduleAutoSave()
    {
        using (_autoSaveLock.EnterScope())
        {
            if (!_isAutoSaveEnabled || _isDisposed)
                return;

            var delay = AutoSaveDelay < TimeSpan.Zero ? TimeSpan.Zero : AutoSaveDelay;
            if (_autoSaveTimer is null)
                _autoSaveTimer = new System.Threading.Timer(
                    OnAutoSaveTimerFired,
                    null,
                    delay,
                    Timeout.InfiniteTimeSpan
                );
            else
                _autoSaveTimer.Change(delay, Timeout.InfiniteTimeSpan);
        }
    }

    private void CancelPendingAutoSave()
    {
        using (_autoSaveLock.EnterScope())
            _autoSaveTimer?.Change(Timeout.InfiniteTimeSpan, Timeout.InfiniteTimeSpan);
    }

    private void OnAutoSaveTimerFired(object? state)
    {
        try
        {
            FlushPendingSaves(
                includeUserRegistry: _syncAutoStartOnAutoSave,
                includeElevatedRegistry: false,
                resyncOnRegistryFailure: false
            );
        }
        catch (Exception ex)
        {
            Debug.WriteLine($"Auto-save failed: {ex}");
        }
    }

    internal void FlushPendingSaves(
        bool includeUserRegistry = true,
        bool includeElevatedRegistry = false,
        bool resyncOnRegistryFailure = true
    )
    {
        CancelPendingAutoSave();

        for (var attempt = 0; attempt < 2 && HasUnsavedFileChanges; attempt++)
        {
            if (!TrySaveToFile())
                break;
        }

        if (includeUserRegistry && _hasUnsavedAutoStartChange)
        {
            _hasUnsavedAutoStartChange = false;
#if !DEBUG
            if (!TryUpdateRegistry(() => _autoStartSwitch.IsSet = IsAutoStartEnabled))
            {
                if (resyncOnRegistryFailure)
                {
                    Interlocked.Increment(ref _dirtyTrackingSuppressionDepth);
                    try
                    {
                        IsAutoStartEnabled = _autoStartSwitch.IsSet;
                    }
                    finally
                    {
                        Interlocked.Decrement(ref _dirtyTrackingSuppressionDepth);
                    }
                }
            }
#endif
        }

        if (includeElevatedRegistry && _hasUnsavedExtendedGammaChange)
        {
            _hasUnsavedExtendedGammaChange = false;
            if (
                !TryUpdateRegistry(() =>
                    _extendedGammaRangeSwitch.IsSet = IsExtendedGammaRangeUnlocked
                )
            )
            {
                if (resyncOnRegistryFailure)
                {
                    Interlocked.Increment(ref _dirtyTrackingSuppressionDepth);
                    try
                    {
                        IsExtendedGammaRangeUnlocked = _extendedGammaRangeSwitch.IsSet;
                    }
                    finally
                    {
                        Interlocked.Decrement(ref _dirtyTrackingSuppressionDepth);
                    }
                }
            }
        }
    }

    private SettingsService CreateDetachedCopy()
    {
        var copy = new SettingsService(_filePath);
        foreach (var property in SettingsSerializerContext.Default.SettingsService.Properties)
        {
            if (property is { Get: { } get, Set: { } set })
                set(copy, get(this));
        }

        copy._isFileUnreadable = _isFileUnreadable;
        copy._lastChangedPropertyName = _lastChangedPropertyName;
        copy._lastChangedAt = _lastChangedAt;
        return copy;
    }

    internal void FlushPendingToFileOnCrash(Exception? crashException)
    {
        CancelPendingAutoSave();

        using var safeCopy = CreateDetachedCopy();

        var reverted = safeCopy.TryRevertViolatingSettings(crashException);
        var sanitized = safeCopy.SanitizeValues();

        if (HasUnsavedFileChanges || reverted || sanitized)
        {
            using (_fileSaveLock.EnterScope())
            {
                if (safeCopy.TrySaveToFile())
                {
                    Interlocked.Exchange(
                        ref _lastSavedFileVersion,
                        Volatile.Read(ref _fileChangeVersion)
                    );
                }
            }
        }
    }

    private bool TryRevertViolatingSettings(Exception? crashException)
    {
        if (crashException is null)
            return false;

        var trace = crashException.ToString();
        var wasRecent =
            _lastChangedAt != default
            && DateTimeOffset.UtcNow - _lastChangedAt <= TimeSpan.FromSeconds(30);

        if (
            trace.Contains("WallpaperService", StringComparison.Ordinal)
            || trace.Contains("D3D11SkyRenderer", StringComparison.Ordinal)
            || trace.Contains("DesktopWallpaperHost", StringComparison.Ordinal)
            || trace.Contains("SkyGradient", StringComparison.Ordinal)
            || trace.Contains("DynamicWallpaper", StringComparison.Ordinal)
            || trace.Contains("LockScreenImage", StringComparison.Ordinal)
            || trace.Contains("AccentColor", StringComparison.Ordinal)
        )
        {
            if (
                IsWallpaperSpanningMonitors
                && wasRecent
                && string.Equals(
                    _lastChangedPropertyName,
                    nameof(IsWallpaperSpanningMonitors),
                    StringComparison.Ordinal
                )
            )
            {
                IsWallpaperSpanningMonitors = false;
                return true;
            }

            if (
                IsLockScreenMatched
                && trace.Contains("LockScreen", StringComparison.OrdinalIgnoreCase)
            )
            {
                IsLockScreenMatched = false;
                return true;
            }

            if (
                IsAccentColorMatched
                && trace.Contains("AccentColor", StringComparison.OrdinalIgnoreCase)
            )
            {
                IsAccentColorMatched = false;
                return true;
            }

            if (IsDynamicWallpaperEnabled)
            {
                IsDynamicWallpaperEnabled = false;
                return true;
            }
        }

        if (
            trace.Contains("HueService", StringComparison.Ordinal)
            || trace.Contains("HueLightController", StringComparison.Ordinal)
            || trace.Contains("HueBridge", StringComparison.Ordinal)
        )
        {
            if (IsHueEnabled)
            {
                IsHueEnabled = false;
                return true;
            }
        }

        if (
            trace.Contains("GrayscaleService", StringComparison.Ordinal)
            || trace.Contains("FullscreenColorEffect", StringComparison.Ordinal)
        )
        {
            if (GrayscaleSchedule != GrayscaleSchedule.Off || GrayscaleOverride == true)
            {
                GrayscaleSchedule = GrayscaleSchedule.Off;
                GrayscaleOverride = null;
                return true;
            }
        }

        return false;
    }

    public void Dispose()
    {
        using (_autoSaveLock.EnterScope())
        {
            _isDisposed = true;
            _isAutoSaveEnabled = false;
            _autoSaveTimer?.Dispose();
            _autoSaveTimer = null;
        }
    }

    private MemoryStream SerializeToBuffer()
    {
        var buffer = new MemoryStream();
        try
        {
            using (
                var writer = new Utf8JsonWriter(buffer, new JsonWriterOptions { Indented = true })
            )
            {
                JsonSerializer.Serialize(
                    writer,
                    this,
                    SettingsSerializerContext.Default.SettingsService
                );
            }

            return buffer;
        }
        catch (ArgumentException)
        {
            buffer.Dispose();

            using var safeCopy = CreateDetachedCopy();
            safeCopy.SanitizeValues();

            var retryBuffer = new MemoryStream();
            using (
                var writer = new Utf8JsonWriter(
                    retryBuffer,
                    new JsonWriterOptions { Indented = true }
                )
            )
            {
                JsonSerializer.Serialize(
                    writer,
                    safeCopy,
                    SettingsSerializerContext.Default.SettingsService
                );
            }

            return retryBuffer;
        }
    }

    private static void MoveTempFileWithRetries(string sourcePath, string destinationPath)
    {
        for (var attempt = 1; ; attempt++)
        {
            try
            {
                File.Move(sourcePath, destinationPath, overwrite: true);
                return;
            }
            catch (IOException ex) when (attempt < FileAccessAttempts)
            {
                Debug.WriteLine($"Settings file is not writable (attempt {attempt}): {ex}");
                Thread.Sleep(FileAccessRetryDelay);
            }
        }
    }

    // Atomically writes the settings file only, without touching the registry. Returns false if it
    // couldn't be written (e.g. it's read-only or locked), which must not crash the app, as saving
    // happens from the dashboard and the settings page at any time.
    internal bool TrySaveToFile()
    {
        using (_fileSaveLock.EnterScope())
        {
            if (_isFileUnreadable)
            {
                Debug.WriteLine(
                    "Not saving settings, because the existing file could not be read."
                );
                return false;
            }

            var saveVersion = Volatile.Read(ref _fileChangeVersion);
            var tempPath = $"{_filePath}.{Environment.ProcessId}.{Guid.NewGuid():N}.tmp";

            try
            {
                if (Path.GetDirectoryName(_filePath) is { Length: > 0 } directoryPath)
                    Directory.CreateDirectory(directoryPath);

                using (var buffer = SerializeToBuffer())
                using (
                    var stream = new FileStream(
                        tempPath,
                        FileMode.CreateNew,
                        FileAccess.Write,
                        FileShare.None
                    )
                )
                {
                    buffer.WriteTo(stream);
                    stream.Flush(flushToDisk: true);
                }

                MoveTempFileWithRetries(tempPath, _filePath);
                Interlocked.Exchange(ref _lastSavedFileVersion, saveVersion);
                return true;
            }
            // Any file system error, including a missing or invalid directory
            catch (Exception ex)
                when (ex is IOException or UnauthorizedAccessException or SecurityException)
            {
                Debug.WriteLine($"Failed to save settings: {ex}");
                return false;
            }
            finally
            {
                if (File.Exists(tempPath))
                {
                    try
                    {
                        File.Delete(tempPath);
                    }
                    catch
                    {
                        // Ignore temp cleanup failure
                    }
                }
            }
        }
    }

    // The file may be briefly locked by another process (e.g. a cloud sync client or an antivirus
    // scan right after signing in), so reading is retried a few times before giving up
    private bool LoadFileWithRetries()
    {
        for (var attempt = 1; ; attempt++)
        {
            try
            {
                return base.Load();
            }
            catch (Exception ex) when (IsFileAccessError(ex) && attempt < FileAccessAttempts)
            {
                Debug.WriteLine($"Settings file is not accessible (attempt {attempt}): {ex}");
                Thread.Sleep(FileAccessRetryDelay);
            }
        }
    }

    public override bool Load()
    {
        bool wasLoaded;
        _isFileUnreadable = false;

        Interlocked.Increment(ref _dirtyTrackingSuppressionDepth);
        try
        {
            try
            {
                wasLoaded = LoadFileWithRetries();
            }
            catch (Exception ex) when (IsFileAccessError(ex))
            {
                // The file exists but can't be read. It's not corrupt, so it's neither backed up
                // nor replaced: run with defaults for now, and leave the file alone for the next
                // launch.
                Debug.WriteLine($"Failed to read settings, using defaults for this session: {ex}");

                Reset();
                _isFileUnreadable = true;

                wasLoaded = false;
            }
            catch (Exception ex)
            {
                // The file is corrupted (e.g. malformed JSON or invalid values). Rather than
                // crashing on startup, keep a copy of it for reference, and start over with clean
                // defaults for everything that can't be read, keeping everything that still can.
                Debug.WriteLine($"Failed to load settings, recovering what can be read: {ex}");

                BackUpCorruptFile();
                Reset();

                wasLoaded = TryRecoverReadableSettings();
            }

            // Settings files may come from older versions, may have been edited by hand, or may
            // contain values that newer versions no longer accept, so bring everything within valid
            // ranges
            SanitizeValues();

            // Get values from the registry
            IsExtendedGammaRangeUnlocked = _extendedGammaRangeSwitch.IsSet;
            IsAutoStartEnabled = _autoStartSwitch.IsSet;

            _hasUnsavedAutoStartChange = false;
            _hasUnsavedExtendedGammaChange = false;
            _lastChangedPropertyName = null;
            _lastChangedAt = default;
            Interlocked.Exchange(ref _lastSavedFileVersion, Volatile.Read(ref _fileChangeVersion));
        }
        finally
        {
            Interlocked.Decrement(ref _dirtyTrackingSuppressionDepth);
        }

        // Trigger UI updates
        OnPropertyChanged(string.Empty);

        return wasLoaded;
    }

    public ColorConfiguration GetStageConfiguration(CycleStage stage) =>
        stage switch
        {
            CycleStage.Day => DayConfiguration,
            CycleStage.Evening => EveningConfiguration,
            _ => NightConfiguration,
        };

    // Each stage keeps exactly what it's set to: evening and night can be cooler or brighter than
    // the day (e.g. for working night shifts, or staying up), as transitions go either way
    private void SetStageValues(
        CycleStage stage,
        double value,
        Func<ColorConfiguration, double> getValue,
        Func<ColorConfiguration, double, ColorConfiguration> withValue
    )
    {
        switch (stage)
        {
            case CycleStage.Day:
                if (getValue(DayConfiguration) != value)
                    DayConfiguration = withValue(DayConfiguration, value);
                break;
            case CycleStage.Evening:
                if (getValue(EveningConfiguration) != value)
                    EveningConfiguration = withValue(EveningConfiguration, value);
                break;
            default:
                if (getValue(NightConfiguration) != value)
                    NightConfiguration = withValue(NightConfiguration, value);
                break;
        }
    }

    // (in whole kelvin: a slider can land anywhere in between, which nobody needs, and a typed
    // value with decimals would show them everywhere it's shown)
    public void SetStageTemperature(CycleStage stage, double temperature) =>
        SetStageValues(
            stage,
            Math.Round(Math.Clamp(temperature, MinimumTemperature, MaximumTemperature)),
            c => c.Temperature,
            (c, v) => c with { Temperature = v }
        );

    // (in whole percent, for the same reason, as brightness is shown and typed as a percentage)
    public void SetStageBrightness(CycleStage stage, double brightness) =>
        SetStageValues(
            stage,
            Math.Round(Math.Clamp(brightness, MinimumBrightness, MaximumBrightness), 2),
            c => c.Brightness,
            (c, v) => c with { Brightness = v }
        );

    // Called for every display on every update tick, so it avoids allocations
    public MonitorProfile? TryGetMonitorProfile(string devicePath)
    {
        if (MonitorProfiles is not { } profiles)
            return null;

        foreach (var profile in profiles)
        {
            if (string.Equals(profile.DevicePath, devicePath, StringComparison.OrdinalIgnoreCase))
                return profile;
        }

        return null;
    }

    /// <summary>
    /// Re-attaches saved profiles to connected displays whose device paths have changed since
    /// (e.g. after a graphics driver update), so that their preferences aren't lost.
    /// </summary>
    /// <returns>Whether any profile was updated.</returns>
    public bool ReconcileMonitorProfiles(IReadOnlyList<string> connectedDevicePaths)
    {
        if (MonitorProfiles is not { Count: > 0 } profiles)
            return false;

        var rekeyed = MonitorProfileMatcher.TryRekey(connectedDevicePaths, profiles);
        if (rekeyed is null)
            return false;

        MonitorProfiles = rekeyed;
        return true;
    }

    // Creates the profile if the display doesn't have one yet
    public void UpdateMonitorProfile(
        string devicePath,
        string name,
        Func<MonitorProfile, MonitorProfile> update
    )
    {
        var existing =
            TryGetMonitorProfile(devicePath)
            ?? new MonitorProfile { DevicePath = devicePath, LastKnownName = name };

        var updated = update(existing) with { LastKnownName = name };
        if (updated == existing)
            return;

        MonitorProfiles =
        [
            .. (MonitorProfiles ?? []).Where(p =>
                !string.Equals(p.DevicePath, devicePath, StringComparison.OrdinalIgnoreCase)
            ),
            updated,
        ];
    }

    public void ForgetMonitorProfile(string devicePath) =>
        MonitorProfiles = [
            .. (MonitorProfiles ?? []).Where(p =>
                !string.Equals(p.DevicePath, devicePath, StringComparison.OrdinalIgnoreCase)
            ),
        ];

    internal bool SanitizeValues()
    {
        static TimeSpan ClampTime(TimeSpan value, TimeSpan min, TimeSpan max) =>
            value < min ? min
            : value > max ? max
            : value;

        static double SanitizeDouble(double value, double fallback, double min, double max) =>
            double.IsFinite(value) ? Math.Clamp(value, min, max) : Math.Clamp(fallback, min, max);

        ColorConfiguration SanitizeColor(
            ColorConfiguration value,
            double fallbackTemperature,
            double fallbackBrightness
        )
        {
            var temperature = double.IsFinite(value.Temperature)
                ? value.Temperature
                : fallbackTemperature;
            var brightness = double.IsFinite(value.Brightness)
                ? value.Brightness
                : fallbackBrightness;

            return new ColorConfiguration(temperature, brightness).Clamp(
                MinimumTemperature,
                MaximumTemperature,
                MinimumBrightness,
                MaximumBrightness
            );
        }

        var changed = false;

        void Update<T>(T current, T next, Action<T> assign)
        {
            if (!EqualityComparer<T>.Default.Equals(current, next))
            {
                assign(next);
                changed = true;
            }
        }

        var day = SanitizeColor(DayConfiguration, 6600, 1);
        var night = SanitizeColor(NightConfiguration, 3900, 0.85);
        var evening = SanitizeColor(EveningConfiguration, 4500, 0.95);

        // The evening is an intermediate stage, so keep it between the day and night values.
        // This matters for settings files saved before the evening stage existed, where the
        // default evening configuration may not fit the user's own day and night configurations.
        evening = new ColorConfiguration(
            ClampBetween(evening.Temperature, night.Temperature, day.Temperature),
            ClampBetween(evening.Brightness, night.Brightness, day.Brightness)
        );

        Update(DayConfiguration, day, v => DayConfiguration = v);
        Update(NightConfiguration, night, v => NightConfiguration = v);
        Update(EveningConfiguration, evening, v => EveningConfiguration = v);

        // Also enforced by the property itself
        Update(
            ConfigurationTransitionDuration,
            Cycle.ClampTransitionDuration(ConfigurationTransitionDuration),
            v => ConfigurationTransitionDuration = v
        );

        Update(
            ConfigurationTransitionOffset,
            double.IsFinite(ConfigurationTransitionOffset)
                ? Math.Clamp(ConfigurationTransitionOffset, 0, 1)
                : 0,
            v => ConfigurationTransitionOffset = v
        );

        Update(
            ConfigurationSmoothingMaxDuration,
            ClampTime(ConfigurationSmoothingMaxDuration, TimeSpan.Zero, TimeSpan.FromMinutes(1)),
            v => ConfigurationSmoothingMaxDuration = v
        );

        // A very short interval would force gamma updates on every tick and waste CPU
        Update(
            GammaPollingInterval,
            ClampTime(GammaPollingInterval, TimeSpan.FromSeconds(0.5), TimeSpan.FromSeconds(10)),
            v => GammaPollingInterval = v
        );

        Update(
            StreamingPorts,
            StreamingPortList.Normalize(StreamingPorts),
            v => StreamingPorts = v
        );

        // Blank entries (which could otherwise match every window), padding, and duplicates
        if (WhitelistedWindowTitles is { } titles)
        {
            var normalizedTitles = WindowTitleKeywords.Normalize(titles);
            if (!titles.SequenceEqual(normalizedTitles, StringComparer.Ordinal))
            {
                WhitelistedWindowTitles = normalizedTitles;
                changed = true;
            }
        }

        // Blank entries, and the same application twice
        if (NonGameApplications is { } nonGames)
        {
            var normalizedNonGames = nonGames
                .Select(GamePaths.Normalize)
                .OfType<string>()
                .Distinct(StringComparer.OrdinalIgnoreCase)
                .ToArray();
            if (!nonGames.SequenceEqual(normalizedNonGames, StringComparer.Ordinal))
            {
                NonGameApplications = normalizedNonGames;
                changed = true;
            }
        }

        if (WhitelistedApplications is { } apps)
        {
            var validApps = apps.Where(a =>
                    a is not null && !string.IsNullOrWhiteSpace(a.ExecutableFilePath)
                )
                .ToArray();
            if (validApps.Length != apps.Count)
            {
                WhitelistedApplications = validApps;
                changed = true;
            }
        }

        // Coordinates that don't exist on Earth (e.g. edited by hand) are treated as not set
        if (Location is { IsValid: false })
        {
            Location = null;
            changed = true;
        }

        // Numeric values that don't correspond to any schedule
        if (!Enum.IsDefined(GrayscaleSchedule))
        {
            GrayscaleSchedule = GrayscaleSchedule.Off;
            changed = true;
        }

        if (!Enum.IsDefined(HueShutdownAction))
        {
            HueShutdownAction = HueShutdownAction.Leave;
            changed = true;
        }

        if (!Enum.IsDefined(HuePauseAction))
        {
            HuePauseAction = HuePauseAction.Restore;
            changed = true;
        }

        Update(
            HueReclaimDuration,
            ClampTime(
                HueReclaimDuration,
                HueService.MinimumReclaimDuration,
                HueService.MaximumReclaimDuration
            ),
            v => HueReclaimDuration = v
        );

        Update(
            LocationName,
            string.IsNullOrWhiteSpace(LocationName) || Location is null ? null
                : LocationName.Trim() is var name && name.Length > MaximumLocationNameLength
                    ? name[..MaximumLocationNameLength]
                : LocationName.Trim(),
            v => LocationName = v
        );

        Update(
            SettingsWindowWidth,
            SanitizeDouble(
                SettingsWindowWidth,
                DefaultSettingsWindowWidth,
                MinimumSettingsWindowWidth,
                10000
            ),
            v => SettingsWindowWidth = v
        );

        Update(
            SettingsWindowHeight,
            SanitizeDouble(
                SettingsWindowHeight,
                DefaultSettingsWindowHeight,
                MinimumSettingsWindowHeight,
                10000
            ),
            v => SettingsWindowHeight = v
        );

        Update(
            LightWarmth,
            SanitizeDouble(
                LightWarmth,
                HueLightController.DefaultWarmth,
                HueLightController.MinimumWarmth,
                HueLightController.MaximumWarmth
            ),
            v => LightWarmth = v
        );

        Update(
            LightDimming,
            SanitizeDouble(
                LightDimming,
                HueLightController.DefaultDimming,
                HueLightController.MinimumDimming,
                HueLightController.MaximumDimming
            ),
            v => LightDimming = v
        );

        Update(
            HuePauseTemperature,
            SanitizeDouble(
                HuePauseTemperature,
                2700,
                HueService.MinimumLookTemperature,
                HueService.MaximumLookTemperature
            ),
            v => HuePauseTemperature = v
        );

        Update(
            HuePauseBrightness,
            SanitizeDouble(HuePauseBrightness, 1, 0.01, 1),
            v => HuePauseBrightness = v
        );

        Update(
            HueShutdownTemperature,
            SanitizeDouble(
                HueShutdownTemperature,
                2200,
                HueService.MinimumLookTemperature,
                HueService.MaximumLookTemperature
            ),
            v => HueShutdownTemperature = v
        );

        Update(
            HueShutdownBrightness,
            SanitizeDouble(HueShutdownBrightness, 0.3, 0.01, 1),
            v => HueShutdownBrightness = v
        );

        if (HueRoomIds is { } roomIds)
        {
            var validRoomIds = roomIds
                .Where(id => !string.IsNullOrWhiteSpace(id))
                .Distinct(StringComparer.Ordinal)
                .ToArray();
            if (!roomIds.SequenceEqual(validRoomIds, StringComparer.Ordinal))
            {
                HueRoomIds = validRoomIds;
                changed = true;
            }
        }

        if (HueExcludedLightIds is { } excludedLightIds)
        {
            var validExcludedIds = excludedLightIds
                .Where(id => !string.IsNullOrWhiteSpace(id))
                .Distinct(StringComparer.Ordinal)
                .ToArray();
            if (!excludedLightIds.SequenceEqual(validExcludedIds, StringComparer.Ordinal))
            {
                HueExcludedLightIds = validExcludedIds;
                changed = true;
            }
        }

        if (!Enum.IsDefined(UpdateCheckFrequency))
        {
            UpdateCheckFrequency = UpdateCheckFrequency.Weekly;
            changed = true;
        }

        if (!Enum.IsDefined(Language))
        {
            Language = Language.System;
            changed = true;
        }

        if (!Enum.IsDefined(Theme))
        {
            Theme = AppTheme.System;
            changed = true;
        }

        // With grayscale always on, turning it off manually only lasts for the session
        if (GrayscaleSchedule == GrayscaleSchedule.On && GrayscaleOverride is not null)
        {
            GrayscaleOverride = null;
            changed = true;
        }

        // Drop entries without a device path (which can't be matched to any display) and
        // duplicates (keeping the last one), and keep offsets within the supported range
        if (MonitorProfiles is { } profiles)
        {
            var sanitizedProfiles = profiles
                .Where(p => p is not null && !string.IsNullOrWhiteSpace(p.DevicePath))
                .GroupBy(p => p.DevicePath, StringComparer.OrdinalIgnoreCase)
                .Select(g => g.Last())
                .Select(p =>
                    p with
                    {
                        LastKnownName = p.LastKnownName ?? "",
                        TemperatureOffset = MonitorProfile.NormalizeTemperatureOffset(
                            p.TemperatureOffset
                        ),
                        BrightnessOffset = double.IsFinite(p.BrightnessOffset)
                            ? MonitorProfile.NormalizeBrightnessOffset(p.BrightnessOffset)
                            : 0,
                    }
                )
                .ToArray();

            if (!profiles.SequenceEqual(sanitizedProfiles))
            {
                MonitorProfiles = sanitizedProfiles;
                changed = true;
            }
        }

        return changed;
    }

    // Copies (rather than moves) the corrupt file, so that if Afterglow is closed before the
    // settings are saved again, the next launch doesn't mistake it for a fresh install
    private void BackUpCorruptFile()
    {
        try
        {
            var filePath = _filePath;
            if (File.Exists(filePath))
                File.Copy(filePath, filePath + ".bak", true);
        }
        catch (Exception ex)
        {
            Debug.WriteLine($"Failed to back up the corrupt settings file: {ex}");
        }
    }

    // Unlike Math.Clamp, this doesn't throw if the bounds are in the wrong order
    private static double ClampBetween(double value, double bound1, double bound2) =>
        Math.Clamp(value, Math.Min(bound1, bound2), Math.Max(bound1, bound2));
}

public partial class SettingsService
{
    [JsonSerializable(typeof(SettingsService))]
    [JsonSourceGenerationOptions(UseStringEnumConverter = true)]
    private partial class SettingsSerializerContext : JsonSerializerContext;
}
