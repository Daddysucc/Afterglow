using System.Collections.Generic;
using Afterglow.Core;
using AwesomeAssertions;
using Xunit;

namespace Afterglow.Core.Tests;

public class GameLibrarySpecs
{
    [Fact]
    public void I_get_null_from_null_input()
    {
        // Arrange
        string? path = null;

        // Act
        var result = GamePaths.Normalize(path);

        // Assert
        result.Should().BeNull();
    }

    [Fact]
    public void I_get_null_from_blank_string()
    {
        // Arrange
        var path = "";

        // Act
        var result = GamePaths.Normalize(path);

        // Assert
        result.Should().BeNull();
    }

    [Fact]
    public void I_get_null_from_whitespace_only_string()
    {
        // Arrange
        var path = "   ";

        // Act
        var result = GamePaths.Normalize(path);

        // Assert
        result.Should().BeNull();
    }

    [Fact]
    public void I_can_normalize_forward_slashes_and_collapse_repeated_slashes()
    {
        // Arrange
        var path = "C:/Games//Foo/";

        // Act
        var result = GamePaths.Normalize(path);

        // Assert
        result.Should().Be(@"C:\Games\Foo");
    }

    [Fact]
    public void I_can_normalize_surrounded_quotes()
    {
        // Arrange
        var path = "\"C:\\Games\\Foo\\\"";

        // Act
        var result = GamePaths.Normalize(path);

        // Assert
        result.Should().Be(@"C:\Games\Foo");
    }

    [Fact]
    public void I_can_normalize_long_path_prefix()
    {
        // Arrange
        var path = @"\\?\C:\Games\x.exe";

        // Act
        var result = GamePaths.Normalize(path);

        // Assert
        result.Should().Be(@"C:\Games\x.exe");
    }

    [Fact]
    public void I_keep_the_leading_double_backslash_on_network_paths()
    {
        // Arrange
        var path = @"\\server\share\x.exe";

        // Act
        var result = GamePaths.Normalize(path);

        // Assert
        result.Should().Be(@"\\server\share\x.exe");
    }

    [Fact]
    public void I_can_normalize_a_drive_root_to_just_the_drive_letter()
    {
        // Arrange
        var path = @"C:\";

        // Act
        var result = GamePaths.Normalize(path);

        // Assert
        result.Should().Be("C:");
    }

    [Fact]
    public void I_keep_case_unchanged_after_normalization()
    {
        // Arrange
        var path = @"c:\Games\Foo";

        // Act
        var result = GamePaths.Normalize(path);

        // Assert
        result.Should().Be(@"c:\Games\Foo");
    }

    [Theory]
    [InlineData(@"C:\Games\Foo\x.exe", @"c:/games/", true)]
    [InlineData(@"C:\Games\Foo\Bar\x.exe", @"C:\Games", true)]
    [InlineData(@"C:\Games2\x.exe", @"C:\Games", false)]
    [InlineData(@"C:\Games\", @"C:\Games", false)]
    [InlineData(null, @"C:\Games", false)]
    [InlineData(@"C:\Games\x.exe", null, false)]
    [InlineData(@"C:\x.exe", @"C:\", true)]
    public void I_can_check_if_a_path_is_in_a_folder(string? path, string? folder, bool expected)
    {
        // Arrange & Act
        var result = GamePaths.IsInFolder(path, folder);

        // Assert
        result.Should().Be(expected);
    }

    [Fact]
    public void I_can_get_the_file_name_from_a_full_path()
    {
        // Arrange
        var path = @"C:\Games\x.exe";

        // Act
        var result = GamePaths.GetFileName(path);

        // Assert
        result.Should().Be("x.exe");
    }

    [Fact]
    public void I_can_get_the_file_name_from_a_bare_name()
    {
        // Arrange
        var path = "x.exe";

        // Act
        var result = GamePaths.GetFileName(path);

        // Assert
        result.Should().Be("x.exe");
    }

    [Theory]
    [InlineData((string?)null)]
    [InlineData("")]
    [InlineData("   ")]
    public void I_get_null_from_null_or_blank_input(string? path)
    {
        // Arrange & Act
        var result = GamePaths.GetFileName(path);

        // Assert
        result.Should().BeNull();
    }

    [Fact]
    public void I_can_get_Steam_library_folders_from_the_current_format()
    {
        // Arrange
        var vdf = """
            "libraryfolders"
            {
                "0"
                {
                    "path" "C:\\Program Files (x86)\\Steam"
                    "apps"
                    {
                        "228980" "123"
                    }
                }
                "1"
                {
                    "path" "D:\\SteamLibrary"
                }
            }
            """;

        // Act
        var result = GameLibraries.ParseSteamLibraryFolders(vdf);

        // Assert
        result
            .Should()
            .Equal(
                @"C:\Program Files (x86)\Steam\steamapps\common",
                @"D:\SteamLibrary\steamapps\common"
            );
    }

    [Fact]
    public void I_can_get_Steam_library_folders_with_a_different_case_for_the_key()
    {
        // Arrange
        var vdf = """
            "LibraryFolders"
            {
                "0"
                {
                    "path" "C:\\Steam"
                }
            }
            """;

        // Act
        var result = GameLibraries.ParseSteamLibraryFolders(vdf);

        // Assert
        result.Should().Equal(@"C:\Steam\steamapps\common");
    }

    [Fact]
    public void I_can_get_Steam_library_folders_from_the_old_format()
    {
        // Arrange
        var vdf = """
            "LibraryFolders"
            {
                "TimeNextStatsReport" "123"
                "ContentStatsID" "-1"
                "1" "D:\\SteamLibrary"
            }
            """;

        // Act
        var result = GameLibraries.ParseSteamLibraryFolders(vdf);

        // Assert
        result.Should().Equal(@"D:\SteamLibrary\steamapps\common");
    }

    [Fact]
    public void I_ignore_comments_in_Steam_library_files()
    {
        // Arrange
        var vdf = """
            // This is a comment
            "libraryfolders"
            {
                "0"
                {
                    "path" "C:\\Steam"
                }
            }
            """;

        // Act
        var result = GameLibraries.ParseSteamLibraryFolders(vdf);

        // Assert
        result.Should().Equal(@"C:\Steam\steamapps\common");
    }

    [Fact]
    public void I_return_only_distinct_libraries()
    {
        // Arrange
        var vdf = """
            "libraryfolders"
            {
                "0"
                {
                    "path" "C:\\Steam"
                }
                "1"
                {
                    "path" "c:\\steam"
                }
            }
            """;

        // Act
        var result = GameLibraries.ParseSteamLibraryFolders(vdf);

        // Assert
        result.Should().HaveCount(1);
        result.Should().Equal(@"C:\Steam\steamapps\common");
    }

    [Theory]
    [InlineData((string?)null)]
    [InlineData("")]
    [InlineData("{")]
    [InlineData("\"path\" \"C:\\Steam\"")]
    [InlineData(
        """
            "libraryfolders"
            {
                "0"
                {
                    "path" "C:\\Steam"
            """
    )]
    [InlineData(
        """
            "libraryfolders"
            {
                "0"
                {
                    "path" "C:\\Steam
                }
            }
            """
    )]
    [InlineData(
        """
            "otherkey"
            {
                "0" "value"
            }
            """
    )]
    public void I_get_nothing_from_malformed_or_empty_Steam_library_files(string? vdf)
    {
        // Arrange & Act
        var result = GameLibraries.ParseSteamLibraryFolders(vdf);

        // Assert
        result.Should().BeEmpty();
    }

    [Fact]
    public void I_can_parse_an_Epic_manifest_with_a_relative_launch_executable()
    {
        // Arrange
        var json = """
            {
                "InstallLocation": "D:\\Epic Games\\Hades",
                "LaunchExecutable": "Hades.exe",
                "AppCategories": ["public", "games", "applications"]
            }
            """;

        // Act
        var result = GameLibraries.ParseEpicManifest(json);

        // Assert
        result.Should().NotBeNull();
        result!.Value.InstallLocation.Should().Be(@"D:\Epic Games\Hades");
        result!.Value.LaunchExecutableFilePath.Should().Be(@"D:\Epic Games\Hades\Hades.exe");
    }

    [Fact]
    public void I_can_parse_a_nested_relative_launch_executable_with_forward_slashes()
    {
        // Arrange
        var json = """
            {
                "InstallLocation": "D:\\Epic Games\\Game",
                "LaunchExecutable": "Binaries/Win64/Game.exe",
                "AppCategories": ["games"]
            }
            """;

        // Act
        var result = GameLibraries.ParseEpicManifest(json);

        // Assert
        result.Should().NotBeNull();
        result!.Value.InstallLocation.Should().Be(@"D:\Epic Games\Game");
        result!
            .Value.LaunchExecutableFilePath.Should()
            .Be(@"D:\Epic Games\Game\Binaries\Win64\Game.exe");
    }

    [Fact]
    public void I_return_null_launch_executable_file_path_when_not_provided()
    {
        // Arrange
        var json = """
            {
                "InstallLocation": "D:\\Epic Games\\Game",
                "AppCategories": ["games"]
            }
            """;

        // Act
        var result = GameLibraries.ParseEpicManifest(json);

        // Assert
        result.Should().NotBeNull();
        result!.Value.LaunchExecutableFilePath.Should().BeNull();
    }

    [Fact]
    public void I_return_null_for_manifests_without_games_in_app_categories()
    {
        // Arrange
        var json = """
            {
                "InstallLocation": "D:\\Epic Games\\Unreal",
                "AppCategories": ["public", "engines"]
            }
            """;

        // Act
        var result = GameLibraries.ParseEpicManifest(json);

        // Assert
        result.Should().BeNull();
    }

    [Fact]
    public void I_can_parse_a_manifest_with_no_app_categories()
    {
        // Arrange
        var json = """
            {
                "InstallLocation": "D:\\Epic Games\\Game"
            }
            """;

        // Act
        var result = GameLibraries.ParseEpicManifest(json);

        // Assert
        result.Should().NotBeNull();
        result!.Value.InstallLocation.Should().Be(@"D:\Epic Games\Game");
    }

    [Theory]
    [InlineData((string?)null)]
    [InlineData("")]
    [InlineData("{")]
    [InlineData(
        """
            {
                "LaunchExecutable": "Game.exe",
                "AppCategories": ["games"]
            }
            """
    )]
    [InlineData(
        """
            {
                "InstallLocation": "Hades",
                "AppCategories": ["games"]
            }
            """
    )]
    [InlineData("not json")]
    [InlineData("[]")]
    public void I_return_null_for_invalid_or_missing_Epic_manifests(string? json)
    {
        // Arrange & Act
        var result = GameLibraries.ParseEpicManifest(json);

        // Assert
        result.Should().BeNull();
    }

    [Fact]
    public void I_accept_trailing_commas_in_Epic_manifests()
    {
        // Arrange
        var json = """
            {
                "InstallLocation": "D:\\Epic Games\\Game",
                "AppCategories": ["games"],
            }
            """;

        // Act
        var result = GameLibraries.ParseEpicManifest(json);

        // Assert
        result.Should().NotBeNull();
    }

    [Fact]
    public void I_can_parse_Riot_client_installs()
    {
        // Arrange
        var json = """
            {
                "associated_client": {
                    "C:/Riot Games/League of Legends/": "C:/Riot Games/Riot Client/RiotClientServices.exe",
                    "C:/Riot Games/VALORANT/live/": "C:/Riot Games/Riot Client/RiotClientServices.exe"
                },
                "rc_default": "C:/Riot Games/Riot Client/RiotClientServices.exe"
            }
            """;

        // Act
        var result = GameLibraries.ParseRiotClientInstalls(json);

        // Assert
        result.Should().Equal(@"C:\Riot Games\League of Legends", @"C:\Riot Games\VALORANT\live");
    }

    [Theory]
    [InlineData((string?)null)]
    [InlineData("")]
    [InlineData("{")]
    [InlineData("not json")]
    [InlineData(
        """
            {
                "other_key": {}
            }
            """
    )]
    [InlineData(
        """
            {
                "associated_client": "not an object"
            }
            """
    )]
    public void I_return_empty_for_invalid_Riot_client_installs(string? json)
    {
        // Arrange & Act
        var result = GameLibraries.ParseRiotClientInstalls(json);

        // Assert
        result.Should().BeEmpty();
    }

    [Fact]
    public void I_can_get_fallback_folders_from_drive_roots()
    {
        // Arrange
        var driveRoots = new[] { @"C:\", @"D:/" };

        // Act
        var result = GameLibraries.GetFallbackFolders(driveRoots);

        // Assert
        result.Should().Equal(@"C:\XboxGames", @"D:\XboxGames");
    }

    [Fact]
    public void I_return_empty_for_null_drive_roots()
    {
        // Arrange
        IEnumerable<string?>? driveRoots = null;

        // Act
        var result = GameLibraries.GetFallbackFolders(driveRoots);

        // Assert
        result.Should().BeEmpty();
    }

    [Fact]
    public void I_skip_blank_drive_roots_and_remove_duplicates()
    {
        // Arrange
        var driveRoots = new[] { @"C:\", "", null, @"C:/" };

        // Act
        var result = GameLibraries.GetFallbackFolders(driveRoots);

        // Assert
        result.Should().HaveCount(1);
        result.Should().Equal(@"C:\XboxGames");
    }
}
