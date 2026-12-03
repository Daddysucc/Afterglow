using System;
using System.IO;
using System.Threading;
using Afterglow.Core;
using Afterglow.Models;
using Afterglow.Services;
using AwesomeAssertions;
using Xunit;

namespace Afterglow.Tests;

// Only the file is ever written here (TrySaveToFile), never the registry (Save)
public class SettingsFileAccessSpecs : IDisposable
{
    private readonly string _directoryPath = Path.Combine(
        Path.GetTempPath(),
        "Afterglow.Tests." + Guid.NewGuid().ToString("N")
    );

    private const string Json = """
        {
          "IsFirstTimeExperienceEnabled": false,
          "NightConfiguration": { "Temperature": 3100, "Brightness": 0.7 }
        }
        """;

    public SettingsFileAccessSpecs() => Directory.CreateDirectory(_directoryPath);

    private string FilePath => Path.Combine(_directoryPath, "Settings.json");

    [Fact]
    public void I_can_load_a_settings_file_that_is_briefly_locked_by_another_process()
    {
        // Arrange
        // E.g. a cloud sync client or an antivirus scan right after signing in
        File.WriteAllText(FilePath, Json);
        var lockStream = new FileStream(FilePath, FileMode.Open, FileAccess.Read, FileShare.None);

        // Released on a dedicated thread rather than a thread pool timer: other tests running in
        // parallel can keep the thread pool busy, delaying the release past the last retry
        var releaseThread = new Thread(() =>
        {
            Thread.Sleep(SettingsService.FileAccessRetryDelay * 1.5);
            lockStream.Dispose();
        })
        {
            IsBackground = true,
            Priority = ThreadPriority.AboveNormal,
        };
        releaseThread.Start();

        var settings = new SettingsService(FilePath);

        // Act
        var wasLoaded = settings.Load();
        releaseThread.Join();

        // Assert
        wasLoaded.Should().BeTrue();
        settings.NightConfiguration.Should().Be(new ColorConfiguration(3100, 0.7));
        File.Exists(FilePath + ".bak").Should().BeFalse();
    }

    [Fact]
    public void I_do_not_lose_my_settings_when_the_file_stays_locked_while_the_app_starts()
    {
        // Arrange
        File.WriteAllText(FilePath, Json);
        var settings = new SettingsService(FilePath);

        bool wasLoaded;
        using (new FileStream(FilePath, FileMode.Open, FileAccess.Read, FileShare.None))
        {
            // Act
            wasLoaded = settings.Load();
        }

        // Assert
        // Defaults are used for this session, but the file isn't treated as corrupt...
        wasLoaded.Should().BeFalse();
        settings.NightConfiguration.Should().NotBe(new ColorConfiguration(3100, 0.7));
        settings.IsFirstTimeExperienceEnabled.Should().BeFalse();
        File.Exists(FilePath + ".bak").Should().BeFalse();

        // ...and isn't overwritten with the defaults later on
        settings.TrySaveToFile().Should().BeFalse();
        File.ReadAllText(FilePath).Should().Be(Json);
    }

    [Fact]
    public void I_do_not_get_a_crash_when_the_settings_file_is_read_only()
    {
        // Arrange
        File.WriteAllText(FilePath, Json);
        File.SetAttributes(FilePath, FileAttributes.ReadOnly);

        try
        {
            var settings = new SettingsService(FilePath);
            settings.Load().Should().BeTrue();
            settings.NightConfiguration = new ColorConfiguration(2000, 0.5);

            // Act
            var isSaved = settings.TrySaveToFile();

            // Assert
            isSaved.Should().BeFalse();
            File.ReadAllText(FilePath).Should().Be(Json);
        }
        finally
        {
            File.SetAttributes(FilePath, FileAttributes.Normal);
        }
    }

    [Fact]
    public void I_can_save_settings_and_load_them_back()
    {
        // Arrange
        File.WriteAllText(FilePath, Json);
        var settings = new SettingsService(FilePath);
        settings.Load();
        settings.NightConfiguration = new ColorConfiguration(2000, 0.5);
        settings.IsPerceptualMonitorOffsetEnabled = false;

        // Act
        var isSaved = settings.TrySaveToFile();

        var reloaded = new SettingsService(FilePath);
        reloaded.Load();

        // Assert
        isSaved.Should().BeTrue();
        reloaded.NightConfiguration.Should().Be(new ColorConfiguration(2000, 0.5));
        reloaded.IsPerceptualMonitorOffsetEnabled.Should().BeFalse();

        // Derived values are not written to the file
        File.ReadAllText(FilePath).Should().NotContain("\"MonitorOffsetScaling\"");
    }

    [Fact]
    public void I_automatically_save_wallpaper_and_settings_changes_without_clicking_back()
    {
        // Arrange
        using var settings = new SettingsService(FilePath);
        settings.AutoSaveDelay = TimeSpan.FromMilliseconds(25);
        settings.Load();
        settings.EnableAutoSave(syncUserRegistry: false);

        // Act
        settings.IsDynamicWallpaperEnabled = true;
        settings.IsWallpaperSpanningMonitors = true;
        settings.IsLockScreenMatched = true;

        SpinWait
            .SpinUntil(() => !settings.HasUnsavedFileChanges, TimeSpan.FromSeconds(5))
            .Should()
            .BeTrue();

        using var reloaded = new SettingsService(FilePath);
        var wasLoaded = reloaded.Load();

        // Assert
        wasLoaded.Should().BeTrue();
        reloaded.IsDynamicWallpaperEnabled.Should().BeTrue();
        reloaded.IsWallpaperSpanningMonitors.Should().BeTrue();
        reloaded.IsLockScreenMatched.Should().BeTrue();
        Directory.GetFiles(_directoryPath, "*.tmp").Should().BeEmpty();
    }

    [Fact]
    public void I_persist_settings_when_flushed_immediately_before_debounce_elapses()
    {
        // Arrange
        using var settings = new SettingsService(FilePath);
        settings.AutoSaveDelay = TimeSpan.FromSeconds(10);
        settings.Load();
        settings.EnableAutoSave(syncUserRegistry: false);

        // Act
        settings.IsWallpaperSpanningMonitors = true;
        settings.IsAccentColorMatched = false;
        settings.FlushPendingSaves(includeUserRegistry: false, includeElevatedRegistry: false);

        using var reloaded = new SettingsService(FilePath);
        var wasLoaded = reloaded.Load();

        // Assert
        wasLoaded.Should().BeTrue();
        settings.HasUnsavedFileChanges.Should().BeFalse();
        reloaded.IsWallpaperSpanningMonitors.Should().BeTrue();
        reloaded.IsAccentColorMatched.Should().BeFalse();
    }

    [Fact]
    public void I_sanitize_out_of_bounds_and_non_finite_settings_back_to_safe_bounds()
    {
        // Arrange
        using var settings = new SettingsService(FilePath);
        settings.Load();
        settings.DayConfiguration = new ColorConfiguration(double.NaN, double.PositiveInfinity);
        settings.NightConfiguration = new ColorConfiguration(100, -5);
        settings.LightWarmth = 999;
        settings.LightDimming = -2;
        settings.HuePauseTemperature = 100;
        settings.HuePauseBrightness = 5;
        settings.HueShutdownTemperature = 99_999;
        settings.HueShutdownBrightness = double.NaN;
        settings.WhitelistedApplications = [null!, new ExternalApplication("   ")];
        settings.HueRoomIds = ["room-1", "", "room-1"];
        settings.MonitorProfiles =
        [
            new MonitorProfile
            {
                DevicePath = "display-1",
                LastKnownName = "Primary",
                TemperatureOffset = 9999,
                BrightnessOffset = double.NaN,
            },
            new MonitorProfile { DevicePath = "   ", TemperatureOffset = 100 },
        ];

        // Act
        settings.FlushPendingToFileOnCrash(null);

        using var reloaded = new SettingsService(FilePath);
        var wasLoaded = reloaded.Load();

        // Assert
        wasLoaded.Should().BeTrue();
        reloaded
            .DayConfiguration.Should()
            .Be(new ColorConfiguration(6600, settings.MaximumBrightness));
        reloaded
            .NightConfiguration.Should()
            .Be(new ColorConfiguration(settings.MinimumTemperature, settings.MinimumBrightness));
        reloaded.LightWarmth.Should().Be(HueLightController.MaximumWarmth);
        reloaded.LightDimming.Should().Be(HueLightController.MinimumDimming);
        reloaded.HuePauseTemperature.Should().Be(HueService.MinimumLookTemperature);
        reloaded.HuePauseBrightness.Should().Be(1);
        reloaded.HueShutdownTemperature.Should().Be(HueService.MaximumLookTemperature);
        reloaded.HueShutdownBrightness.Should().Be(0.3);
        reloaded.WhitelistedApplications.Should().BeEmpty();
        reloaded.HueRoomIds.Should().Equal("room-1");
        reloaded.MonitorProfiles.Should().ContainSingle();
        reloaded
            .MonitorProfiles![0]
            .TemperatureOffset.Should()
            .Be(MonitorProfile.MaxTemperatureOffset);
        reloaded.MonitorProfiles![0].BrightnessOffset.Should().Be(0);
    }

    [Fact]
    public void I_revert_wallpaper_setting_that_triggered_a_crash_while_preserving_other_changes()
    {
        // Arrange
        using var settings = new SettingsService(FilePath);
        settings.Load();
        settings.NightConfiguration = new ColorConfiguration(2900, 0.75);
        settings.IsDynamicWallpaperEnabled = true;
        settings.IsWallpaperSpanningMonitors = true;

        // Act
        settings.FlushPendingToFileOnCrash(
            new InvalidOperationException("Failure in D3D11SkyRenderer.Render")
        );

        using var reloaded = new SettingsService(FilePath);
        reloaded.Load();

        // Assert
        reloaded.IsWallpaperSpanningMonitors.Should().BeFalse();
        reloaded.IsDynamicWallpaperEnabled.Should().BeTrue();
        reloaded.NightConfiguration.Should().Be(new ColorConfiguration(2900, 0.75));
    }

    [Fact]
    public void I_revert_subsystem_setting_on_subsystem_crash_and_keep_settings_on_unrelated_crash()
    {
        // Hue crash reverts IsHueEnabled while keeping unrelated changes
        using (var settings = new SettingsService(FilePath))
        {
            settings.Load();
            settings.IsWallpaperSpanningMonitors = true;
            settings.IsHueEnabled = true;
            settings.FlushPendingToFileOnCrash(
                new InvalidOperationException("Failure in HueService.Poll")
            );
        }

        using (var reloaded = new SettingsService(FilePath))
        {
            reloaded.Load();
            reloaded.IsHueEnabled.Should().BeFalse();
            reloaded.IsWallpaperSpanningMonitors.Should().BeTrue();
        }

        // Grayscale crash disables grayscale schedule/override
        using (var settings = new SettingsService(FilePath))
        {
            settings.Load();
            settings.GrayscaleSchedule = GrayscaleSchedule.NightOnly;
            settings.GrayscaleOverride = true;
            settings.FlushPendingToFileOnCrash(
                new InvalidOperationException("Failure in GrayscaleService")
            );
        }

        using (var reloaded = new SettingsService(FilePath))
        {
            reloaded.Load();
            reloaded.GrayscaleSchedule.Should().Be(GrayscaleSchedule.Off);
            reloaded.GrayscaleOverride.Should().BeNull();
        }

        // Unrelated crash preserves all valid pending changes
        using (var settings = new SettingsService(FilePath))
        {
            settings.Load();
            settings.IsWallpaperSpanningMonitors = true;
            settings.IsHueEnabled = true;
            settings.GrayscaleSchedule = GrayscaleSchedule.NightOnly;
            settings.FlushPendingToFileOnCrash(
                new InvalidOperationException("Unrelated UI exception")
            );
        }

        using (var reloaded = new SettingsService(FilePath))
        {
            reloaded.Load();
            reloaded.IsWallpaperSpanningMonitors.Should().BeTrue();
            reloaded.IsHueEnabled.Should().BeTrue();
            reloaded.GrayscaleSchedule.Should().Be(GrayscaleSchedule.NightOnly);
        }
    }

    public void Dispose()
    {
        try
        {
            Directory.Delete(_directoryPath, true);
        }
        catch
        {
            // Ignore
        }
    }
}
