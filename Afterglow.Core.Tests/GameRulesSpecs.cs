using System;
using System.Collections.Generic;
using System.Linq;
using Afterglow.Core;
using AwesomeAssertions;
using Xunit;

namespace Afterglow.Core.Tests;

public class GameRulesSpecs
{
    private const string SteamGames = @"C:\Program Files (x86)\Steam\steamapps\common";
    private const string KnownGame = @"E:\Games\Hollow Knight\hollow_knight.exe";

    private const int SteamId = 100;
    private const int LauncherChildId = 200;
    private const int GameId = 300;

    private static GameRules Rules(params string[] nonGames) =>
        GameRules.Create([new(KnownGame, "Game Bar")], [new(SteamGames, "Steam")], nonGames);

    private static GameCandidate Candidate(
        string? path,
        string? exeFileName = null,
        int processId = GameId
    ) => new(processId, exeFileName ?? GamePaths.GetFileName(path), path);

    // steam.exe -> launcher child -> game
    private static ProcessTree LauncherTree(string gameExe = "game.exe") =>
        new(
            new Dictionary<int, ProcessEntry>
            {
                [SteamId] = new(1, "steam.exe"),
                [LauncherChildId] = new(SteamId, "gamelauncher.exe"),
                [GameId] = new(LauncherChildId, gameExe),
            }
        );

    // ---- Known games, game folders and launchers ----

    [Fact]
    public void I_can_get_a_game_recognized_by_its_full_path()
    {
        // Act & assert
        Rules().Match(Candidate(KnownGame)).Kind.Should().Be(GameMatchKind.KnownGame);
    }

    [Fact]
    public void I_can_get_a_game_recognized_by_its_path_ignoring_case_and_slashes()
    {
        // Act & assert
        Rules()
            .Match(Candidate("e:/games/hollow knight//HOLLOW_KNIGHT.EXE"))
            .Kind.Should()
            .Be(GameMatchKind.KnownGame);
    }

    [Fact]
    public void I_can_get_a_game_recognized_by_the_folder_it_is_installed_in()
    {
        // Act & assert
        Rules()
            .Match(Candidate(SteamGames + @"\Hades\x64\Hades.exe"))
            .Kind.Should()
            .Be(GameMatchKind.GameFolder);
    }

    [Fact]
    public void I_cannot_get_an_application_recognized_as_a_game_by_a_folder_that_only_starts_the_same()
    {
        // Act & assert
        Rules()
            .Match(Candidate(SteamGames + @"2\Tool\tool.exe"))
            .Kind.Should()
            .Be(GameMatchKind.None);
    }

    [Fact]
    public void I_can_get_a_game_recognized_by_the_launcher_that_started_it()
    {
        // Act & assert
        Rules()
            .Match(Candidate(@"F:\Elsewhere\game.exe"), () => LauncherTree())
            .Kind.Should()
            .Be(GameMatchKind.Launcher);
    }

    [Fact]
    public void I_cannot_get_an_ordinary_application_recognized_as_a_game()
    {
        // Arrange
        var tree = new ProcessTree(
            new Dictionary<int, ProcessEntry>
            {
                [1] = new(0, "explorer.exe"),
                [GameId] = new(1, "notepad.exe"),
            }
        );

        // Act & assert
        Rules()
            .Match(Candidate(@"C:\Windows\notepad.exe"), () => tree)
            .Kind.Should()
            .Be(GameMatchKind.None);
    }

    [Fact]
    public void I_do_not_get_processes_listed_when_the_game_is_recognized_without_them()
    {
        // Arrange
        var isTreeRequested = false;

        // Act
        var match = Rules()
            .Match(
                Candidate(KnownGame),
                () =>
                {
                    isTreeRequested = true;
                    return LauncherTree();
                }
            );

        // Assert
        match.Kind.Should().Be(GameMatchKind.KnownGame);
        isTreeRequested.Should().BeFalse();
    }

    [Fact]
    public void I_cannot_get_an_application_recognized_as_a_game_when_there_is_nothing_to_go_by()
    {
        // Act & assert
        Rules()
            .Match(new GameCandidate(GameId, null, null), () => LauncherTree())
            .Kind.Should()
            .Be(GameMatchKind.None);
    }

    // ---- Hidden paths (anti-cheat) ----

    [Fact]
    public void I_can_get_a_game_with_a_hidden_path_recognized_by_its_file_name()
    {
        // Act & assert
        Rules()
            .Match(new GameCandidate(GameId, "Hollow_Knight.exe", null))
            .Kind.Should()
            .Be(GameMatchKind.KnownGame);
    }

    [Fact]
    public void I_can_get_a_game_with_a_hidden_path_recognized_by_the_launcher_that_started_it()
    {
        // Act & assert
        Rules()
            .Match(
                new GameCandidate(GameId, "VALORANT-Win64-Shipping.exe", null),
                () => LauncherTree()
            )
            .Kind.Should()
            .Be(GameMatchKind.Launcher);
    }

    [Fact]
    public void I_cannot_get_an_application_with_a_hidden_path_recognized_by_a_game_folder()
    {
        // Act & assert
        Rules()
            .Match(new GameCandidate(GameId, "Hades.exe", null))
            .Kind.Should()
            .Be(GameMatchKind.None);
    }

    [Fact]
    public void I_cannot_get_an_application_with_a_visible_path_recognized_only_by_sharing_a_game_s_file_name()
    {
        // Act & assert
        Rules()
            .Match(Candidate(@"C:\Tools\hollow_knight.exe"))
            .Kind.Should()
            .Be(GameMatchKind.None);
    }

    // ---- Applications that aren't games ----

    [Theory]
    [InlineData("chrome.exe")]
    [InlineData("msedge.exe")]
    [InlineData("WindowsTerminal.exe")]
    [InlineData("steamwebhelper.exe")]
    [InlineData("LeagueClientUx.exe")]
    [InlineData("Battle.net Helper.exe")]
    [InlineData("UnityCrashHandler64.exe")]
    [InlineData("wallpaper64.exe")]
    [InlineData("LosslessScaling.exe")]
    [InlineData("obs64.exe")]
    [InlineData("BorderlessGaming.exe")]
    [InlineData("Playnite.DesktopApp.exe")]
    [InlineData("Playnite.FullscreenApp.exe")]
    [InlineData("ModOrganizer.exe")]
    [InlineData("BsgLauncher.exe")]
    [InlineData("RSI Launcher.exe")]
    [InlineData("HYP.exe")]
    public void I_cannot_get_a_built_in_non_game_recognized_as_a_game_in_a_game_folder_or_from_a_launcher(
        string exeFileName
    )
    {
        // Arrange
        var rules = GameRules.Create(
            [new(SteamGames + @"\Tool\" + exeFileName, "Steam")],
            [new(SteamGames, "Steam")],
            null
        );

        // Act & assert
        rules
            .Match(Candidate(SteamGames + @"\Tool\" + exeFileName), () => LauncherTree(exeFileName))
            .Kind.Should()
            .Be(GameMatchKind.None);
        rules
            .Match(
                new GameCandidate(GameId, exeFileName.ToUpperInvariant(), null),
                () => LauncherTree(exeFileName)
            )
            .Kind.Should()
            .Be(GameMatchKind.None);
    }

    [Fact]
    public void I_cannot_get_a_launcher_recognized_as_a_game_from_the_launcher_service_that_started_it()
    {
        // Arrange
        var tree = new ProcessTree(
            new Dictionary<int, ProcessEntry>
            {
                [SteamId] = new(1, "steam.exe"),
                [GameId] = new(SteamId, "steamwebhelper.exe"),
            }
        );

        // Act & assert
        Rules()
            .Match(new GameCandidate(GameId, "steamwebhelper.exe", null), () => tree)
            .Kind.Should()
            .Be(GameMatchKind.None);
    }

    [Fact]
    public void I_can_mark_a_game_as_not_a_game_by_its_full_path()
    {
        // Act & assert
        Rules(KnownGame.ToUpperInvariant())
            .Match(Candidate(KnownGame), () => LauncherTree())
            .Kind.Should()
            .Be(GameMatchKind.None);
    }

    [Fact]
    public void I_can_mark_a_game_as_not_a_game_by_its_file_name_wherever_it_is()
    {
        // Act & assert
        Rules("hades.exe")
            .Match(Candidate(SteamGames + @"\Hades\x64\Hades.exe"), () => LauncherTree())
            .Kind.Should()
            .Be(GameMatchKind.None);
    }

    [Fact]
    public void I_can_mark_a_game_with_a_hidden_path_as_not_a_game_by_the_path_it_was_marked_with()
    {
        // Act & assert
        Rules(KnownGame)
            .Match(new GameCandidate(GameId, "hollow_knight.exe", null), () => LauncherTree())
            .Kind.Should()
            .Be(GameMatchKind.None);
    }

    [Fact]
    public void I_still_get_another_copy_of_a_game_recognized_after_marking_one_copy_as_not_a_game()
    {
        // Act & assert
        Rules(@"D:\Old\hollow_knight.exe")
            .Match(Candidate(KnownGame))
            .Kind.Should()
            .Be(GameMatchKind.KnownGame);
    }

    [Fact]
    public void I_cannot_get_a_built_in_non_game_known_by_its_file_name_when_its_path_is_hidden()
    {
        // Arrange
        var rules = GameRules.Create([new(@"D:\Store\Tools\obs64.exe", "Steam")], null, null);

        // Act & assert
        rules
            .Match(new GameCandidate(GameId, "obs64.exe", null))
            .Kind.Should()
            .Be(GameMatchKind.None);
    }

    [Fact]
    public void I_can_create_rules_from_missing_or_blank_lists()
    {
        // Arrange
        var rules = GameRules.Create(
            null,
            [new("", "Steam"), new("   ", "Steam"), new(null!, "Steam"), new("relative", "Steam")],
            [null, " "]
        );

        // Act & assert
        rules.Match(Candidate(KnownGame)).Kind.Should().Be(GameMatchKind.None);
        GameRules.Empty.Match(Candidate(KnownGame)).Kind.Should().Be(GameMatchKind.None);
    }

    // ---- Process ancestry ----

    [Theory]
    [InlineData("steam.exe")]
    [InlineData("EpicGamesLauncher.exe")]
    [InlineData("RiotClientServices.exe")]
    [InlineData("EABackgroundService.exe")]
    [InlineData("Playnite.DesktopApp.exe")]
    [InlineData("Playnite.FullscreenApp.exe")]
    [InlineData("BsgLauncher.exe")]
    [InlineData("RSI Launcher.exe")]
    [InlineData("HYP.exe")]
    [InlineData("BEService.exe")]
    public void I_can_get_a_game_recognized_from_any_launcher_or_broker(string launcher)
    {
        // Arrange
        var tree = new ProcessTree(
            new Dictionary<int, ProcessEntry>
            {
                [SteamId] = new(1, launcher.ToUpperInvariant()),
                [GameId] = new(SteamId, "game.exe"),
            }
        );

        // Act & assert
        Rules()
            .Match(new GameCandidate(GameId, "game.exe", null), () => tree)
            .Kind.Should()
            .Be(GameMatchKind.Launcher);
    }

    [Fact]
    public void I_cannot_get_a_game_recognized_from_a_process_with_a_generic_launcher_like_name()
    {
        // Arrange (Battle.net's agent, but also any number of unrelated tools)
        var tree = new ProcessTree(
            new Dictionary<int, ProcessEntry>
            {
                [SteamId] = new(1, "Agent.exe"),
                [GameId] = new(SteamId, "tool.exe"),
            }
        );

        // Act & assert
        Rules()
            .Match(new GameCandidate(GameId, "tool.exe", null), () => tree)
            .Should()
            .Be(GameMatch.None);
    }

    [Theory]
    [InlineData("msedgewebview2.exe")]
    [InlineData("msiexec.exe")]
    [InlineData("RiotClientCrashHandler.exe")]
    [InlineData("ApplicationFrameHost.exe")]
    [InlineData("BongoCat.exe")]
    public void I_cannot_get_web_views_installers_or_crash_handlers_recognized_as_games(
        string exeFileName
    )
    {
        // Act & assert
        Rules()
            .Match(new GameCandidate(GameId, exeFileName, null), () => LauncherTree(exeFileName))
            .Should()
            .Be(GameMatch.None);
    }

    // ---- Why ----

    [Fact]
    public void I_can_tell_which_source_knows_a_game()
    {
        // Act & assert
        Rules()
            .Match(Candidate(KnownGame))
            .Should()
            .Be(new GameMatch(GameMatchKind.KnownGame, "Game Bar"));
        Rules()
            .Match(new GameCandidate(GameId, "hollow_knight.exe", null))
            .Should()
            .Be(new GameMatch(GameMatchKind.KnownGame, "Game Bar"));
    }

    [Fact]
    public void I_can_tell_which_store_s_folder_a_game_is_installed_in()
    {
        // Act & assert
        Rules()
            .Match(Candidate(SteamGames + @"\Hades\Hades.exe"))
            .Should()
            .Be(new GameMatch(GameMatchKind.GameFolder, "Steam"));
    }

    [Fact]
    public void I_can_tell_which_launcher_started_a_game()
    {
        // Act & assert
        Rules()
            .Match(Candidate(@"F:\Elsewhere\game.exe"), () => LauncherTree())
            .Should()
            .Be(new GameMatch(GameMatchKind.Launcher, "steam.exe"));
    }

    [Fact]
    public void I_get_the_first_source_named_when_several_know_a_game()
    {
        // Arrange
        var rules = GameRules.Create(
            [new(KnownGame, "Game Bar"), new(KnownGame.ToUpperInvariant(), "Epic Games")],
            null,
            null
        );

        // Act & assert
        rules.Match(Candidate(KnownGame)).Detail.Should().Be("Game Bar");
    }

    [Fact]
    public void I_get_no_detail_when_an_application_is_not_a_game()
    {
        // Act
        var match = Rules().Match(Candidate(@"C:\Windows\notepad.exe"));

        // Assert
        match.IsMatched.Should().BeFalse();
        match.Detail.Should().BeNull();
    }

    [Fact]
    public void I_get_the_ancestors_of_a_process_nearest_first()
    {
        // Act
        var ancestors = LauncherTree().GetAncestors(GameId).Select(a => a.ExeFileName);

        // Assert
        ancestors.Should().Equal("gamelauncher.exe", "steam.exe");
    }

    [Fact]
    public void I_get_no_ancestors_for_a_process_that_is_not_listed()
    {
        // Act & assert
        LauncherTree().GetAncestors(999).Should().BeEmpty();
        ProcessTree.Empty.GetAncestors(GameId).Should().BeEmpty();
    }

    [Fact]
    public void I_get_ancestors_up_to_a_parent_that_has_exited()
    {
        // Arrange
        var tree = new ProcessTree(
            new Dictionary<int, ProcessEntry>
            {
                [LauncherChildId] = new(SteamId, "gamelauncher.exe"),
                [GameId] = new(LauncherChildId, "game.exe"),
            }
        );

        // Act & assert
        tree.GetAncestors(GameId).Select(a => a.ExeFileName).Should().Equal("gamelauncher.exe");
    }

    [Fact]
    public void I_get_ancestors_without_looping_when_process_IDs_form_a_cycle()
    {
        // Arrange
        var tree = new ProcessTree(
            new Dictionary<int, ProcessEntry>
            {
                [1] = new(3, "a.exe"),
                [2] = new(1, "b.exe"),
                [3] = new(2, "c.exe"),
                [4] = new(4, "self.exe"),
            }
        );

        // Act & assert
        tree.GetAncestors(3).Select(a => a.ExeFileName).Should().Equal("b.exe", "a.exe");
        tree.GetAncestors(4).Should().BeEmpty();
    }

    [Fact]
    public void I_cannot_get_a_game_recognized_from_a_launcher_on_the_far_side_of_a_cycle()
    {
        // Arrange
        var tree = new ProcessTree(
            new Dictionary<int, ProcessEntry>
            {
                [1] = new(GameId, "a.exe"),
                [GameId] = new(1, "game.exe"),
            }
        );

        // Act & assert
        Rules()
            .Match(new GameCandidate(GameId, "game.exe", null), () => tree)
            .Kind.Should()
            .Be(GameMatchKind.None);
    }

    [Fact]
    public void I_get_ancestors_up_to_a_parent_whose_ID_was_reused_by_a_later_process()
    {
        // Arrange
        var start = new DateTimeOffset(2026, 12, 5, 20, 0, 0, TimeSpan.Zero);
        var tree = new ProcessTree(
            new Dictionary<int, ProcessEntry>
            {
                // Steam exited, and its ID went to a process that started after the game
                [SteamId] = new(1, "steam.exe", start.AddMinutes(5)),
                [GameId] = new(SteamId, "game.exe", start),
            }
        );

        // Act & assert
        tree.GetAncestors(GameId).Should().BeEmpty();
        Rules()
            .Match(new GameCandidate(GameId, "game.exe", null), () => tree)
            .Kind.Should()
            .Be(GameMatchKind.None);
    }

    [Fact]
    public void I_get_ancestors_through_parents_whose_start_time_is_unknown()
    {
        // Arrange
        var tree = new ProcessTree(
            new Dictionary<int, ProcessEntry>
            {
                [SteamId] = new(1, "steam.exe"),
                [GameId] = new(SteamId, "game.exe", DateTimeOffset.UnixEpoch),
            }
        );

        // Act & assert
        tree.GetAncestors(GameId).Select(a => a.ExeFileName).Should().Equal("steam.exe");
    }

    [Fact]
    public void I_get_ancestors_only_up_to_a_bounded_depth()
    {
        // Arrange
        var processes = new Dictionary<int, ProcessEntry>();
        for (var id = 1; id <= 1000; id++)
            processes[id] = new ProcessEntry(id + 1, $"p{id}.exe");

        // Act & assert
        new ProcessTree(processes)
            .GetAncestors(1)
            .Count()
            .Should()
            .BeLessThan(100);
    }

    // ---- Folders that can't hold only games ----

    [Theory]
    [InlineData(@"D:\Games")]
    [InlineData(@"C:\Program Files (x86)\Steam\steamapps\common")]
    [InlineData(@"C:\Program Files\Epic Games\Fortnite")]
    [InlineData(@"C:\XboxGames")]
    [InlineData(@"D:/SteamLibrary/steamapps/common/")]
    [InlineData(@"C:\Users\Alex\Games")]
    [InlineData(@"C:\Users\Alex\AppData\Local\Programs\Riot")]
    [InlineData(@"\\server\share\Games")]
    [InlineData(@"\\?\D:\Games")]
    public void I_can_get_a_folder_taken_as_one_that_holds_only_games(string folder)
    {
        // Act & assert
        GamePaths.IsSafeGameFolder(folder).Should().BeTrue();
    }

    [Theory]
    // Drives' and shares' roots
    [InlineData(@"C:\")]
    [InlineData(@"C:")]
    [InlineData(@"d:/")]
    [InlineData(@"\\server\share")]
    [InlineData(@"\\server\share\")]
    // Windows' own broad folders
    [InlineData(@"C:\Windows")]
    [InlineData(@"C:\windows\System32")]
    [InlineData(@"C:\Program Files")]
    [InlineData(@"C:\Program Files (x86)\")]
    [InlineData(@"C:\Program Files\WindowsApps")]
    [InlineData(@"C:\Program Files (x86)\Common Files")]
    [InlineData(@"C:\ProgramData")]
    [InlineData(@"C:\Users")]
    [InlineData(@"C:\Users\Alex")]
    [InlineData(@"C:\Users\Alex\AppData\Roaming")]
    [InlineData(@"C:\Users\Alex\AppData\Local")]
    [InlineData(@"C:\Users\Alex\Documents")]
    [InlineData(@"C:\Users\Alex\Desktop")]
    [InlineData(@"C:\Users\Alex\Downloads")]
    // Not full paths
    [InlineData(@"Games")]
    [InlineData(@"Games\Hades")]
    [InlineData(@"\Games")]
    [InlineData(@"C:Games")]
    [InlineData(@"\\.\C:\Games")]
    [InlineData(@"C:\Games\..\Windows")]
    [InlineData("")]
    [InlineData("   ")]
    [InlineData(null)]
    public void I_cannot_get_a_drive_root_a_broad_folder_or_a_partial_path_taken_as_a_games_folder(
        string? folder
    )
    {
        // Act & assert
        GamePaths.IsSafeGameFolder(folder).Should().BeFalse();
    }

    [Theory]
    [InlineData(@"C:\", "GOG")]
    [InlineData(@"C:\Program Files", "Epic Games")]
    [InlineData(@"C:\Users\Alex", "Riot Games")]
    [InlineData(@"C:\ProgramData", "EA")]
    public void I_do_not_get_every_application_in_a_broad_folder_a_store_lists_taken_as_a_game(
        string folder,
        string source
    )
    {
        // Arrange (a store's entry that's broken or was edited by hand)
        var rules = GameRules.Create(null, [new(folder, source), new(SteamGames, "Steam")], null);

        // Act & assert
        rules
            .Match(Candidate(@"C:\Program Files\Notepad++\notepad++.exe"))
            .Should()
            .Be(GameMatch.None);
        rules
            .Match(Candidate(@"C:\Users\Alex\AppData\Local\Discord\Discord.exe"))
            .Should()
            .Be(GameMatch.None);
        rules
            .Match(Candidate(SteamGames + @"\Hades\Hades.exe"))
            .Should()
            .Be(new GameMatch(GameMatchKind.GameFolder, "Steam"));
    }

    // ---- Mod managers ----

    [Fact]
    public void I_do_not_get_the_tools_a_mod_manager_starts_taken_as_games()
    {
        // Arrange (Mod Organizer starts modding tools as often as games)
        var tree = new ProcessTree(
            new Dictionary<int, ProcessEntry>
            {
                [SteamId] = new(1, "ModOrganizer.exe"),
                [GameId] = new(SteamId, "SSEEdit.exe"),
            }
        );

        // Act & assert
        Rules()
            .Match(Candidate(@"E:\Modding\SSEEdit\SSEEdit.exe"), () => tree)
            .Should()
            .Be(GameMatch.None);
        GameRules.Launchers.Should().NotContain("ModOrganizer.exe");
        GameRules.BuiltInNonGames.Should().Contain("ModOrganizer.exe");
    }
}
