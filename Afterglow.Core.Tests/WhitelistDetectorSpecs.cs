using System;
using System.Collections.Generic;
using System.Linq;
using Afterglow.Core;
using AwesomeAssertions;
using Xunit;

namespace Afterglow.Core.Tests;

// Whitelisted windows on screen, in focus or not, each pausing the display that shows it
public class WhitelistDetectorSpecs
{
    private const string Left = @"\\.\DISPLAY1";
    private const string Center = @"\\.\DISPLAY2";
    private const string Right = @"\\.\DISPLAY3";

    private static readonly string[] ConnectedMonitors = [Left, Center, Right];

    // Three 1920×1080 displays side by side
    private static readonly Dictionary<string, ScreenRect> Screens = new()
    {
        [Left] = new(0, 0, 1920, 1080),
        [Center] = new(1920, 0, 3840, 1080),
        [Right] = new(3840, 0, 5760, 1080),
    };

    private const string PlayerPath = @"C:\Apps\Player\player.exe";
    private const string BrowserPath = @"C:\Browser\browser.exe";
    private const string EditorPath = @"C:\Windows\notepad.exe";
    private const string StoreAppPath = @"C:\Program Files\WindowsApps\Movies_1.0_x64\Movies.exe";

    private const int PlayerId = 100;
    private const int BrowserId = 200;
    private const int EditorId = 300;
    private const int FrameHostId = 400;
    private const int StoreAppId = 500;

    private static readonly DateTimeOffset Start = new(2026, 12, 5, 20, 0, 0, TimeSpan.Zero);

    // The same rules at every update, as the dashboard keeps them until the settings change
    private static readonly WhitelistRules SameRules = WhitelistRules.Create(
        true,
        [PlayerPath, StoreAppPath],
        true,
        ["netflix"]
    );

    private static readonly WhitelistRules TitlesOnly = WhitelistRules.Create(
        false,
        [],
        true,
        ["netflix"]
    );

    private sealed class FakeWindow(nint handle, int processId, string? monitor, string? title)
        : IScreenWindow
    {
        public nint Handle { get; } = handle;

        public int ProcessId { get; } = processId;

        public int ThreadId { get; set; } = processId + 1;

        // The app's process, if it differs from the owner's (a Microsoft Store app's frame)
        public Func<int?>? ResolveAppProcessId { get; set; }

        public string? Title { get; set; } = title;

        public string? Monitor { get; set; } = monitor;

        public bool IsShownValue { get; set; } = true;

        // Where it's drawn: the whole of its display, unless said otherwise
        public ScreenRect? Bounds { get; set; }

        public CoverStyle Style { get; set; }

        // The window that owns it (e.g. for a dialog), if any
        public nint? Owner { get; set; }

        public int TitleRequests { get; private set; }

        public int BoundsRequests { get; private set; }

        public int ShellRequests { get; private set; }

        public int StyleRequests { get; private set; }

        public int? TryResolveAppProcessId() =>
            ResolveAppProcessId is not null ? ResolveAppProcessId() : ProcessId;

        public string? TryGetTitle()
        {
            TitleRequests++;
            return Title;
        }

        public string? TryGetMonitor() => Monitor;

        public bool IsShown() => IsShownValue;

        public ScreenRect? TryGetBounds()
        {
            BoundsRequests++;
            return Bounds ?? (Monitor is { } monitor ? Screens[monitor] : null);
        }

        public ScreenRect? TryGetMonitorBounds() =>
            Monitor is { } monitor ? Screens[monitor] : null;

        public CoverStyle GetCoverStyle()
        {
            StyleRequests++;
            return Style;
        }

        public bool IsShellWindow()
        {
            ShellRequests++;
            return false;
        }

        public nint GetRootOwnerHandle() => Owner ?? Handle;
    }

    private sealed class FakeProcesses : IProcessDetailsSource
    {
        public Dictionary<int, ProcessDetails> Details { get; } =
            new()
            {
                [PlayerId] = new(null, PlayerPath, Start),
                [BrowserId] = new(null, BrowserPath, Start),
                [EditorId] = new(null, EditorPath, Start),
                [FrameHostId] = new(null, @"C:\Windows\System32\ApplicationFrameHost.exe", Start),
                [StoreAppId] = new(null, StoreAppPath, Start),
            };

        public List<int> Requests { get; } = [];

        public ProcessDetails GetProcessDetails(int processId)
        {
            Requests.Add(processId);
            return Details.TryGetValue(processId, out var details) ? details : default;
        }
    }

    private static (WhitelistDetector Detector, FakeProcesses Processes) Create()
    {
        var processes = new FakeProcesses();
        return (new WhitelistDetector(processes), processes);
    }

    private static FakeWindow Player(nint handle, string monitor = Left) =>
        new(handle, PlayerId, monitor, "Player");

    private static FakeWindow Browser(nint handle, string monitor, string title) =>
        new(handle, BrowserId, monitor, title);

    private static FakeWindow Editor(nint handle, string monitor) =>
        new(handle, EditorId, monitor, "Untitled - Notepad");

    private static AutoPauseState Evaluate(WhitelistDetectionResult result) =>
        AutoPause.Evaluate(
            new AutoPauseConditions(
                false,
                false,
                null,
                result.IsMatched,
                result.IsMatched ? result.Monitors : null,
                ConnectedMonitors
            ),
            new AutoPauseSettings(
                IsStreamingAutoPauseEnabled: true,
                IsPauseWhenScreenLockedEnabled: true,
                IsPauseWhenFullScreenEnabled: true,
                IsPerMonitorFullScreenPauseEnabled: true,
                IsApplicationWhitelistEnabled: true,
                IsPerMonitorWhitelistPauseEnabled: true
            )
        );

    // ---- Several displays at once ----

    [Fact]
    public void I_get_every_display_showing_a_whitelisted_window_paused_while_another_one_is_in_use()
    {
        // Arrange (the editor on the center display is in focus, in front of everything)
        var (detector, _) = Create();
        IScreenWindow[] windows =
        [
            Editor(1, Center),
            Player(2, Left),
            Browser(3, Right, "Netflix - Browser"),
        ];

        // Act
        var result = detector.Update(SameRules, windows, Start);
        var state = Evaluate(result);

        // Assert
        result.Monitors.Should().BeEquivalentTo([Left, Right]);
        state.IsGloballyPaused.Should().BeFalse();
        state.IsMonitorPaused(Left).Should().BeTrue();
        state.IsMonitorPaused(Center).Should().BeFalse();
        state.IsMonitorPaused(Right).Should().BeTrue();
    }

    [Fact]
    public void I_get_every_display_paused_when_whitelisted_windows_show_on_all_of_them()
    {
        // Arrange
        var (detector, _) = Create();
        IScreenWindow[] windows =
        [
            Player(1, Left),
            Browser(2, Center, "Netflix - Browser"),
            Player(3, Right),
        ];

        // Act
        var state = Evaluate(detector.Update(SameRules, windows, Start));

        // Assert
        state.Reason.Should().Be(PauseReason.Whitelist);
    }

    [Fact]
    public void I_get_no_display_paused_when_no_whitelisted_window_shows()
    {
        // Arrange
        var (detector, _) = Create();
        IScreenWindow[] windows = [Editor(1, Left), Browser(2, Right, "Mail - Browser")];

        // Act
        var result = detector.Update(SameRules, windows, Start);

        // Assert
        result.Should().Be(WhitelistDetectionResult.None);
        Evaluate(result).IsAnyMonitorPaused.Should().BeFalse();
    }

    // ---- Titles that change ----

    [Fact]
    public void I_get_a_display_paused_and_unpaused_as_a_browser_moves_to_and_from_a_whitelisted_tab()
    {
        // Arrange
        var (detector, _) = Create();
        var browser = Browser(1, Right, "Netflix - Browser");
        IScreenWindow[] windows = [Editor(2, Left), browser];

        // Act
        var watching = detector.Update(SameRules, windows, Start);

        browser.Title = "Mail - Browser";
        var mail = detector.Update(SameRules, windows, Start.AddSeconds(1));

        browser.Title = "Netflix - Browser";
        var back = detector.Update(SameRules, windows, Start.AddSeconds(2));

        // Assert (the same window throughout)
        watching.Monitors.Should().BeEquivalentTo([Right]);
        mail.IsMatched.Should().BeFalse();
        back.Monitors.Should().BeEquivalentTo([Right]);
    }

    [Fact]
    public void I_do_not_get_processes_looked_up_when_only_titles_are_whitelisted()
    {
        // Arrange
        var (detector, processes) = Create();
        IScreenWindow[] windows = [Editor(1, Left), Browser(2, Right, "Netflix - Browser")];

        // Act
        var result = detector.Update(TitlesOnly, windows, Start);
        detector.Update(TitlesOnly, windows, Start.AddSeconds(1));

        // Assert
        result.Monitors.Should().BeEquivalentTo([Right]);
        processes.Requests.Should().BeEmpty();
    }

    [Fact]
    public void I_get_each_window_s_application_looked_up_only_once()
    {
        // Arrange
        var (detector, processes) = Create();
        IScreenWindow[] windows = [Editor(1, Center), Player(2, Left)];

        // Act
        for (var i = 0; i < 5; i++)
            detector.Update(SameRules, windows, Start.AddSeconds(i));

        // Assert
        processes.Requests.Should().Equal(EditorId, PlayerId);
    }

    [Fact]
    public void I_do_not_get_a_window_s_title_read_when_title_matching_is_off()
    {
        // Arrange
        var (detector, _) = Create();
        var browser = Browser(1, Right, "Netflix - Browser");
        var rules = WhitelistRules.Create(true, [PlayerPath], false, ["netflix"]);

        // Act
        var result = detector.Update(rules, [browser], Start);

        // Assert
        result.IsMatched.Should().BeFalse();
        browser.TitleRequests.Should().Be(0);
    }

    // ---- Windows on screen or not ----

    [Fact]
    public void I_do_not_get_a_display_paused_for_a_minimized_whitelisted_window()
    {
        // Arrange
        var (detector, processes) = Create();
        var player = Player(1, Left);
        player.IsShownValue = false;

        // Act
        var minimized = detector.Update(SameRules, [player], Start);

        player.IsShownValue = true;
        var restored = detector.Update(SameRules, [player], Start.AddSeconds(1));

        // Assert (looked up only once it showed)
        minimized.IsMatched.Should().BeFalse();
        restored.Monitors.Should().BeEquivalentTo([Left]);
        processes.Requests.Should().Equal(PlayerId);
    }

    [Fact]
    public void I_get_a_display_unpaused_once_its_whitelisted_window_is_closed()
    {
        // Arrange
        var (detector, _) = Create();
        IScreenWindow[] windows = [Editor(1, Center), Player(2, Left)];
        detector.Update(SameRules, windows, Start);

        // Act
        var result = detector.Update(SameRules, [windows[0]], Start.AddSeconds(1));

        // Assert (and the closed window is forgotten)
        result.IsMatched.Should().BeFalse();
        detector.CachedWindowCount.Should().Be(1);
    }

    [Fact]
    public void I_do_not_get_a_display_paused_for_a_whitelisted_window_that_is_off_screen()
    {
        // Arrange
        var (detector, _) = Create();
        var player = Player(1, Left);
        player.Monitor = null;

        // Act & assert
        detector.Update(SameRules, [player], Start).IsMatched.Should().BeFalse();
    }

    // ---- Covered by other windows ----

    // The left display, but for a 48-pixel taskbar along the bottom
    private static readonly ScreenRect LeftWorkArea = new(0, 0, 1920, 1032);

    private static FakeWindow Covering(FakeWindow window, ScreenRect bounds)
    {
        window.Bounds = bounds;
        return window;
    }

    [Fact]
    public void I_do_not_get_a_display_paused_for_a_whitelisted_window_behind_a_maximized_one()
    {
        // Arrange
        var (detector, _) = Create();
        IScreenWindow[] windows = [Covering(Editor(1, Left), LeftWorkArea), Player(2, Left)];

        // Act & assert
        detector.Update(SameRules, windows, Start).IsMatched.Should().BeFalse();
    }

    [Fact]
    public void I_get_a_display_paused_for_a_whitelisted_window_sharing_it_side_by_side()
    {
        // Arrange (the editor snapped to the left half, over the player)
        var (detector, _) = Create();
        IScreenWindow[] windows =
        [
            Covering(Editor(1, Left), new ScreenRect(0, 0, 960, 1032)),
            Player(2, Left),
        ];

        // Act & assert
        detector.Update(SameRules, windows, Start).Monitors.Should().BeEquivalentTo([Left]);
    }

    [Theory]
    [InlineData("on-screen display")]
    [InlineData("click-through")]
    [InlineData("see-through")]
    public void I_get_a_display_paused_for_a_whitelisted_window_under_an_overlay(string kind)
    {
        // Arrange
        var (detector, _) = Create();
        var overlay = new FakeWindow(1, EditorId, Left, "Overlay")
        {
            Style = kind switch
            {
                "on-screen display" => new CoverStyle(IsTopmost: true, IsNoActivate: true),
                "click-through" => new CoverStyle(IsClickThrough: true),
                _ => new CoverStyle(IsLayered: true, LayeredAlpha: 0),
            },
        };

        // Act
        var result = detector.Update(SameRules, [overlay, Player(2, Left)], Start);

        // Assert
        result.Monitors.Should().BeEquivalentTo([Left]);
    }

    [Fact]
    public void I_do_not_get_a_display_paused_for_a_whitelisted_window_covered_there_while_another_display_is_in_use()
    {
        // Arrange (a browser covers the player on the left display; then the editor on the
        // center one gets focus, and comes to the front)
        var (detector, _) = Create();
        var browser = Covering(Browser(2, Left, "Mail - Browser"), LeftWorkArea);
        var player = Player(3, Left);
        detector.Update(SameRules, [browser, player], Start);

        // Act
        var result = detector.Update(
            SameRules,
            [Editor(1, Center), browser, player],
            Start.AddSeconds(1)
        );

        // Assert
        result.IsMatched.Should().BeFalse();
    }

    [Fact]
    public void I_do_not_get_a_display_paused_for_a_whitelisted_tab_behind_another_window_of_the_same_browser()
    {
        // Arrange (both windows belong to the same process)
        var (detector, _) = Create();
        IScreenWindow[] windows =
        [
            Covering(Browser(1, Left, "Mail - Browser"), LeftWorkArea),
            Browser(2, Left, "Netflix - Browser"),
        ];

        // Act & assert
        detector.Update(SameRules, windows, Start).IsMatched.Should().BeFalse();
    }

    [Fact]
    public void I_get_a_display_paused_for_a_whitelisted_window_behind_its_own_dialog()
    {
        // Arrange (e.g. a large "Save as" dialog, owned by the whitelisted window)
        var (detector, _) = Create();
        var dialog = Covering(Browser(1, Left, "Save as"), LeftWorkArea);
        dialog.Owner = 2;

        // Act
        var result = detector.Update(
            SameRules,
            [dialog, Browser(2, Left, "Netflix - Browser")],
            Start
        );

        // Assert
        result.Monitors.Should().BeEquivalentTo([Left]);
    }

    // ---- Looking only as far as needed ----

    [Fact]
    public void I_do_not_get_any_window_measured_when_none_is_whitelisted()
    {
        // Arrange
        var (detector, _) = Create();
        FakeWindow[] windows =
        [
            Covering(Editor(1, Left), LeftWorkArea),
            Browser(2, Center, "Mail - Browser"),
            Editor(3, Right),
        ];

        // Act
        detector.Update(SameRules, windows, Start);
        detector.Update(SameRules, windows, Start.AddSeconds(1));

        // Assert
        windows.Sum(w => w.BoundsRequests + w.ShellRequests + w.StyleRequests).Should().Be(0);
    }

    [Fact]
    public void I_do_not_get_windows_measured_for_a_whitelisted_window_on_a_display_paused_already()
    {
        // Arrange (a second player window, under the first one)
        var (detector, _) = Create();
        var first = Player(1, Left);
        var second = Player(2, Left);

        // Act
        var result = detector.Update(SameRules, [first, second], Start);

        // Assert
        result.Monitors.Should().BeEquivalentTo([Left]);
        second.BoundsRequests.Should().Be(0);
        first.BoundsRequests.Should().Be(0);
    }

    // ---- Microsoft Store apps ----

    [Fact]
    public void I_get_a_display_paused_for_a_whitelisted_microsoft_store_app_by_its_own_executable()
    {
        // Arrange (its window is a frame owned by the frame host)
        var (detector, processes) = Create();
        var frame = new FakeWindow(1, FrameHostId, Left, "Movies & TV")
        {
            ResolveAppProcessId = () => StoreAppId,
        };

        // Act
        var result = detector.Update(SameRules, [frame], Start);

        // Assert
        result.Monitors.Should().BeEquivalentTo([Left]);
        processes.Requests.Should().Equal(StoreAppId);
    }

    [Fact]
    public void I_get_a_display_paused_for_a_whitelisted_microsoft_store_app_once_its_window_turns_up()
    {
        // Arrange (the app is still starting: its frame holds no window of its yet)
        var (detector, _) = Create();
        int? appId = null;
        var frame = new FakeWindow(1, FrameHostId, Left, "Movies & TV")
        {
            ResolveAppProcessId = () => appId,
        };

        // Act
        var starting = detector.Update(SameRules, [frame], Start);

        appId = StoreAppId;
        var started = detector.Update(SameRules, [frame], Start.AddSeconds(1));

        // Assert
        starting.IsMatched.Should().BeFalse();
        started.Monitors.Should().BeEquivalentTo([Left]);
    }

    // ---- Applications told by their path ----

    [Fact]
    public void I_get_an_application_matched_by_its_path_written_differently()
    {
        // Act & assert
        SameRules.IsApplicationMatch(@"c:/apps/player/PLAYER.EXE").Should().BeTrue();
        SameRules.IsApplicationMatch(@"C:\Apps\Player\other.exe").Should().BeFalse();
        SameRules.IsApplicationMatch(null).Should().BeFalse();
    }

    [Fact]
    public void I_do_not_get_an_application_that_hides_its_path_matched_by_its_name_alone()
    {
        // Arrange (a process that can't be opened, on a drive that can't be told)
        var (detector, processes) = Create();
        processes.Details[PlayerId] = new ProcessDetails("player.exe", null, null);

        // Act & assert
        detector.Update(SameRules, [Player(1, Left)], Start).IsMatched.Should().BeFalse();
    }
}
