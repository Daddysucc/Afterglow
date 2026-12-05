using System;
using System.Collections.Generic;
using System.Linq;
using Afterglow.Core;
using AwesomeAssertions;
using Xunit;

namespace Afterglow.Core.Tests;

public class RecentGameDetectionsSpecs
{
    private static readonly DateTimeOffset Start = new(2026, 12, 5, 20, 0, 0, TimeSpan.Zero);

    private static GameDetection Detection(string exe, string? path = null, int minute = 0) =>
        new("Title " + exe, exe, path, GameMatchKind.KnownGame, "Steam", Start.AddMinutes(minute));

    [Fact]
    public void I_get_games_told_apart_by_path_or_by_file_name_when_it_is_hidden()
    {
        // Arrange & Act
        var withPath = Detection("game.exe", @"C:\Games\game.exe");
        var withoutPath = Detection("game.exe");

        // Assert
        withPath.Key.Should().Be(@"C:\Games\game.exe");
        withoutPath.Key.Should().Be("game.exe");
    }

    [Fact]
    public void I_get_the_newest_game_first()
    {
        // Arrange
        var recent = new RecentGameDetections(10);
        recent.Record(Detection("a", minute: 0));
        recent.Record(Detection("b", minute: 1));
        recent.Record(Detection("c", minute: 2));

        // Act & Assert
        var items = recent.Items;
        items[0].ExeFileName.Should().Be("c");
        items[1].ExeFileName.Should().Be("b");
        items[2].ExeFileName.Should().Be("a");
    }

    [Fact]
    public void I_get_a_game_detected_again_moved_to_the_top_once()
    {
        // Arrange
        var recent = new RecentGameDetections(10);
        recent.Record(Detection("game.exe", @"C:\Games\game.exe", minute: 0));

        // Act
        recent.Record(Detection("game.exe", @"c:\games\game.exe", minute: 5));

        // Assert
        recent.Items.Should().HaveCount(1);
        recent.Items[0].ExecutableFilePath.Should().Be(@"c:\games\game.exe");
        recent.Items[0].LastSeen.Should().Be(Start.AddMinutes(5));
    }

    [Fact]
    public void I_get_a_game_with_a_hidden_path_kept_apart_from_one_with_a_path()
    {
        // Arrange
        var recent = new RecentGameDetections(10);
        recent.Record(Detection("game.exe", minute: 0));
        recent.Record(Detection("game.exe", @"C:\Games\game.exe", minute: 1));

        // Act & Assert
        recent.Items.Should().HaveCount(2);
        recent.Items[0].ExecutableFilePath.Should().Be(@"C:\Games\game.exe");
        recent.Items[1].ExecutableFilePath.Should().BeNull();
    }

    [Fact]
    public void I_get_up_to_ten_games_by_default()
    {
        // Arrange & Assert
        var recent = new RecentGameDetections();
        recent.Capacity.Should().Be(10);
    }

    [Fact]
    public void I_get_the_oldest_games_dropped_beyond_ten()
    {
        // Arrange
        var recent = new RecentGameDetections(10);
        for (int i = 0; i < 12; i++)
            recent.Record(Detection($"game{i}.exe", minute: i));

        // Act & Assert
        recent.Items.Should().HaveCount(10);
        recent.Items[0].ExeFileName.Should().Be("game11.exe");
        recent.Items[9].ExeFileName.Should().Be("game2.exe");
    }

    [Fact]
    public void I_can_keep_fewer_games()
    {
        // Arrange
        var recent = new RecentGameDetections(3);
        for (int i = 0; i < 5; i++)
            recent.Record(Detection($"game{i}.exe", minute: i));

        // Act & Assert
        recent.Items.Should().HaveCount(3);
        recent.Items[0].ExeFileName.Should().Be("game4.exe");
        recent.Items[2].ExeFileName.Should().Be("game2.exe");
    }

    [Fact]
    public void I_get_at_least_one_game_kept()
    {
        // Arrange
        var recent = new RecentGameDetections(0);
        recent.Record(Detection("a.exe", minute: 0));
        recent.Record(Detection("b.exe", minute: 1));

        // Act & Assert
        recent.Capacity.Should().Be(1);
        recent.Items.Should().HaveCount(1);
        recent.Items[0].ExeFileName.Should().Be("b.exe");
    }

    [Fact]
    public void I_do_not_get_another_game_dropped_when_the_oldest_is_detected_again()
    {
        // Arrange
        var recent = new RecentGameDetections(3);
        recent.Record(Detection("a.exe", minute: 0));
        recent.Record(Detection("b.exe", minute: 1));
        recent.Record(Detection("c.exe", minute: 2));

        // Act
        recent.Record(Detection("a.exe", minute: 3));

        // Assert
        recent.Items.Should().HaveCount(3);
        recent.Items[0].ExeFileName.Should().Be("a.exe");
        recent.Items[1].ExeFileName.Should().Be("c.exe");
        recent.Items[2].ExeFileName.Should().Be("b.exe");
    }

    [Fact]
    public void I_can_update_when_a_game_was_last_seen_without_moving_it()
    {
        // Arrange
        var recent = new RecentGameDetections(10);
        recent.Record(Detection("a.exe", minute: 0));
        recent.Record(Detection("b.exe", minute: 1));

        // Act
        recent.Touch("a.exe", Start.AddMinutes(10));

        // Assert
        recent.Items[0].ExeFileName.Should().Be("b.exe");
        recent.Items[1].ExeFileName.Should().Be("a.exe");
        recent.Items[1].LastSeen.Should().Be(Start.AddMinutes(10));
    }

    [Fact]
    public void I_do_not_get_when_a_game_was_last_seen_moved_back()
    {
        // Arrange
        var recent = new RecentGameDetections(10);
        recent.Record(Detection("a.exe", minute: 5));

        // Act
        recent.Touch("a.exe", Start.AddMinutes(1));

        // Assert
        recent.Items[0].LastSeen.Should().Be(Start.AddMinutes(5));
    }

    [Fact]
    public void I_do_not_get_anything_changed_by_updating_an_unknown_game()
    {
        // Arrange
        var recent = new RecentGameDetections(10);
        recent.Record(Detection("a.exe", minute: 0));

        // Act
        recent.Touch("unknown.exe", Start.AddMinutes(10));

        // Assert
        recent.Items.Should().HaveCount(1);
        recent.Items[0].ExeFileName.Should().Be("a.exe");
    }

    [Fact]
    public void I_can_remove_a_game()
    {
        // Arrange
        var recent = new RecentGameDetections(10);
        recent.Record(Detection("a.exe", minute: 0));
        recent.Record(Detection("b.exe", minute: 1));

        // Act
        var result = recent.Remove("a.exe");

        // Assert
        result.Should().BeTrue();
        recent.Items.Should().HaveCount(1);
        recent.Items[0].ExeFileName.Should().Be("b.exe");
    }

    [Fact]
    public void I_can_remove_a_game_ignoring_case()
    {
        // Arrange
        var recent = new RecentGameDetections(10);
        recent.Record(Detection("a.exe", minute: 0));

        // Act
        var result = recent.Remove("A.EXE");

        // Assert
        result.Should().BeTrue();
        recent.Items.Should().BeEmpty();
    }

    [Fact]
    public void I_cannot_remove_an_unknown_game()
    {
        // Arrange
        var recent = new RecentGameDetections(10);

        // Act
        var result = recent.Remove("unknown.exe");

        // Assert
        result.Should().BeFalse();
    }

    [Fact]
    public void I_get_notified_when_games_are_added_or_removed_but_not_when_only_a_time_changes()
    {
        // Arrange
        var recent = new RecentGameDetections(10);
        var raised = 0;
        recent.Changed += (sender, args) => raised++;

        // Act
        recent.Record(Detection("a.exe", minute: 0)); // 1
        recent.Touch("a.exe", Start.AddMinutes(10)); // still 1
        recent.Remove("unknown.exe"); // still 1
        recent.Remove("a.exe"); // 2

        // Assert
        raised.Should().Be(2);
    }

    [Fact]
    public void I_get_a_snapshot_of_the_games_that_later_detections_do_not_change()
    {
        // Arrange
        var recent = new RecentGameDetections(10);
        recent.Record(Detection("a.exe", minute: 0));

        // Act
        var items = recent.Items;
        recent.Record(Detection("b.exe", minute: 1));

        // Assert
        items.Should().HaveCount(1);
        items[0].ExeFileName.Should().Be("a.exe");
    }

    // ---- Games hidden for now ----

    [Fact]
    public void I_get_a_hidden_game_left_out_and_shown_again_in_its_place()
    {
        // Arrange
        var hidden = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        var recent = new RecentGameDetections(10, d => hidden.Contains(d.ExeFileName));
        recent.Record(Detection("a"));
        recent.Record(Detection("b"));
        recent.Record(Detection("c"));

        // Act
        hidden.Add("B");
        var whileHidden = recent.Items.Select(i => i.ExeFileName).ToArray();
        hidden.Clear();
        var afterwards = recent.Items.Select(i => i.ExeFileName).ToArray();

        // Assert
        whileHidden.Should().Equal("c", "a");
        afterwards.Should().Equal("c", "b", "a");
    }

    [Fact]
    public void I_get_only_the_games_that_show_counted_towards_the_capacity()
    {
        // Arrange
        var hidden = new HashSet<string>();
        var recent = new RecentGameDetections(3, d => hidden.Contains(d.ExeFileName));
        recent.Record(Detection("a"));
        recent.Record(Detection("b"));
        recent.Record(Detection("c"));
        hidden.Add("b");

        // Act
        recent.Record(Detection("d"));

        // Assert
        recent.Items.Select(i => i.ExeFileName).Should().Equal("d", "c", "a");
    }

    [Fact]
    public void I_get_no_more_games_than_the_capacity_when_a_hidden_one_shows_again()
    {
        // Arrange
        var hidden = new HashSet<string>();
        var recent = new RecentGameDetections(3, d => hidden.Contains(d.ExeFileName));
        recent.Record(Detection("a"));
        recent.Record(Detection("b"));
        recent.Record(Detection("c"));
        hidden.Add("b");
        recent.Record(Detection("d"));

        // Act
        hidden.Clear();

        // Assert (b is newer than a, so a makes room)
        recent.Items.Select(i => i.ExeFileName).Should().Equal("d", "c", "b");
    }

    [Fact]
    public void I_get_hidden_games_dropped_once_they_are_older_than_every_game_kept()
    {
        // Arrange
        var hidden = new HashSet<string> { "a" };
        var recent = new RecentGameDetections(2, d => hidden.Contains(d.ExeFileName));
        recent.Record(Detection("a"));

        // Act
        recent.Record(Detection("b"));
        recent.Record(Detection("c"));
        hidden.Clear();

        // Assert
        recent.Items.Select(i => i.ExeFileName).Should().Equal("c", "b");
    }

    [Fact]
    public void I_get_no_more_games_kept_than_the_maximum_however_many_are_hidden()
    {
        // Arrange (five games that show, then many said not to be games)
        var recent = new RecentGameDetections(
            10,
            d => d.ExeFileName.StartsWith("hidden", StringComparison.Ordinal)
        );
        for (var i = 0; i < 5; i++)
            recent.Record(Detection($"shown{i}.exe"));

        // Act
        for (var i = 0; i < 100; i++)
            recent.Record(Detection($"hidden{i}.exe"));

        // Assert (the oldest hidden ones made room, and every game that shows was kept)
        recent.EntryCount.Should().Be(RecentGameDetections.MaxEntries);
        recent.Items.Select(i => i.ExeFileName).Should().HaveCount(5);
    }

    [Fact]
    public void I_get_a_game_s_title_kept_when_it_is_detected_again_while_its_window_has_none()
    {
        // Arrange
        var recent = new RecentGameDetections();
        recent.Record(Detection("hades.exe") with { Title = "Hades II" });

        // Act
        var kept = recent.Record(Detection("hades.exe") with { Title = null });

        // Assert
        kept.Title.Should().Be("Hades II");
        recent.Items.Single().Title.Should().Be("Hades II");
    }

    [Fact]
    public void I_get_a_game_s_new_title_when_it_is_detected_again_with_one()
    {
        // Arrange
        var recent = new RecentGameDetections();
        recent.Record(Detection("hades.exe") with { Title = "Loading" });

        // Act
        var kept = recent.Record(Detection("hades.exe") with { Title = "Hades II" });

        // Assert
        kept.Title.Should().Be("Hades II");
    }

    // ---- Matching what was said not to be a game ----

    private const string ValorantPath = @"D:\Riot Games\VALORANT\live\VALORANT-Win64-Shipping.exe";

    [Fact]
    public void I_get_both_entries_of_a_game_seen_with_and_without_its_path_hidden_by_its_name()
    {
        // Arrange (seen once with its path, once with the path hidden)
        var list = NonGameList.Create(["valorant-win64-shipping.EXE"]);
        var recent = new RecentGameDetections(10, list.Contains);
        recent.Record(Detection("VALORANT-Win64-Shipping.exe", ValorantPath));
        recent.Record(Detection("VALORANT-Win64-Shipping.exe"));
        recent.Record(Detection("hades.exe", @"D:\Games\hades.exe"));

        // Act & assert
        recent.Items.Select(i => i.ExeFileName).Should().Equal("hades.exe");
    }

    [Fact]
    public void I_get_both_entries_of_a_game_seen_with_and_without_its_path_hidden_by_its_path()
    {
        // Arrange
        var list = NonGameList.Create([ValorantPath.Replace('\\', '/').ToLowerInvariant()]);
        var recent = new RecentGameDetections(10, list.Contains);
        recent.Record(Detection("VALORANT-Win64-Shipping.exe", ValorantPath));
        recent.Record(Detection("VALORANT-Win64-Shipping.exe"));

        // Act & assert
        recent.Items.Should().BeEmpty();
    }

    [Fact]
    public void I_do_not_get_a_game_with_the_same_file_name_elsewhere_hidden_by_another_s_path()
    {
        // Arrange (e.g. two RPG Maker games, both Game.exe)
        var list = NonGameList.Create([@"D:\Games\One\Game.exe"]);

        // Act & assert
        list.Contains(@"D:\Games\One\Game.exe", "Game.exe").Should().BeTrue();
        list.Contains(@"D:\Games\Two\Game.exe", "Game.exe").Should().BeFalse();
        list.Contains(null, "Game.exe").Should().BeTrue();
    }

    [Fact]
    public void I_get_the_same_matcher_for_the_same_list_of_non_games()
    {
        // Arrange
        IReadOnlyList<string> nonGames = ["game.exe"];

        // Act & assert
        NonGameList.Of(nonGames).Should().BeSameAs(NonGameList.Of(nonGames));
        NonGameList.Of(null).Contains(null, "game.exe").Should().BeFalse();
    }
}
