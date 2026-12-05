using System;
using System.Linq;
using Afterglow.Core;
using AwesomeAssertions;
using Xunit;

namespace Afterglow.Core.Tests;

public class EpicInstallationsSpecs
{
    [Fact]
    public void I_can_get_games_from_an_Epic_installations_file()
    {
        // Arrange
        var jsonl = """
            {"InstallLocation":"D:\\Epic Games\\Hades","LaunchExecutable":"Hades.exe"}
            {"InstallLocation":"D:\\Epic Games\\Fortnite","LaunchExecutable":"FortniteGame/Binaries/Win64/FortniteLauncher.exe"}
            """;

        // Act
        var games = GameLibraries.ParseEpicInstallations(jsonl);

        // Assert
        games
            .Should()
            .Equal(
                new EpicGame(@"D:\Epic Games\Hades", @"D:\Epic Games\Hades\Hades.exe"),
                new EpicGame(
                    @"D:\Epic Games\Fortnite",
                    @"D:\Epic Games\Fortnite\FortniteGame\Binaries\Win64\FortniteLauncher.exe"
                )
            );
    }

    [Theory]
    [InlineData("installLocation", "launchExecutable")]
    [InlineData("install_location", "launch_executable")]
    [InlineData("installPath", "executable")]
    [InlineData("dir", "executable")]
    public void I_can_get_games_whatever_the_spelling_of_their_properties(
        string locationName,
        string executableName
    )
    {
        // Arrange
        var jsonl =
            $"{{\"{locationName}\":\"D:/Epic Games/Hades\",\"{executableName}\":\"Hades.exe\"}}";

        // Act
        var games = GameLibraries.ParseEpicInstallations(jsonl);

        // Assert
        games
            .Should()
            .Equal(new EpicGame(@"D:\Epic Games\Hades", @"D:\Epic Games\Hades\Hades.exe"));
    }

    [Fact]
    public void I_get_an_absolute_launch_executable_as_it_is()
    {
        // Arrange
        var jsonl = """
            {"InstallLocation":"D:\\Epic Games\\Hades","LaunchExecutable":"E:\\Other\\game.exe"}
            """;

        // Act
        var games = GameLibraries.ParseEpicInstallations(jsonl);

        // Assert
        games.Should().Equal(new EpicGame(@"D:\Epic Games\Hades", @"E:\Other\game.exe"));
    }

    [Fact]
    public void I_get_no_executable_for_a_game_that_does_not_name_one()
    {
        // Arrange
        var jsonl = """
            {"InstallLocation":"D:\\Epic Games\\Hades"}
            """;

        // Act
        var games = GameLibraries.ParseEpicInstallations(jsonl);

        // Assert
        games.Should().Equal(new EpicGame(@"D:\Epic Games\Hades", null));
    }

    [Fact]
    public void I_do_not_get_an_installation_that_is_not_a_game()
    {
        // Arrange
        var jsonl = """
            {"AppCategories":["engines"],"InstallLocation":"D:\\Epic Games\\Engine"}
            """;

        // Act
        var games = GameLibraries.ParseEpicInstallations(jsonl);

        // Assert
        games.Should().BeEmpty();
    }

    [Fact]
    public void I_get_an_installation_in_the_games_category()
    {
        // Arrange
        var jsonl = """
            {"AppCategories":["public","games"],"InstallLocation":"D:\\Epic Games\\Hades","LaunchExecutable":"Hades.exe"}
            """;

        // Act
        var games = GameLibraries.ParseEpicInstallations(jsonl);

        // Assert
        games
            .Should()
            .Equal(new EpicGame(@"D:\Epic Games\Hades", @"D:\Epic Games\Hades\Hades.exe"));
    }

    [Fact]
    public void I_do_not_get_an_installation_whose_lowercase_categories_leave_out_games()
    {
        // Arrange
        var jsonl = """
            {"categories":["games"],"InstallLocation":"D:\\Epic Games\\Hades","LaunchExecutable":"Hades.exe"}
            """;

        // Act
        var games = GameLibraries.ParseEpicInstallations(jsonl);

        // Assert
        games
            .Should()
            .Equal(new EpicGame(@"D:\Epic Games\Hades", @"D:\Epic Games\Hades\Hades.exe"));
    }

    [Fact]
    public void I_get_the_valid_lines_of_a_file_with_malformed_ones()
    {
        // Arrange
        var jsonl = """
            {
            not json
            []
            "string"
            {"AppCategories":["games"]}
            {"AppCategories":["games"],"InstallLocation":"Hades"}
            {"InstallLocation":"D:\\Epic Games\\Hades","LaunchExecutable":"Hades.exe"}
            """;

        // Act
        var games = GameLibraries.ParseEpicInstallations(jsonl);

        // Assert
        games
            .Should()
            .Equal(new EpicGame(@"D:\Epic Games\Hades", @"D:\Epic Games\Hades\Hades.exe"));
    }

    [Fact]
    public void I_can_get_games_from_a_file_with_Windows_line_endings_and_blank_lines()
    {
        // Arrange
        var jsonl =
            "\r\n"
            + """{"InstallLocation":"D:\\Epic Games\\Hades","LaunchExecutable":"Hades.exe"}"""
            + "\r\n\r\n   \r\n"
            + """{"InstallLocation":"D:\\Epic Games\\Celeste","LaunchExecutable":"Celeste.exe"}"""
            + "\r\n";

        // Act
        var games = GameLibraries.ParseEpicInstallations(jsonl);

        // Assert
        games
            .Should()
            .Equal(
                new EpicGame(@"D:\Epic Games\Hades", @"D:\Epic Games\Hades\Hades.exe"),
                new EpicGame(@"D:\Epic Games\Celeste", @"D:\Epic Games\Celeste\Celeste.exe")
            );
    }

    [Fact]
    public void I_get_each_install_location_once()
    {
        // Arrange
        var jsonl = """
            {"InstallLocation":"D:\\Epic Games\\Hades","LaunchExecutable":"Hades.exe"}
            {"InstallLocation":"d:/epic games/hades","LaunchExecutable":"Hades.exe"}
            """;

        // Act
        var games = GameLibraries.ParseEpicInstallations(jsonl);

        // Assert
        games.Should().HaveCount(1);
    }

    [Fact]
    public void I_get_nothing_from_a_missing_or_blank_file()
    {
        // Arrange & Act
        var gamesNull = GameLibraries.ParseEpicInstallations(null);
        var gamesEmpty = GameLibraries.ParseEpicInstallations("");
        var gamesWhitespace = GameLibraries.ParseEpicInstallations("   ");

        // Assert
        gamesNull.Should().BeEmpty();
        gamesEmpty.Should().BeEmpty();
        gamesWhitespace.Should().BeEmpty();
    }
}
