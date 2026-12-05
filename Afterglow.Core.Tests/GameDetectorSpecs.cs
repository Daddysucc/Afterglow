using System;
using System.Collections.Generic;
using System.Linq;
using Afterglow.Core;
using AwesomeAssertions;
using Xunit;

namespace Afterglow.Core.Tests;

public class GameDetectorSpecs
{
    private const string Left = @"\\.\DISPLAY1";
    private const string Right = @"\\.\DISPLAY2";

    private const string HadesPath = @"D:\Games\Hades\Hades.exe";
    private const string CelestePath = @"D:\SteamLibrary\steamapps\common\Celeste\Celeste.exe";
    private const string NotepadPath = @"C:\Windows\notepad.exe";

    private const int HadesId = 100;
    private const int CelesteId = 200;
    private const int NotepadId = 300;
    private const int SteamId = 400;

    private static readonly DateTimeOffset Start = new(2026, 12, 5, 20, 0, 0, TimeSpan.Zero);

    private static GameRules Rules(params string[] nonGames) =>
        GameRules.Create(
            [new(HadesPath, "Game Bar")],
            [new(@"D:\SteamLibrary\steamapps\common", "Steam")],
            nonGames
        );

    private sealed class FakeWindow(nint handle, int processId, string? monitor = Left)
        : IScreenWindow
    {
        public nint Handle { get; } = handle;

        public int ProcessId { get; set; } = processId;

        public int ThreadId { get; set; } = processId + 1;

        // The app's process, if it differs from the owner's (a Microsoft Store app's frame)
        public Func<int?>? ResolveAppProcessId { get; set; }

        public string? Title { get; set; } = $"Window {handle}";

        public string? Monitor { get; set; } = monitor;

        public bool IsShownValue { get; set; } = true;

        // Where it's drawn: the whole of its display, unless said otherwise
        public ScreenRect? Bounds { get; set; }

        public CoverStyle Style { get; set; }

        // The display it's on: the left or the right one, unless said otherwise
        public ScreenRect? MonitorBounds { get; set; }

        public bool IsShellValue { get; set; }

        public int BoundsRequests { get; private set; }

        public int? TryResolveAppProcessId() =>
            ResolveAppProcessId is not null ? ResolveAppProcessId() : ProcessId;

        public string? TryGetTitle() => Title;

        public string? TryGetMonitor() => Monitor;

        public bool IsShown() => IsShownValue;

        public ScreenRect? TryGetBounds()
        {
            BoundsRequests++;
            return Bounds ?? (Monitor == Right ? RightScreen : LeftScreen);
        }

        public ScreenRect? TryGetMonitorBounds() =>
            MonitorBounds ?? (Monitor == Right ? RightScreen : LeftScreen);

        public CoverStyle GetCoverStyle() => Style;

        public int IsShellRequests { get; private set; }

        public bool IsShellWindow()
        {
            IsShellRequests++;
            return IsShellValue;
        }
    }

    // Two 1920×1080 displays side by side, with a 48-pixel taskbar along the bottom
    private static readonly ScreenRect LeftScreen = new(0, 0, 1920, 1080);
    private static readonly ScreenRect RightScreen = new(1920, 0, 3840, 1080);
    private static readonly ScreenRect LeftWorkArea = new(0, 0, 1920, 1032);

    private sealed class FakeEnvironment : IGameEnvironment
    {
        public FakeWindow? Foreground { get; set; }

        public List<FakeWindow> Windows { get; } = [];

        public Dictionary<int, ProcessDetails> Processes { get; } =
            new()
            {
                [HadesId] = new(null, HadesPath, Start),
                [CelesteId] = new(null, CelestePath, Start),
                [NotepadId] = new(null, NotepadPath, Start),
            };

        public Dictionary<int, ProcessEntry> Tree { get; } = [];

        public int DetailsRequests { get; private set; }

        public int TreeRequests { get; private set; }

        public IScreenWindow? TryGetForegroundWindow() => Foreground;

        public IEnumerable<IScreenWindow> GetVisibleWindows() => Windows;

        public ProcessDetails GetProcessDetails(int processId)
        {
            DetailsRequests++;
            return Processes.TryGetValue(processId, out var details) ? details : default;
        }

        // Start times of the processes that allow them to be known
        public Dictionary<int, DateTimeOffset> StartTimes { get; } = [];

        public List<int> StartTimeRequests { get; } = [];

        public IReadOnlyDictionary<int, ProcessEntry>? TryListProcesses()
        {
            TreeRequests++;
            return new Dictionary<int, ProcessEntry>(Tree);
        }

        public DateTimeOffset? TryGetStartTime(int processId)
        {
            StartTimeRequests.Add(processId);
            return StartTimes.TryGetValue(processId, out var time) ? time : null;
        }
    }

    private static (GameDetector Detector, FakeEnvironment Environment) Create()
    {
        var environment = new FakeEnvironment();
        return (new GameDetector(environment, new RecentGameDetections()), environment);
    }

    // ---- Microsoft Store apps ----

    [Fact]
    public void I_can_find_the_app_behind_a_Microsoft_Store_frame()
    {
        // Act
        var processId = UwpWindows.ResolveAppProcessId(
            10,
            [("ApplicationFrameTitleBarWindow", 10), ("Windows.UI.Core.CoreWindow", 42)]
        );

        // Assert
        processId.Should().Be(42);
    }

    [Fact]
    public void I_cannot_find_the_app_behind_a_frame_whose_app_window_is_missing()
    {
        // Act & assert
        UwpWindows.ResolveAppProcessId(10, []).Should().BeNull();
        UwpWindows.ResolveAppProcessId(10, null).Should().BeNull();
        UwpWindows
            .ResolveAppProcessId(10, [("ApplicationFrameTitleBarWindow", 10)])
            .Should()
            .BeNull();
    }

    [Fact]
    public void I_cannot_find_the_app_behind_a_frame_whose_app_window_is_closing()
    {
        // Act & assert (a window being destroyed no longer reports its process)
        UwpWindows.ResolveAppProcessId(10, [("Windows.UI.Core.CoreWindow", 0)]).Should().BeNull();
    }

    [Fact]
    public void I_cannot_get_the_frame_host_itself_as_the_app_behind_a_frame()
    {
        // Act & assert
        UwpWindows.ResolveAppProcessId(10, [("Windows.UI.Core.CoreWindow", 10)]).Should().BeNull();
    }

    [Fact]
    public void I_cannot_get_another_kind_of_child_window_as_the_app_behind_a_frame()
    {
        // Act & assert
        UwpWindows.ResolveAppProcessId(10, [("Chrome_WidgetWin_1", 42)]).Should().BeNull();
    }

    [Fact]
    public void I_can_find_the_app_behind_a_frame_past_children_that_are_closing()
    {
        // Act
        var processId = UwpWindows.ResolveAppProcessId(
            10,
            [(null, 0), ("windows.ui.core.corewindow", 0), ("Windows.UI.Core.CoreWindow", 42)]
        );

        // Assert
        processId.Should().Be(42);
    }

    [Theory]
    [InlineData("ApplicationFrameWindow", true)]
    [InlineData("applicationframewindow", true)]
    [InlineData("Chrome_WidgetWin_1", false)]
    [InlineData(null, false)]
    public void I_can_tell_a_Microsoft_Store_frame_by_its_class(string? className, bool expected)
    {
        // Act & assert
        UwpWindows.IsFrame(className).Should().Be(expected);
    }

    [Fact]
    public void I_get_a_Microsoft_Store_game_detected_once_its_app_window_appears()
    {
        // Arrange (the frame first shows up before the game's own window is inside it)
        var (detector, environment) = Create();
        int? appProcessId = null;
        environment.Foreground = new FakeWindow(1, 10) { ResolveAppProcessId = () => appProcessId };

        // Act
        var before = detector.Update(Rules(), false, Start);
        appProcessId = HadesId;
        var after = detector.Update(Rules(), false, Start.AddSeconds(1));

        // Assert
        before.IsMatched.Should().BeFalse();
        after.IsMatched.Should().BeTrue();
        after.Games.Single().ExecutableFilePath.Should().Be(HadesPath);
    }

    // ---- Process identity ----

    [Fact]
    public void I_can_tell_the_same_process_by_its_start_time()
    {
        // Arrange
        var first = new ProcessDetails(null, HadesPath, Start);

        // Act & assert
        first.IsSameProcessAs(new ProcessDetails("hades.exe", null, Start)).Should().BeTrue();
        first.IsSameProcessAs(first with { StartTime = Start.AddSeconds(1) }).Should().BeFalse();
    }

    [Fact]
    public void I_can_tell_the_same_process_by_its_file_name_when_a_start_time_is_unknown()
    {
        // Arrange
        var hidden = new ProcessDetails("Game.exe", null, null);

        // Act & assert
        hidden.IsSameProcessAs(new ProcessDetails("game.exe", null, null)).Should().BeTrue();
        hidden.IsSameProcessAs(new ProcessDetails(null, @"C:\x\GAME.EXE", Start)).Should().BeTrue();
        hidden.IsSameProcessAs(new ProcessDetails("notepad.exe", null, null)).Should().BeFalse();
        hidden.IsSameProcessAs(default).Should().BeFalse();
    }

    [Fact]
    public void I_cannot_tell_processes_apart_with_the_same_start_time_but_different_names()
    {
        // Act & assert
        new ProcessDetails("a.exe", null, Start)
            .IsSameProcessAs(new ProcessDetails("b.exe", null, Start))
            .Should()
            .BeFalse();
    }

    [Fact]
    public void I_get_a_remembered_process_forgotten_when_its_ID_is_reused()
    {
        // Arrange
        var cache = new GameProcessCache();
        var rules = Rules();
        var game = new ProcessDetails(null, HadesPath, Start);
        cache.Set(rules, HadesId, game, new GameMatch(GameMatchKind.KnownGame, "Game Bar"));

        // Act
        var isSameFound = cache.TryGet(rules, HadesId, game, out var match);
        var isReusedFound = cache.TryGet(
            rules,
            HadesId,
            new ProcessDetails(null, NotepadPath, Start.AddMinutes(5)),
            out _
        );

        // Assert
        isSameFound.Should().BeTrue();
        match.Kind.Should().Be(GameMatchKind.KnownGame);
        isReusedFound.Should().BeFalse();
        cache.Count.Should().Be(0);
    }

    [Fact]
    public void I_get_remembered_processes_forgotten_when_the_rules_change()
    {
        // Arrange
        var cache = new GameProcessCache();
        var game = new ProcessDetails(null, HadesPath, Start);
        cache.Set(Rules(), HadesId, game, new GameMatch(GameMatchKind.KnownGame));

        // Act & assert
        cache.TryGet(Rules(), HadesId, game, out _).Should().BeFalse();
        cache.Count.Should().Be(0);
    }

    [Fact]
    public void I_get_a_new_process_judged_afresh_when_it_reuses_a_game_s_ID()
    {
        // Arrange
        var (detector, environment) = Create();
        var rules = Rules();
        environment.Foreground = new FakeWindow(1, HadesId);
        detector.Update(rules, false, Start).IsMatched.Should().BeTrue();

        // Act (Hades exits, and Notepad is given its ID, with a window of its own)
        environment.Processes[HadesId] = new ProcessDetails(null, NotepadPath, Start.AddMinutes(1));
        environment.Foreground = new FakeWindow(2, HadesId);
        var result = detector.Update(rules, false, Start.AddMinutes(1));

        // Assert
        result.IsMatched.Should().BeFalse();
    }

    [Fact]
    public void I_get_a_new_process_judged_afresh_when_it_reuses_an_ID_without_start_times()
    {
        // Arrange (both refuse to be opened, so only their file names are known)
        var (detector, environment) = Create();
        var rules = Rules();
        environment.Processes[HadesId] = new ProcessDetails("Hades.exe", null, null);
        environment.Foreground = new FakeWindow(1, HadesId);
        detector.Update(rules, false, Start).IsMatched.Should().BeTrue();

        // Act
        environment.Processes[HadesId] = new ProcessDetails("notepad.exe", null, null);
        environment.Foreground = new FakeWindow(2, HadesId);
        var result = detector.Update(rules, false, Start.AddMinutes(1));

        // Assert
        result.IsMatched.Should().BeFalse();
    }

    [Fact]
    public void I_get_processes_listed_only_for_a_process_not_seen_before()
    {
        // Arrange (a game told only by the launcher that started it)
        var (detector, environment) = Create();
        var rules = Rules();
        const int gameId = 500;
        environment.Processes[gameId] = new ProcessDetails("VALORANT.exe", null, null);
        environment.Tree[SteamId] = new ProcessEntry(1, "RiotClientServices.exe");
        environment.Tree[gameId] = new ProcessEntry(SteamId, "VALORANT.exe");
        environment.Windows.Add(new FakeWindow(1, gameId, Left));
        environment.Windows.Add(new FakeWindow(2, gameId, Right));

        // Act
        GameDetectionResult result = GameDetectionResult.None;
        for (var i = 0; i < 5; i++)
            result = detector.Update(rules, true, Start.AddSeconds(i));

        // Assert
        result.Monitors.Should().BeEquivalentTo([Left, Right]);
        result.Games.First().Kind.Should().Be(GameMatchKind.Launcher);
        result.Games.First().Detail.Should().Be("RiotClientServices.exe");
        environment.TreeRequests.Should().Be(1);
    }

    [Fact]
    public void I_do_not_get_processes_looked_up_again_for_windows_already_seen()
    {
        // Arrange
        var (detector, environment) = Create();
        var rules = Rules();
        environment.Windows.Add(new FakeWindow(1, HadesId, Left));
        environment.Windows.Add(new FakeWindow(2, NotepadId, Right));

        // Act
        for (var i = 0; i < 10; i++)
            detector.Update(rules, true, Start.AddSeconds(i));

        // Assert
        environment.DetailsRequests.Should().Be(2);
    }

    [Fact]
    public void I_get_a_process_that_cannot_be_looked_up_tried_again_later()
    {
        // Arrange
        var (detector, environment) = Create();
        var rules = Rules();
        environment.Processes.Remove(HadesId);
        environment.Foreground = new FakeWindow(1, HadesId);
        detector.Update(rules, false, Start).IsMatched.Should().BeFalse();

        // Act
        environment.Processes[HadesId] = new ProcessDetails(null, HadesPath, Start);
        var result = detector.Update(rules, false, Start.AddSeconds(1));

        // Assert
        result.IsMatched.Should().BeTrue();
    }

    // ---- Following the focus ----

    [Fact]
    public void I_get_a_game_in_focus_detected_for_every_display()
    {
        // Arrange
        var (detector, environment) = Create();
        environment.Foreground = new FakeWindow(1, HadesId) { Title = "Hades" };

        // Act
        var result = detector.Update(Rules(), false, Start);

        // Assert
        result.IsMatched.Should().BeTrue();
        result.Monitors.Should().BeNull();
        result
            .Games.Should()
            .Equal(
                new GameDetection(
                    "Hades",
                    "Hades.exe",
                    HadesPath,
                    GameMatchKind.KnownGame,
                    "Game Bar",
                    Start
                )
            );
    }

    [Fact]
    public void I_get_a_game_lifted_when_focus_moves_to_another_application()
    {
        // Arrange
        var (detector, environment) = Create();
        environment.Foreground = new FakeWindow(1, HadesId);
        detector.Update(Rules(), false, Start);

        // Act
        environment.Foreground = new FakeWindow(2, NotepadId);
        var result = detector.Update(Rules(), false, Start.AddSeconds(1));

        // Assert
        result.Should().Be(GameDetectionResult.None);
    }

    [Fact]
    public void I_get_a_game_kept_while_focus_is_on_the_taskbar_or_this_app()
    {
        // Arrange
        var (detector, environment) = Create();
        environment.Foreground = new FakeWindow(1, HadesId);
        detector.Update(Rules(), false, Start);

        // Act
        environment.Foreground = null;
        var result = detector.Update(Rules(), false, Start.AddSeconds(1));

        // Assert
        result.IsMatched.Should().BeTrue();
    }

    [Fact]
    public void I_get_a_game_lifted_when_it_is_minimized_while_focus_is_on_the_taskbar()
    {
        // Arrange
        var (detector, environment) = Create();
        var game = new FakeWindow(1, HadesId);
        environment.Foreground = game;
        detector.Update(Rules(), false, Start);

        // Act
        environment.Foreground = null;
        game.IsShownValue = false;
        var result = detector.Update(Rules(), false, Start.AddSeconds(1));

        // Assert
        result.IsMatched.Should().BeFalse();
    }

    [Fact]
    public void I_get_a_game_lifted_when_it_is_marked_as_not_a_game_while_focus_is_on_this_app()
    {
        // Arrange
        var (detector, environment) = Create();
        environment.Foreground = new FakeWindow(1, HadesId);
        detector.Update(Rules(), false, Start);

        // Act
        environment.Foreground = null;
        var result = detector.Update(Rules(HadesPath), false, Start.AddSeconds(1));

        // Assert
        result.IsMatched.Should().BeFalse();
    }

    [Fact]
    public void I_get_a_game_in_focus_recorded_once_while_it_stays_in_focus()
    {
        // Arrange
        var (detector, environment) = Create();
        var changes = 0;
        detector.Recent.Changed += (_, _) => changes++;
        environment.Foreground = new FakeWindow(1, HadesId);

        // Act
        for (var i = 0; i < 5; i++)
            detector.Update(Rules(), false, Start.AddSeconds(i));

        // Assert
        changes.Should().Be(1);
        detector.Recent.Items.Single().LastSeen.Should().Be(Start.AddSeconds(4));
    }

    [Fact]
    public void I_get_a_game_moved_to_the_top_of_the_history_when_it_is_played_again()
    {
        // Arrange
        var (detector, environment) = Create();
        var rules = Rules();
        environment.Foreground = new FakeWindow(1, HadesId);
        detector.Update(rules, false, Start);
        environment.Foreground = new FakeWindow(2, CelesteId);
        detector.Update(rules, false, Start.AddMinutes(1));

        // Act
        environment.Foreground = new FakeWindow(1, HadesId);
        detector.Update(rules, false, Start.AddMinutes(2));

        // Assert
        detector
            .Recent.Items.Select(i => i.ExeFileName)
            .Should()
            .Equal("Hades.exe", "Celeste.exe");
        detector.Recent.Items[0].LastSeen.Should().Be(Start.AddMinutes(2));
    }

    // ---- Displays on their own ----

    [Fact]
    public void I_get_the_displays_of_two_games_kept_while_another_application_is_in_focus()
    {
        // Arrange
        var (detector, environment) = Create();
        environment.Windows.Add(new FakeWindow(1, HadesId, Left));
        environment.Windows.Add(new FakeWindow(2, CelesteId, Right));
        environment.Windows.Add(new FakeWindow(3, NotepadId, Right));
        environment.Foreground = new FakeWindow(3, NotepadId, Right);

        // Act
        var result = detector.Update(Rules(), true, Start);

        // Assert
        result.IsMatched.Should().BeTrue();
        result.Monitors.Should().BeEquivalentTo([Left, Right]);
        result
            .Games.Select(g => g.ExeFileName)
            .Should()
            .BeEquivalentTo(["Hades.exe", "Celeste.exe"]);
        result
            .Games.Single(g => g.ExeFileName == "Celeste.exe")
            .Kind.Should()
            .Be(GameMatchKind.GameFolder);
    }

    [Fact]
    public void I_get_a_game_s_display_lifted_when_it_is_minimized()
    {
        // Arrange
        var (detector, environment) = Create();
        var hades = new FakeWindow(1, HadesId, Left);
        environment.Windows.Add(hades);
        environment.Windows.Add(new FakeWindow(2, CelesteId, Right));
        detector.Update(Rules(), true, Start);

        // Act
        hades.IsShownValue = false;
        var result = detector.Update(Rules(), true, Start.AddSeconds(1));

        // Assert
        result.Monitors.Should().BeEquivalentTo([Right]);
    }

    [Fact]
    public void I_get_every_display_lifted_when_the_games_are_closed()
    {
        // Arrange
        var (detector, environment) = Create();
        environment.Windows.Add(new FakeWindow(1, HadesId, Left));
        detector.Update(Rules(), true, Start);

        // Act
        environment.Windows.Clear();
        var result = detector.Update(Rules(), true, Start.AddSeconds(1));

        // Assert
        result.Should().Be(GameDetectionResult.None);
        detector.CachedWindowCount.Should().Be(0);
    }

    [Fact]
    public void I_do_not_get_a_display_paused_for_a_game_window_that_is_off_screen()
    {
        // Arrange
        var (detector, environment) = Create();
        environment.Windows.Add(new FakeWindow(1, HadesId, monitor: null));

        // Act
        var result = detector.Update(Rules(), true, Start);

        // Assert
        result.IsMatched.Should().BeFalse();
        detector.Recent.Items.Should().BeEmpty();
    }

    [Fact]
    public void I_get_a_display_paused_once_for_two_windows_of_a_game()
    {
        // Arrange
        var (detector, environment) = Create();
        environment.Windows.Add(new FakeWindow(1, HadesId, Left));
        environment.Windows.Add(new FakeWindow(2, HadesId, Left.ToLowerInvariant()));

        // Act
        var result = detector.Update(Rules(), true, Start);

        // Assert
        result.Monitors.Should().HaveCount(1);
        detector.Recent.Items.Should().HaveCount(1);
    }

    [Fact]
    public void I_get_games_on_screen_recorded_once_while_they_stay_on_screen()
    {
        // Arrange
        var (detector, environment) = Create();
        var changes = 0;
        detector.Recent.Changed += (_, _) => changes++;
        environment.Windows.Add(new FakeWindow(1, HadesId, Left));
        environment.Windows.Add(new FakeWindow(2, CelesteId, Right));

        // Act
        for (var i = 0; i < 5; i++)
            detector.Update(Rules(), true, Start.AddSeconds(i));

        // Assert
        changes.Should().Be(2);
        detector.Recent.Items.Should().OnlyContain(i => i.LastSeen == Start.AddSeconds(4));
    }

    [Fact]
    public void I_get_windows_that_are_gone_forgotten()
    {
        // Arrange
        var (detector, environment) = Create();
        for (var handle = 1; handle <= 50; handle++)
            environment.Windows.Add(new FakeWindow(handle, NotepadId));
        detector.Update(Rules(), true, Start);

        // Act
        environment.Windows.RemoveRange(10, 40);
        detector.Update(Rules(), true, Start.AddSeconds(1));

        // Assert
        detector.CachedWindowCount.Should().Be(10);
    }

    [Fact]
    public void I_get_a_game_that_is_marked_as_not_a_game_lifted_on_the_next_update()
    {
        // Arrange
        var (detector, environment) = Create();
        environment.Windows.Add(new FakeWindow(1, HadesId, Left));
        detector.Update(Rules(), true, Start);

        // Act
        var result = detector.Update(Rules("hades.exe"), true, Start.AddSeconds(1));

        // Assert
        result.IsMatched.Should().BeFalse();
    }

    [Fact]
    public void I_get_the_games_followed_afresh_when_switching_between_all_displays_and_each_display()
    {
        // Arrange
        var (detector, environment) = Create();
        var rules = Rules();
        environment.Foreground = new FakeWindow(1, HadesId);
        detector.Update(rules, false, Start);

        // Act (no game windows on screen, as far as each display is concerned)
        var perMonitor = detector.Update(rules, true, Start.AddSeconds(1));
        environment.Foreground = null;
        var global = detector.Update(rules, false, Start.AddSeconds(2));

        // Assert
        perMonitor.IsMatched.Should().BeFalse();
        global.IsMatched.Should().BeFalse();
    }

    [Fact]
    public void I_get_the_history_kept_when_detection_is_reset()
    {
        // Arrange
        var (detector, environment) = Create();
        environment.Foreground = new FakeWindow(1, HadesId);
        detector.Update(Rules(), false, Start);

        // Act
        detector.Reset();
        environment.Foreground = null;
        var result = detector.Update(Rules(), false, Start.AddSeconds(1));

        // Assert
        result.IsMatched.Should().BeFalse();
        detector.Recent.Items.Should().HaveCount(1);
    }

    // ---- Protected games ----

    [Fact]
    public void I_get_a_protected_game_recognized_by_its_folder_from_a_path_looked_up_without_opening_it()
    {
        // Arrange (no start time, as the game can't be opened, but its path is known by ID)
        var (detector, environment) = Create();
        environment.Processes[CelesteId] = new ProcessDetails(null, CelestePath, null);
        environment.Foreground = new FakeWindow(1, CelesteId);

        // Act
        var result = detector.Update(Rules(), false, Start);

        // Assert
        result.Games.Single().Kind.Should().Be(GameMatchKind.GameFolder);
        result.Games.Single().ExecutableFilePath.Should().Be(CelestePath);
        environment.TreeRequests.Should().Be(0);
    }

    // ---- Titles that come late ----

    [Fact]
    public void I_get_the_title_of_a_game_in_focus_once_its_window_has_one()
    {
        // Arrange (the window is untitled while the game starts)
        var (detector, environment) = Create();
        var game = new FakeWindow(1, HadesId) { Title = null };
        environment.Foreground = game;
        detector.Update(Rules(), false, Start).Games.Single().Title.Should().BeNull();

        // Act
        game.Title = "";
        var stillUntitled = detector.Update(Rules(), false, Start.AddSeconds(1));
        game.Title = "Hades";
        var titled = detector.Update(Rules(), false, Start.AddSeconds(2));

        // Assert
        stillUntitled.Games.Single().Title.Should().BeNull();
        titled.Games.Single().Title.Should().Be("Hades");
        detector.Recent.Items.Single().Title.Should().Be("Hades");
    }

    [Fact]
    public void I_get_the_title_of_a_game_on_screen_once_its_window_has_one_without_moving_it()
    {
        // Arrange (Celeste was detected first, so it's below Hades)
        var (detector, environment) = Create();
        var celeste = new FakeWindow(1, CelesteId, Right) { Title = null };
        environment.Windows.Add(celeste);
        detector.Update(Rules(), true, Start);
        environment.Windows.Add(new FakeWindow(2, HadesId, Left) { Title = "Hades" });
        detector.Update(Rules(), true, Start.AddSeconds(1));

        // Act
        celeste.Title = "Celeste";
        var result = detector.Update(Rules(), true, Start.AddSeconds(2));

        // Assert
        result.Games.Single(g => g.ExeFileName == "Celeste.exe").Title.Should().Be("Celeste");
        detector.Recent.Items.Select(i => i.Title).Should().Equal("Hades", "Celeste");
    }

    [Fact]
    public void I_do_not_get_a_game_s_title_looked_up_again_once_it_has_one()
    {
        // Arrange
        var (detector, environment) = Create();
        var game = new FakeWindow(1, HadesId) { Title = "Hades" };
        environment.Foreground = game;
        detector.Update(Rules(), false, Start);

        // Act
        game.Title = "Hades - Paused";
        var result = detector.Update(Rules(), false, Start.AddSeconds(1));

        // Assert
        result.Games.Single().Title.Should().Be("Hades");
        detector.Recent.Items.Single().Title.Should().Be("Hades");
    }

    [Fact]
    public void I_can_give_a_game_in_the_history_the_title_it_lacked_without_moving_it()
    {
        // Arrange
        var recent = new RecentGameDetections();
        var changes = 0;
        recent.Record(new GameDetection(null, "a.exe", null, GameMatchKind.KnownGame, null, Start));
        recent.Record(new GameDetection("B", "b.exe", null, GameMatchKind.KnownGame, null, Start));
        recent.Changed += (_, _) => changes++;

        // Act
        recent.SetMissingTitle("A.EXE", "A");
        recent.SetMissingTitle("a.exe", "Another");
        recent.SetMissingTitle("b.exe", "Not B");
        recent.SetMissingTitle("unknown.exe", "Unknown");
        recent.SetMissingTitle("b.exe", "  ");

        // Assert
        recent.Items.Select(i => i.Title).Should().Equal("B", "A");
        changes.Should().Be(1);
    }

    // ---- Listing processes ----

    // The same rules for every update (new rules would have every window judged afresh)
    private static readonly GameRules SameRules = Rules();

    private const int ValorantId = 500;
    private const int LeagueId = 600;

    // Two games told only by the launcher that started them both
    private static FakeEnvironment WithLauncherGames(FakeEnvironment environment)
    {
        environment.Processes[ValorantId] = new ProcessDetails(null, @"E:\Riot\VALORANT.exe", null);
        environment.Processes[LeagueId] = new ProcessDetails(null, @"E:\Riot\League.exe", null);
        environment.Tree[SteamId] = new ProcessEntry(1, "RiotClientServices.exe");
        environment.Tree[ValorantId] = new ProcessEntry(SteamId, "VALORANT.exe");
        environment.Tree[LeagueId] = new ProcessEntry(SteamId, "League.exe");
        return environment;
    }

    [Fact]
    public void I_get_processes_listed_once_for_every_window_judged_in_an_update()
    {
        // Arrange
        var (detector, environment) = Create();
        WithLauncherGames(environment);
        environment.Windows.Add(new FakeWindow(1, ValorantId, Left));
        environment.Windows.Add(new FakeWindow(2, LeagueId, Right));

        // Act
        var result = detector.Update(SameRules, true, Start);

        // Assert
        result
            .Games.Select(g => g.Kind)
            .Should()
            .Equal(GameMatchKind.Launcher, GameMatchKind.Launcher);
        environment.TreeRequests.Should().Be(1);
    }

    [Fact]
    public void I_get_each_process_s_start_time_looked_up_once_per_update()
    {
        // Arrange (both games have the same launcher as their parent)
        var (detector, environment) = Create();
        WithLauncherGames(environment);
        environment.Windows.Add(new FakeWindow(1, ValorantId, Left));
        environment.Windows.Add(new FakeWindow(2, LeagueId, Right));

        // Act
        detector.Update(SameRules, true, Start);

        // Assert
        environment.StartTimeRequests.Should().BeEquivalentTo([ValorantId, SteamId, LeagueId]);
    }

    [Fact]
    public void I_get_processes_listed_afresh_for_a_window_that_turns_up_in_a_later_update()
    {
        // Arrange
        var (detector, environment) = Create();
        WithLauncherGames(environment);
        environment.Windows.Add(new FakeWindow(1, ValorantId, Left));
        detector.Update(SameRules, true, Start);

        // Act
        environment.Windows.Add(new FakeWindow(2, LeagueId, Right));
        var result = detector.Update(SameRules, true, Start.AddSeconds(1));

        // Assert
        result.Monitors.Should().BeEquivalentTo([Left, Right]);
        environment.TreeRequests.Should().Be(2);
    }

    [Fact]
    public void I_do_not_get_processes_listed_when_every_window_is_told_by_its_path()
    {
        // Arrange
        var (detector, environment) = Create();
        environment.Windows.Add(new FakeWindow(1, HadesId, Left));
        environment.Windows.Add(new FakeWindow(2, CelesteId, Right));

        // Act
        detector.Update(SameRules, true, Start);

        // Assert
        environment.TreeRequests.Should().Be(0);
        environment.StartTimeRequests.Should().BeEmpty();
    }

    [Fact]
    public void I_do_not_get_a_launcher_taken_as_the_parent_when_it_started_after_the_game()
    {
        // Arrange (the game's real parent exited, and a launcher was given its ID since)
        var (detector, environment) = Create();
        WithLauncherGames(environment);
        environment.StartTimes[ValorantId] = Start;
        environment.StartTimes[SteamId] = Start.AddMinutes(10);
        environment.Foreground = new FakeWindow(1, ValorantId);

        // Act
        var result = detector.Update(SameRules, false, Start.AddMinutes(20));

        // Assert
        result.IsMatched.Should().BeFalse();
    }

    // ---- Windows that can't be judged yet ----

    private sealed class Attempts
    {
        public int Count { get; set; }
    }

    // A Microsoft Store frame whose app can't be found until it's given one
    private static FakeWindow Frame(int handle, Attempts attempts, Func<int?> appProcessId) =>
        new(handle, 10)
        {
            ResolveAppProcessId = () =>
            {
                attempts.Count++;
                return appProcessId();
            },
        };

    [Fact]
    public void I_do_not_get_a_window_judged_while_it_is_off_screen_with_displays_paused_on_their_own()
    {
        // Arrange (e.g. a minimized or suspended Microsoft Store app)
        var (detector, environment) = Create();
        var attempts = new Attempts();
        var frame = Frame(1, attempts, () => null);
        frame.IsShownValue = false;
        environment.Windows.Add(frame);

        // Act
        for (var i = 0; i < 30; i++)
            detector.Update(SameRules, true, Start.AddSeconds(i));

        // Assert
        attempts.Count.Should().Be(0);
        environment.DetailsRequests.Should().Be(0);
    }

    [Fact]
    public void I_get_a_Microsoft_Store_game_detected_on_the_update_its_window_is_shown()
    {
        // Arrange (the frame is there, hidden, for a while before the game's window shows)
        var (detector, environment) = Create();
        var attempts = new Attempts();
        var frame = Frame(1, attempts, () => HadesId);
        frame.IsShownValue = false;
        environment.Windows.Add(frame);

        for (var i = 0; i < 20; i++)
            detector.Update(SameRules, true, Start.AddSeconds(i)).IsMatched.Should().BeFalse();

        // Act
        frame.IsShownValue = true;
        var result = detector.Update(SameRules, true, Start.AddSeconds(20));

        // Assert
        result.IsMatched.Should().BeTrue();
        attempts.Count.Should().Be(1);
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void I_get_a_shown_window_whose_app_cannot_be_found_tried_only_every_so_often(
        bool isPerMonitor
    )
    {
        // Arrange
        var (detector, environment) = Create();
        var attempts = new Attempts();
        var frame = Frame(1, attempts, () => null);
        environment.Windows.Add(frame);
        environment.Foreground = frame;

        // Act (an update every second for 30 seconds)
        for (var i = 0; i < 30; i++)
            detector.Update(SameRules, isPerMonitor, Start.AddSeconds(i));

        // Assert (at 0, 1 and 2 seconds, then 10 seconds apart: at 12 and 22)
        attempts.Count.Should().Be(GameDetector.MaxQuickAttempts + 2);
    }

    [Fact]
    public void I_get_a_shown_window_s_game_detected_at_the_next_try_once_its_app_can_be_found()
    {
        // Arrange (tried at 0, 1 and 2 seconds, next at 12)
        var (detector, environment) = Create();
        var attempts = new Attempts();
        int? appProcessId = null;
        environment.Windows.Add(Frame(1, attempts, () => appProcessId));

        for (var i = 0; i < 5; i++)
            detector.Update(SameRules, true, Start.AddSeconds(i));

        // Act
        appProcessId = HadesId;
        var beforeRetry = detector.Update(SameRules, true, Start.AddSeconds(11));
        var atRetry = detector.Update(SameRules, true, Start.AddSeconds(12));

        // Assert
        beforeRetry.IsMatched.Should().BeFalse();
        atRetry.IsMatched.Should().BeTrue();
    }

    [Fact]
    public void I_get_a_window_tried_quickly_again_when_it_comes_back_after_being_gone()
    {
        // Arrange (tried until the backoff, then closed)
        var (detector, environment) = Create();
        var attempts = new Attempts();
        int? appProcessId = null;
        var frame = Frame(1, attempts, () => appProcessId);
        environment.Windows.Add(frame);

        for (var i = 0; i < 3; i++)
            detector.Update(SameRules, true, Start.AddSeconds(i));

        environment.Windows.Clear();
        detector.Update(SameRules, true, Start.AddSeconds(3));

        // Act (the same window, with its app found this time)
        appProcessId = HadesId;
        environment.Windows.Add(frame);
        var result = detector.Update(SameRules, true, Start.AddSeconds(4));

        // Assert
        result.IsMatched.Should().BeTrue();
    }

    [Fact]
    public void I_get_new_windows_counted_only_the_first_time_they_are_judged()
    {
        // Arrange
        var (detector, environment) = Create();
        environment.Windows.Add(new FakeWindow(1, HadesId, Left));
        environment.Windows.Add(new FakeWindow(2, NotepadId, Right));

        for (var i = 0; i < 10; i++)
            detector.Update(SameRules, true, Start.AddSeconds(i));

        var countBefore = detector.JudgedWindowCount;

        // Act
        environment.Windows.Add(new FakeWindow(3, CelesteId, Right));
        detector.Update(SameRules, true, Start.AddSeconds(10));

        // Assert
        countBefore.Should().Be(2);
        detector.JudgedWindowCount.Should().Be(3);
    }

    // ---- Reading the stores again ----

    [Theory]
    // Right away the first time, whatever is on screen
    [InlineData(null, false, true)]
    [InlineData(null, true, true)]
    // Never while the same windows stay on screen, however long it's been
    [InlineData(600, false, false)]
    [InlineData(86_400, false, false)]
    // When a new window turns up, once the last read is old enough
    [InlineData(60, true, false)]
    [InlineData(299, true, false)]
    [InlineData(300, true, true)]
    [InlineData(3_600, true, true)]
    public void I_get_the_stores_read_again_only_when_a_new_window_turns_up_long_enough_after(
        int? secondsSinceLoaded,
        bool isNewWindowJudged,
        bool expected
    )
    {
        // Arrange
        DateTimeOffset? loadedAt = secondsSinceLoaded is { } seconds
            ? Start.AddSeconds(-seconds)
            : null;

        // Act & assert
        GameSourceSchedule.IsDue(loadedAt, isNewWindowJudged, Start).Should().Be(expected);
    }

    // ---- How much of a window others cover ----

    private static readonly ScreenRect Square = new(0, 0, 100, 100);

    [Fact]
    public void I_get_nothing_of_a_window_covered_without_windows_above_it()
    {
        // Act & assert
        WindowOcclusion.GetCoveredFraction(Square, []).Should().Be(0);
        WindowOcclusion
            .GetCoveredFraction(Square, [new ScreenRect(200, 0, 300, 100)])
            .Should()
            .Be(0);
    }

    [Fact]
    public void I_get_a_window_wholly_covered_by_one_that_spans_it()
    {
        // Act & assert
        WindowOcclusion
            .GetCoveredFraction(Square, [new ScreenRect(-50, -50, 150, 150)])
            .Should()
            .Be(1);
    }

    [Fact]
    public void I_get_the_parts_where_windows_overlap_counted_once()
    {
        // Act & assert
        WindowOcclusion
            .GetCoveredFraction(Square, [new(0, 0, 60, 100), new(40, 0, 100, 100)])
            .Should()
            .Be(1);
        WindowOcclusion
            .GetCoveredFraction(Square, [new(0, 0, 60, 100), new(30, 0, 70, 100)])
            .Should()
            .BeApproximately(0.7, 1e-9);
    }

    [Fact]
    public void I_get_only_the_part_of_a_window_above_that_is_over_the_one_below_counted()
    {
        // Act & assert
        WindowOcclusion
            .GetCoveredFraction(Square, [new ScreenRect(50, -100, 500, 500)])
            .Should()
            .Be(0.5);
    }

    [Fact]
    public void I_get_nothing_covered_of_a_window_with_no_size()
    {
        // Act & assert
        WindowOcclusion
            .GetCoveredFraction(new ScreenRect(10, 10, 10, 50), [Square])
            .Should()
            .Be(0);
    }

    [Theory]
    [InlineData(74, false)]
    [InlineData(75, true)]
    [InlineData(100, true)]
    public void I_get_a_window_taken_as_hidden_once_three_quarters_of_it_are_covered(
        int coveredWidth,
        bool expected
    )
    {
        // Act & assert
        WindowOcclusion
            .IsOccluded(Square, [new ScreenRect(0, 0, coveredWidth, 100)])
            .Should()
            .Be(expected);
    }

    [Fact]
    public void I_get_a_borderless_game_taken_as_hidden_behind_a_maximized_window()
    {
        // Act & assert (the taskbar's strip is all that's left of it)
        WindowOcclusion.IsOccluded(LeftScreen, [LeftWorkArea]).Should().BeTrue();
    }

    // ---- Games behind other windows ----

    private const int DiscordId = 700;

    private static FakeEnvironment WithDiscord(FakeEnvironment environment)
    {
        environment.Processes[DiscordId] = new ProcessDetails(
            null,
            @"C:\Users\Alex\AppData\Local\Discord\app\Discord.exe",
            Start
        );
        return environment;
    }

    // A browser (any window that isn't a game) on the given display, at the given place
    private static FakeWindow Browser(nint handle, ScreenRect bounds, string monitor = Left) =>
        new(handle, NotepadId, monitor) { Bounds = bounds };

    [Fact]
    public void I_do_not_get_a_display_paused_for_a_game_behind_a_maximized_window()
    {
        // Arrange (windows listed front to back)
        var (detector, environment) = Create();
        environment.Windows.Add(Browser(1, LeftWorkArea));
        environment.Windows.Add(new FakeWindow(2, HadesId, Left));

        // Act
        var result = detector.Update(SameRules, true, Start);

        // Assert
        result.IsMatched.Should().BeFalse();
    }

    [Fact]
    public void I_get_a_display_paused_for_a_game_with_a_window_snapped_to_half_the_screen_over_it()
    {
        // Arrange (a borderless game, with a browser snapped to the left half over it)
        var (detector, environment) = Create();
        environment.Windows.Add(Browser(1, new ScreenRect(0, 0, 960, 1032)));
        environment.Windows.Add(new FakeWindow(2, HadesId, Left));

        // Act
        var result = detector.Update(SameRules, true, Start);

        // Assert
        result.Monitors.Should().BeEquivalentTo([Left]);
    }

    [Fact]
    public void I_get_a_display_paused_for_a_game_side_by_side_with_another_window()
    {
        // Arrange (split screen: the browser on the left half, the game on the right half)
        var (detector, environment) = Create();
        environment.Windows.Add(Browser(1, new ScreenRect(0, 0, 960, 1032)));
        environment.Windows.Add(
            new FakeWindow(2, HadesId, Left) { Bounds = new ScreenRect(960, 0, 1920, 1032) }
        );

        // Act
        var result = detector.Update(SameRules, true, Start);

        // Assert
        result.Monitors.Should().BeEquivalentTo([Left]);
    }

    [Fact]
    public void I_do_not_get_a_display_paused_for_a_game_covered_by_two_windows_side_by_side()
    {
        // Arrange (a borderless game, with a browser and Discord each snapped to a half over it)
        var (detector, environment) = Create();
        WithDiscord(environment);
        environment.Windows.Add(Browser(1, new ScreenRect(0, 0, 960, 1032)));
        environment.Windows.Add(
            new FakeWindow(2, DiscordId, Left) { Bounds = new ScreenRect(960, 0, 1920, 1032) }
        );
        environment.Windows.Add(new FakeWindow(3, HadesId, Left));

        // Act
        var result = detector.Update(SameRules, true, Start);

        // Assert
        result.IsMatched.Should().BeFalse();
    }

    [Theory]
    [InlineData("click-through overlay")]
    [InlineData("taskbar")]
    [InlineData("minimized")]
    [InlineData("small")]
    public void I_get_a_display_paused_for_a_game_under_a_window_that_hides_little_or_nothing(
        string kind
    )
    {
        // Arrange
        var (detector, environment) = Create();
        var above = Browser(1, LeftScreen);
        switch (kind)
        {
            case "click-through overlay":
                above.Style = new CoverStyle(IsClickThrough: true);
                break;
            case "taskbar":
                above.IsShellValue = true;
                break;
            case "minimized":
                above.IsShownValue = false;
                break;
            case "small":
                above.Bounds = new ScreenRect(100, 100, 900, 700);
                break;
        }

        environment.Windows.Add(above);
        environment.Windows.Add(new FakeWindow(2, HadesId, Left));

        // Act
        var result = detector.Update(SameRules, true, Start);

        // Assert
        result.Monitors.Should().BeEquivalentTo([Left]);
    }

    [Fact]
    public void I_get_a_display_paused_for_a_game_under_one_of_its_own_windows()
    {
        // Arrange (e.g. the game's settings, in a window of its own)
        var (detector, environment) = Create();
        environment.Windows.Add(new FakeWindow(1, HadesId, Left) { Bounds = LeftWorkArea });
        environment.Windows.Add(new FakeWindow(2, HadesId, Left));

        // Act
        var result = detector.Update(SameRules, true, Start);

        // Assert
        result.Monitors.Should().BeEquivalentTo([Left]);
    }

    [Fact]
    public void I_do_not_get_a_covered_game_s_display_paused_when_I_click_over_to_the_other_display()
    {
        // Arrange (a browser covers the game on the left display)
        var (detector, environment) = Create();
        WithDiscord(environment);
        environment.Windows.Add(Browser(1, LeftWorkArea));
        environment.Windows.Add(new FakeWindow(2, HadesId, Left));
        var before = detector.Update(SameRules, true, Start);

        // Act (Discord, on the right display, comes to the front)
        environment.Windows.Insert(0, new FakeWindow(3, DiscordId, Right));
        var after = detector.Update(SameRules, true, Start.AddSeconds(1));

        // Assert
        before.IsMatched.Should().BeFalse();
        after.IsMatched.Should().BeFalse();
    }

    [Fact]
    public void I_get_an_uncovered_game_s_display_kept_paused_when_I_click_over_to_the_other_display()
    {
        // Arrange
        var (detector, environment) = Create();
        WithDiscord(environment);
        environment.Windows.Add(new FakeWindow(2, HadesId, Left));
        detector.Update(SameRules, true, Start);

        // Act
        environment.Windows.Insert(0, new FakeWindow(3, DiscordId, Right));
        var result = detector.Update(SameRules, true, Start.AddSeconds(1));

        // Assert
        result.Monitors.Should().BeEquivalentTo([Left]);
    }

    [Fact]
    public void I_get_a_game_s_display_paused_again_once_the_window_over_it_is_minimized()
    {
        // Arrange
        var (detector, environment) = Create();
        var browser = Browser(1, LeftWorkArea);
        environment.Windows.Add(browser);
        environment.Windows.Add(new FakeWindow(2, HadesId, Left) { Title = "Hades" });
        detector.Update(SameRules, true, Start).IsMatched.Should().BeFalse();

        // Act
        browser.IsShownValue = false;
        var result = detector.Update(SameRules, true, Start.AddSeconds(1));

        // Assert
        result.Monitors.Should().BeEquivalentTo([Left]);
        result.Games.Single().Title.Should().Be("Hades");
    }

    [Fact]
    public void I_do_not_get_windows_measured_while_no_game_is_on_screen()
    {
        // Arrange
        var (detector, environment) = Create();
        var browser = Browser(1, LeftWorkArea);
        var other = Browser(2, RightScreen, Right);
        environment.Windows.Add(browser);
        environment.Windows.Add(other);

        // Act
        for (var i = 0; i < 10; i++)
            detector.Update(SameRules, true, Start.AddSeconds(i));

        // Assert
        browser.BoundsRequests.Should().Be(0);
        other.BoundsRequests.Should().Be(0);
    }

    [Fact]
    public void I_get_a_window_above_several_games_measured_once_per_update()
    {
        // Arrange (a browser over half of the left display, above games on both displays)
        var (detector, environment) = Create();
        var browser = Browser(1, new ScreenRect(0, 0, 960, 1032));
        environment.Windows.Add(browser);
        environment.Windows.Add(new FakeWindow(2, HadesId, Left));
        environment.Windows.Add(new FakeWindow(3, CelesteId, Right));

        // Act
        var result = detector.Update(SameRules, true, Start);

        // Assert
        result.Monitors.Should().BeEquivalentTo([Left, Right]);
        browser.BoundsRequests.Should().Be(1);
    }

    // ---- Windows that may be see-through ----

    [Theory]
    // Opaque: an ordinary window, or a layered one that's fully or mostly opaque
    [InlineData(false, false, false, false, null, false, false)]
    [InlineData(false, true, false, false, (byte)255, false, false)]
    [InlineData(false, true, false, false, (byte)128, false, false)]
    // Per-pixel transparency that can't be read: an ordinary window, unless always on top
    [InlineData(false, true, false, false, null, false, false)]
    [InlineData(false, true, true, false, null, false, true)]
    // Click-through, or always on top without ever taking focus (on-screen displays)
    [InlineData(true, false, false, false, null, false, true)]
    [InlineData(false, false, true, true, null, false, true)]
    // Mostly or wholly see-through, or with a see-through color
    [InlineData(false, true, false, false, (byte)127, false, true)]
    [InlineData(false, true, false, false, (byte)0, false, true)]
    [InlineData(false, true, false, false, (byte)255, true, true)]
    // Always on top, or never taking focus, alone doesn't make a window see-through
    [InlineData(false, false, true, false, null, false, false)]
    [InlineData(false, false, false, true, null, false, false)]
    public void I_can_tell_a_window_that_may_be_see_through(
        bool isClickThrough,
        bool isLayered,
        bool isTopmost,
        bool isNoActivate,
        byte? alpha,
        bool isColorKeyed,
        bool expected
    )
    {
        // Act & assert
        WindowOcclusion
            .IsSeeThrough(
                new CoverStyle(
                    isClickThrough,
                    isLayered,
                    isTopmost,
                    isNoActivate,
                    alpha,
                    isColorKeyed
                )
            )
            .Should()
            .Be(expected);
    }

    [Theory]
    [InlineData("on-screen display")]
    [InlineData("invisible layered window")]
    [InlineData("see-through color")]
    [InlineData("per-pixel overlay")]
    public void I_get_a_display_paused_for_a_game_under_a_window_that_may_be_see_through(
        string kind
    )
    {
        // Arrange
        var (detector, environment) = Create();
        var above = Browser(1, LeftScreen);
        above.Style = kind switch
        {
            "on-screen display" => new CoverStyle(IsTopmost: true, IsNoActivate: true),
            "invisible layered window" => new CoverStyle(IsLayered: true, LayeredAlpha: 0),
            "see-through color" => new CoverStyle(
                IsLayered: true,
                LayeredAlpha: 255,
                IsColorKeyed: true
            ),
            _ => new CoverStyle(IsLayered: true, IsTopmost: true),
        };
        environment.Windows.Add(above);
        environment.Windows.Add(new FakeWindow(2, HadesId, Left));

        // Act
        var result = detector.Update(SameRules, true, Start);

        // Assert
        result.Monitors.Should().BeEquivalentTo([Left]);
    }

    [Theory]
    [InlineData((byte)255)]
    [InlineData(null)]
    public void I_do_not_get_a_display_paused_for_a_game_behind_an_opaque_layered_window(
        byte? alpha
    )
    {
        // Arrange (e.g. an app that draws its own frame)
        var (detector, environment) = Create();
        var above = Browser(1, LeftWorkArea);
        above.Style = new CoverStyle(IsLayered: true, LayeredAlpha: alpha);
        environment.Windows.Add(above);
        environment.Windows.Add(new FakeWindow(2, HadesId, Left));

        // Act
        var result = detector.Update(SameRules, true, Start);

        // Assert
        result.IsMatched.Should().BeFalse();
    }

    // ---- Games partly off screen ----

    [Fact]
    public void I_do_not_get_a_display_paused_for_a_game_partly_off_screen_behind_a_maximized_window()
    {
        // Arrange (half of the game hangs off the left edge, where there's no display)
        var (detector, environment) = Create();
        environment.Windows.Add(Browser(1, LeftWorkArea));
        environment.Windows.Add(
            new FakeWindow(2, HadesId, Left) { Bounds = new ScreenRect(-960, 0, 960, 1080) }
        );

        // Act
        var result = detector.Update(SameRules, true, Start);

        // Assert
        result.IsMatched.Should().BeFalse();
    }

    [Fact]
    public void I_get_a_display_paused_for_a_game_partly_off_screen_with_what_shows_of_it_uncovered()
    {
        // Arrange (the browser covers the left half of the display, where the game hangs off)
        var (detector, environment) = Create();
        environment.Windows.Add(Browser(1, new ScreenRect(0, 0, 960, 1032)));
        environment.Windows.Add(
            new FakeWindow(2, HadesId, Left) { Bounds = new ScreenRect(480, 0, 2400, 1080) }
        );

        // Act
        var result = detector.Update(SameRules, true, Start);

        // Assert
        result.Monitors.Should().BeEquivalentTo([Left]);
    }

    // ---- Looking only as far as needed ----

    private static IEnumerable<ScreenRect> MaximizedThenFailing()
    {
        yield return LeftWorkArea;
        throw new InvalidOperationException("Looked further than needed");
    }

    [Fact]
    public void I_get_a_window_taken_as_hidden_by_one_cover_without_looking_at_the_rest()
    {
        // Act & assert
        WindowOcclusion.IsOccluded(LeftScreen, MaximizedThenFailing()).Should().BeTrue();
    }

    [Fact]
    public void I_do_not_get_windows_below_a_maximized_one_measured_to_tell_that_a_game_is_hidden()
    {
        // Arrange
        var (detector, environment) = Create();
        var below = Browser(2, new ScreenRect(100, 100, 900, 700));
        environment.Windows.Add(Browser(1, LeftWorkArea));
        environment.Windows.Add(below);
        environment.Windows.Add(new FakeWindow(3, HadesId, Left));

        // Act
        var result = detector.Update(SameRules, true, Start);

        // Assert
        result.IsMatched.Should().BeFalse();
        below.BoundsRequests.Should().Be(0);
    }

    [Fact]
    public void I_do_not_get_a_window_on_another_display_looked_into_beyond_its_bounds()
    {
        // Arrange (a window on the right display above a game on the left one)
        var (detector, environment) = Create();
        var elsewhere = Browser(1, RightScreen, Right);
        elsewhere.IsShellValue = true;
        environment.Windows.Add(elsewhere);
        environment.Windows.Add(new FakeWindow(2, HadesId, Left));

        // Act
        var result = detector.Update(SameRules, true, Start);

        // Assert (taken as a non-shell window would be, as its bounds settle it first)
        result.Monitors.Should().BeEquivalentTo([Left]);
        elsewhere.IsShellRequests.Should().Be(0);
    }

    // ---- Coming back to a game ----

    [Fact]
    public void I_get_a_game_s_title_kept_when_it_comes_back_from_behind_a_window_without_one()
    {
        // Arrange
        var (detector, environment) = Create();
        var browser = Browser(1, LeftWorkArea);
        var game = new FakeWindow(2, HadesId, Left) { Title = "Hades" };
        environment.Windows.Add(game);
        detector.Update(SameRules, true, Start);

        environment.Windows.Insert(0, browser);
        detector.Update(SameRules, true, Start.AddSeconds(1)).IsMatched.Should().BeFalse();

        // Act (the window reports no title for now)
        game.Title = null;
        environment.Windows.Remove(browser);
        var result = detector.Update(SameRules, true, Start.AddSeconds(2));

        // Assert
        result.Games.Single().Title.Should().Be("Hades");
        detector.Recent.Items.Single().Title.Should().Be("Hades");
    }
}
