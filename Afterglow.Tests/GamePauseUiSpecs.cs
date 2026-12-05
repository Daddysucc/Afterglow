using System;
using System.IO;
using System.Linq;
using Afterglow.Core;
using Afterglow.Localization;
using Afterglow.Services;
using Afterglow.Utils;
using Afterglow.ViewModels.Components.Settings;
using AwesomeAssertions;
using Xunit;

namespace Afterglow.Tests;

// Pausing for games, as the settings, the dashboard and the "Not a game" action show it
public class GamePauseUiSpecs : IDisposable
{
    private const string HadesPath = @"D:\SteamLibrary\steamapps\common\Hades II\Hades2.exe";

    private static readonly DateTimeOffset Start = new(2026, 12, 5, 20, 0, 0, TimeSpan.Zero);

    private readonly string _directoryPath = Path.Combine(
        Path.GetTempPath(),
        "Afterglow.Tests." + Guid.NewGuid().ToString("N")
    );

    public GamePauseUiSpecs() => Directory.CreateDirectory(_directoryPath);

    public void Dispose()
    {
        try
        {
            Directory.Delete(_directoryPath, true);
        }
        catch (IOException) { }
    }

    private string FilePath => Path.Combine(_directoryPath, "Settings.json");

    private SettingsService LoadSettings(
        string json = """{ "IsFirstTimeExperienceEnabled": false }"""
    )
    {
        File.WriteAllText(FilePath, json);
        var settings = new SettingsService(FilePath);
        settings.Load();
        return settings;
    }

    private SettingsService Reload()
    {
        var settings = new SettingsService(FilePath);
        settings.Load();
        return settings;
    }

    private static GameDetection Detection(
        string? title = "Hades II",
        string exe = "Hades2.exe",
        string? path = HadesPath,
        GameMatchKind kind = GameMatchKind.GameFolder,
        string? detail = "Steam"
    ) => new(title, exe, path, kind, detail, Start);

    // ---- How games read ----

    [Fact]
    public void I_can_see_a_game_named_by_its_window_title()
    {
        // Act & assert
        GameDetectionText.GetName(Detection(title: "  Hades II ")).Should().Be("Hades II");
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("   ")]
    public void I_can_see_a_game_named_by_its_executable_while_its_window_has_no_title(
        string? title
    )
    {
        // Act & assert
        GameDetectionText.GetName(Detection(title: title)).Should().Be("Hades2");
    }

    [Fact]
    public void I_can_see_a_long_game_name_cut_short_to_fit_the_status_sentence()
    {
        // Act
        var name = GameDetectionText.GetShortName(
            Detection(title: "Cyberpunk 2077 (C) 2020 by CD Projekt RED")
        );

        // Assert
        name.Should().Be("Cyberpunk 2077 (C)…");
        name.Length.Should().BeLessThanOrEqualTo(GameDetectionText.MaxStatusNameLength);
        GameDetectionText.GetShortName(Detection(title: "Hades II")).Should().Be("Hades II");
    }

    [Theory]
    [InlineData(GameMatchKind.KnownGame, "Game Bar", "Known to Game Bar")]
    [InlineData(GameMatchKind.GameFolder, "Steam", "Steam folder")]
    [InlineData(GameMatchKind.Launcher, "steam.exe", "Launched by steam.exe")]
    [InlineData(GameMatchKind.Launcher, null, "")]
    [InlineData(GameMatchKind.None, "Steam", "")]
    public void I_can_see_why_an_application_counts_as_a_game(
        GameMatchKind kind,
        string? detail,
        string expected
    )
    {
        // Arrange
        using var localization = new LocalizationManager(LoadSettings());

        // Act & assert
        GameDetectionText
            .GetReason(Detection(kind: kind, detail: detail), localization)
            .Should()
            .Be(expected);
    }

    [Fact]
    public void I_can_see_where_a_game_is_or_that_it_hides_that()
    {
        // Arrange
        using var localization = new LocalizationManager(LoadSettings());

        // Act & assert
        GameDetectionText.GetPath(Detection(), localization).Should().Be(HadesPath);
        GameDetectionText
            .GetPath(Detection(path: null), localization)
            .Should()
            .Be("Path hidden by the game");
    }

    // ---- Settings ----

    [Fact]
    public void I_do_not_get_the_screen_paused_for_games_unless_I_turn_it_on()
    {
        // Act
        var settings = LoadSettings();

        // Assert
        settings.IsPauseWhenGamingEnabled.Should().BeFalse();
        settings.IsPerMonitorGamePauseEnabled.Should().BeTrue();
        settings.NonGameApplications.Should().BeNull();
    }

    [Fact]
    public void I_can_save_my_game_settings_and_load_them_back()
    {
        // Arrange
        var settings = LoadSettings();
        settings.IsPauseWhenGamingEnabled = true;
        settings.IsPerMonitorGamePauseEnabled = false;
        settings.NonGameApplications = [HadesPath, "VALORANT-Win64-Shipping.exe"];

        // Act
        settings.TrySaveToFile().Should().BeTrue();
        var reloaded = Reload();

        // Assert
        reloaded.IsPauseWhenGamingEnabled.Should().BeTrue();
        reloaded.IsPerMonitorGamePauseEnabled.Should().BeFalse();
        reloaded.NonGameApplications.Should().Equal(HadesPath, "VALORANT-Win64-Shipping.exe");
    }

    [Fact]
    public void I_get_blank_and_repeated_non_games_dropped_from_the_settings_file()
    {
        // Act
        var settings = LoadSettings(
            """
            {
              "IsFirstTimeExperienceEnabled": false,
              "NonGameApplications": [ "  ", "D:/Games/x.exe", "d:\\games\\X.EXE", "game.exe" ]
            }
            """
        );

        // Assert
        settings.NonGameApplications.Should().Equal(@"D:\Games\x.exe", "game.exe");
    }

    // ---- "Not a game" ----

    [Fact]
    public void I_can_say_a_detected_application_is_not_a_game()
    {
        // Arrange
        var settings = LoadSettings();
        var service = new GameDetectionService(settings);
        service.Recent.Record(Detection());
        service.Recent.Record(
            Detection(title: "Celeste", exe: "Celeste.exe", path: @"D:\Celeste.exe")
        );
        var listBefore = settings.NonGameApplications;

        // Act
        service.MarkAsNotAGame(Detection());

        // Assert
        settings.NonGameApplications.Should().Equal(HadesPath);
        settings.NonGameApplications.Should().NotBeSameAs(listBefore);
        service.Recent.Items.Select(i => i.ExeFileName).Should().Equal("Celeste.exe");
        Reload().NonGameApplications.Should().Equal(HadesPath);
    }

    [Fact]
    public void I_can_say_a_game_that_hides_its_path_is_not_a_game_by_its_file_name()
    {
        // Arrange
        var settings = LoadSettings();
        var service = new GameDetectionService(settings);

        // Act
        service.MarkAsNotAGame(Detection(path: null, exe: "VALORANT-Win64-Shipping.exe"));

        // Assert
        settings.NonGameApplications.Should().Equal("VALORANT-Win64-Shipping.exe");
    }

    [Fact]
    public void I_get_an_application_listed_once_when_I_say_twice_that_it_is_not_a_game()
    {
        // Arrange
        var settings = LoadSettings();
        var service = new GameDetectionService(settings);
        service.MarkAsNotAGame(Detection());

        // Act
        service.MarkAsNotAGame(Detection(path: HadesPath.ToUpperInvariant()));

        // Assert
        settings.NonGameApplications.Should().HaveCount(1);
    }

    [Fact]
    public void I_can_undo_saying_an_application_is_not_a_game()
    {
        // Arrange
        var settings = LoadSettings();
        var service = new GameDetectionService(settings);
        service.MarkAsNotAGame(Detection());
        service.MarkAsNotAGame(Detection(path: null, exe: "game.exe"));

        // Act
        service.UnmarkAsNotAGame(HadesPath.ToLowerInvariant());

        // Assert
        settings.NonGameApplications.Should().Equal("game.exe");
        Reload().NonGameApplications.Should().Equal("game.exe");
    }

    [Fact]
    public void I_can_undo_nothing_when_an_application_was_never_said_not_to_be_a_game()
    {
        // Arrange
        var settings = LoadSettings();
        var service = new GameDetectionService(settings);
        service.MarkAsNotAGame(Detection());
        var list = settings.NonGameApplications;

        // Act
        service.UnmarkAsNotAGame("other.exe");

        // Assert
        settings.NonGameApplications.Should().BeSameAs(list);
    }

    // ---- Settings tab ----

    [Fact]
    public void I_can_see_recent_detections_and_dismiss_one_from_the_settings()
    {
        // Arrange
        var settings = LoadSettings();
        using var localization = new LocalizationManager(settings);
        var service = new GameDetectionService(settings);
        service.Recent.Record(
            Detection(path: null, title: null, kind: GameMatchKind.Launcher, detail: "steam.exe")
        );
        service.Recent.Record(
            Detection(title: "Celeste", exe: "Celeste.exe", path: @"D:\Celeste.exe")
        );

        using var viewModel = new RulesSettingsTabViewModel(
            settings,
            localization,
            new ExternalApplicationService(),
            service
        );

        // Act
        var before = viewModel.RecentGames;
        viewModel.MarkAsNotAGameCommand.Execute(before[1]);

        // Assert
        before
            .Select(g => (g.Name, g.Details, g.Path))
            .Should()
            .Equal(
                ("Celeste", "Celeste.exe · Steam folder", @"D:\Celeste.exe"),
                ("Hades2", "Hades2.exe · Launched by steam.exe", "Path hidden by the game")
            );
        viewModel.RecentGames.Select(g => g.Name).Should().Equal("Celeste");
        viewModel.NonGames.Should().Equal(new NonGameItem("Hades2.exe", "Hades2.exe"));
        viewModel.HasNonGames.Should().BeTrue();
    }

    [Fact]
    public void I_can_take_an_application_off_the_non_games_from_the_settings()
    {
        // Arrange
        var settings = LoadSettings();
        settings.NonGameApplications = [HadesPath];
        using var localization = new LocalizationManager(settings);
        using var viewModel = new RulesSettingsTabViewModel(
            settings,
            localization,
            new ExternalApplicationService(),
            new GameDetectionService(settings)
        );
        viewModel.NonGames.Should().Equal(new NonGameItem(HadesPath, "Hades2.exe"));

        // Act
        viewModel.UnmarkAsNotAGameCommand.Execute(HadesPath);

        // Assert
        viewModel.NonGames.Should().BeEmpty();
        viewModel.HasNonGames.Should().BeFalse();
    }

    [Fact]
    public void I_can_reset_the_game_settings_with_the_rest_of_the_tab()
    {
        // Arrange
        var settings = LoadSettings();
        settings.IsPauseWhenGamingEnabled = true;
        settings.IsPerMonitorGamePauseEnabled = false;
        settings.NonGameApplications = [HadesPath];
        using var localization = new LocalizationManager(settings);
        using var viewModel = new RulesSettingsTabViewModel(
            settings,
            localization,
            new ExternalApplicationService(),
            new GameDetectionService(settings)
        );

        // Act
        viewModel.ResetTabCommand.Execute(null);

        // Assert
        settings.IsPauseWhenGamingEnabled.Should().BeFalse();
        settings.IsPerMonitorGamePauseEnabled.Should().BeTrue();
        settings.NonGameApplications.Should().BeNull();
    }

    // ---- Undoing "Not a game" ----

    [Fact]
    public void I_get_an_application_back_in_its_place_in_the_recent_detections_when_I_undo_not_a_game()
    {
        // Arrange (newest first: Celeste, Hades, Portal)
        var settings = LoadSettings();
        var service = new GameDetectionService(settings);
        service.Recent.Record(
            Detection(title: "Portal", exe: "portal2.exe", path: @"D:\Portal 2\portal2.exe")
        );
        service.Recent.Record(Detection());
        service.Recent.Record(
            Detection(title: "Celeste", exe: "Celeste.exe", path: @"D:\Celeste.exe")
        );
        service.MarkAsNotAGame(Detection());
        var whileMarked = service.Recent.Items.Select(i => i.Title).ToArray();

        // Act
        service.UnmarkAsNotAGame(HadesPath);

        // Assert
        whileMarked.Should().Equal("Celeste", "Portal");
        service.Recent.Items.Select(i => i.Title).Should().Equal("Celeste", "Hades II", "Portal");
    }

    [Fact]
    public void I_can_see_an_application_back_in_the_settings_recent_detections_when_I_undo_not_a_game()
    {
        // Arrange
        var settings = LoadSettings();
        using var localization = new LocalizationManager(settings);
        var service = new GameDetectionService(settings);
        service.Recent.Record(Detection());
        service.Recent.Record(
            Detection(title: "Celeste", exe: "Celeste.exe", path: @"D:\Celeste.exe")
        );

        using var viewModel = new RulesSettingsTabViewModel(
            settings,
            localization,
            new ExternalApplicationService(),
            service
        );

        viewModel.MarkAsNotAGameCommand.Execute(viewModel.RecentGames[1]);
        viewModel.RecentGames.Select(g => g.Name).Should().Equal("Celeste");

        // Act
        viewModel.UnmarkAsNotAGameCommand.Execute(HadesPath);

        // Assert
        viewModel.RecentGames.Select(g => g.Name).Should().Equal("Celeste", "Hades II");
        viewModel.NonGames.Should().BeEmpty();
    }

    [Fact]
    public void I_get_every_application_back_in_the_recent_detections_when_I_reset_the_tab()
    {
        // Arrange
        var settings = LoadSettings();
        using var localization = new LocalizationManager(settings);
        var service = new GameDetectionService(settings);
        service.Recent.Record(Detection());
        service.MarkAsNotAGame(Detection());

        using var viewModel = new RulesSettingsTabViewModel(
            settings,
            localization,
            new ExternalApplicationService(),
            service
        );

        // Act
        viewModel.ResetTabCommand.Execute(null);

        // Assert
        viewModel.RecentGames.Select(g => g.Name).Should().Equal("Hades II");
    }
}
