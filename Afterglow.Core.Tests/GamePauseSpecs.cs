using Afterglow.Core;
using AwesomeAssertions;
using Xunit;

namespace Afterglow.Core.Tests;

public class GamePauseSpecs
{
    private const string Left = @"\\.\DISPLAY1";
    private const string Center = @"\\.\DISPLAY2";
    private const string Right = @"\\.\DISPLAY3";

    private static readonly string[] ConnectedMonitors = [Left, Center, Right];

    private static AutoPauseSettings Settings(
        bool isPerMonitorGamePauseEnabled = false,
        bool isPerMonitorFullScreenPauseEnabled = true,
        bool isPerMonitorWhitelistPauseEnabled = true,
        bool isPauseWhenGamingEnabled = true
    ) =>
        new(
            IsStreamingAutoPauseEnabled: true,
            IsPauseWhenScreenLockedEnabled: true,
            IsPauseWhenFullScreenEnabled: true,
            isPerMonitorFullScreenPauseEnabled,
            IsApplicationWhitelistEnabled: true,
            isPerMonitorWhitelistPauseEnabled,
            isPauseWhenGamingEnabled,
            isPerMonitorGamePauseEnabled
        );

    private static AutoPauseConditions Conditions(
        bool isGameMatched = true,
        string? gameMonitor = Center,
        string[]? gameMonitors = null,
        string? fullScreenMonitor = null,
        string? whitelistedMonitor = null,
        bool isRemoteStreamingActive = false,
        bool isScreenLocked = false
    ) =>
        new(
            isRemoteStreamingActive,
            isScreenLocked,
            fullScreenMonitor,
            IsWhitelistMatched: whitelistedMonitor is not null,
            whitelistedMonitor is null ? null : [whitelistedMonitor],
            ConnectedMonitors,
            isGameMatched,
            gameMonitors ?? (gameMonitor is null ? null : [gameMonitor])
        );

    [Fact]
    public void I_can_get_every_display_paused_while_a_game_is_in_focus()
    {
        // Act
        var state = AutoPause.Evaluate(Conditions(), Settings());

        // Assert
        state.Should().Be(new AutoPauseState(PauseReason.Game));
        state.IsMonitorPaused(Left).Should().BeTrue();
    }

    [Fact]
    public void I_do_not_get_displays_paused_for_a_game_when_that_is_turned_off()
    {
        // Act
        var state = AutoPause.Evaluate(Conditions(), Settings(isPauseWhenGamingEnabled: false));

        // Assert
        state.Should().Be(AutoPauseState.None);
    }

    [Fact]
    public void I_do_not_get_displays_paused_for_a_game_by_default()
    {
        // Arrange
        var settings = new AutoPauseSettings(true, true, true, true, true, true);

        // Act
        var state = AutoPause.Evaluate(Conditions(), settings);

        // Assert
        state.Should().Be(AutoPauseState.None);
        settings.IsPauseWhenGamingEnabled.Should().BeFalse();
        settings.IsPerMonitorGamePauseEnabled.Should().BeFalse();
    }

    [Fact]
    public void I_do_not_get_displays_paused_when_no_game_is_matched()
    {
        // Act
        var state = AutoPause.Evaluate(Conditions(isGameMatched: false), Settings());

        // Assert
        state.Should().Be(AutoPauseState.None);
    }

    [Fact]
    public void I_get_conditions_without_a_game_by_default()
    {
        // Act
        var conditions = new AutoPauseConditions(false, false, null, false);

        // Assert
        conditions.IsGameMatched.Should().BeFalse();
        conditions.GameMonitors.Should().BeNull();
    }

    // ---- Precedence ----

    [Fact]
    public void I_get_displays_paused_for_remote_streaming_or_a_locked_screen_ahead_of_a_game()
    {
        // Act
        var streaming = AutoPause.Evaluate(
            Conditions(isRemoteStreamingActive: true, isScreenLocked: true),
            Settings()
        );
        var locked = AutoPause.Evaluate(Conditions(isScreenLocked: true), Settings());

        // Assert
        streaming.Reason.Should().Be(PauseReason.RemoteStreaming);
        locked.Reason.Should().Be(PauseReason.ScreenLocked);
    }

    [Fact]
    public void I_get_displays_paused_for_a_fullscreen_application_ahead_of_a_game()
    {
        // Act
        var state = AutoPause.Evaluate(
            Conditions(fullScreenMonitor: Left),
            Settings(isPerMonitorFullScreenPauseEnabled: false)
        );

        // Assert
        state.Should().Be(new AutoPauseState(PauseReason.FullScreen));
    }

    [Fact]
    public void I_get_displays_paused_for_a_game_ahead_of_a_whitelisted_window()
    {
        // Act
        var state = AutoPause.Evaluate(
            Conditions(whitelistedMonitor: Left),
            Settings(isPerMonitorWhitelistPauseEnabled: false)
        );

        // Assert
        state.Should().Be(new AutoPauseState(PauseReason.Game));
    }

    [Fact]
    public void I_get_every_display_paused_for_a_game_when_fullscreen_applications_pause_displays_on_their_own()
    {
        // Act
        var state = AutoPause.Evaluate(Conditions(fullScreenMonitor: Left), Settings());

        // Assert
        state.Should().Be(new AutoPauseState(PauseReason.Game));
    }

    [Fact]
    public void I_still_get_a_whitelisted_application_paused_when_it_is_not_a_game()
    {
        // Arrange (e.g. a browser, which is never a game, or one the user said isn't)
        var conditions = Conditions(isGameMatched: false, gameMonitor: null) with
        {
            IsWhitelistMatched = true,
        };

        // Act
        var state = AutoPause.Evaluate(
            conditions,
            Settings(isPerMonitorWhitelistPauseEnabled: false)
        );

        // Assert
        state.Should().Be(new AutoPauseState(PauseReason.Whitelist));
    }

    // ---- Per display ----

    [Fact]
    public void I_can_get_only_the_display_that_shows_a_game_paused()
    {
        // Act
        var state = AutoPause.Evaluate(Conditions(), Settings(isPerMonitorGamePauseEnabled: true));

        // Assert
        state.IsGloballyPaused.Should().BeFalse();
        state.PausedMonitors.Should().BeEquivalentTo([Center]);
        state.IsMonitorPaused(Center).Should().BeTrue();
        state.IsMonitorPaused(Left).Should().BeFalse();
    }

    [Fact]
    public void I_get_every_display_paused_for_a_game_when_the_display_that_shows_it_is_unknown()
    {
        // Act
        var state = AutoPause.Evaluate(
            Conditions(gameMonitor: null),
            Settings(isPerMonitorGamePauseEnabled: true)
        );

        // Assert
        state.Should().Be(new AutoPauseState(PauseReason.Game));
    }

    [Fact]
    public void I_can_get_the_displays_of_a_game_a_fullscreen_application_and_a_whitelisted_window_paused_together()
    {
        // Act
        var state = AutoPause.Evaluate(
            Conditions(gameMonitor: Center, fullScreenMonitor: Left),
            Settings(isPerMonitorGamePauseEnabled: true)
        );

        // Assert
        state.IsGloballyPaused.Should().BeFalse();
        state.PausedMonitors.Should().BeEquivalentTo([Left, Center]);
    }

    [Fact]
    public void I_get_a_display_paused_once_when_a_game_and_a_whitelisted_window_share_it()
    {
        // Act
        var state = AutoPause.Evaluate(
            Conditions(gameMonitor: Center, whitelistedMonitor: Center.ToLowerInvariant()),
            Settings(isPerMonitorGamePauseEnabled: true)
        );

        // Assert
        state.PausedMonitors.Should().HaveCount(1);
        state.IsMonitorPaused(Center).Should().BeTrue();
    }

    [Fact]
    public void I_get_every_display_paused_for_a_game_when_that_covers_all_of_them()
    {
        // Act
        var state = AutoPause.Evaluate(
            Conditions(gameMonitor: Center, whitelistedMonitor: Left) with
            {
                ConnectedMonitors = [Left, Center],
            },
            Settings(isPerMonitorGamePauseEnabled: true)
        );

        // Assert
        state.Should().Be(new AutoPauseState(PauseReason.Game));
    }

    [Fact]
    public void I_get_every_display_paused_for_a_fullscreen_application_when_it_and_a_game_cover_all_of_them()
    {
        // Act
        var state = AutoPause.Evaluate(
            Conditions(gameMonitor: Center, fullScreenMonitor: Left) with
            {
                ConnectedMonitors = [Left, Center],
            },
            Settings(isPerMonitorGamePauseEnabled: true)
        );

        // Assert
        state.Should().Be(new AutoPauseState(PauseReason.FullScreen));
    }

    [Fact]
    public void I_can_get_the_displays_of_two_games_paused_on_their_own()
    {
        // Act
        var state = AutoPause.Evaluate(
            Conditions(gameMonitors: [Left, Right]),
            Settings(isPerMonitorGamePauseEnabled: true)
        );

        // Assert
        state.IsGloballyPaused.Should().BeFalse();
        state.PausedMonitors.Should().BeEquivalentTo([Left, Right]);
        state.IsMonitorPaused(Center).Should().BeFalse();
    }

    [Fact]
    public void I_get_every_display_paused_when_games_cover_all_of_them()
    {
        // Act
        var state = AutoPause.Evaluate(
            Conditions(gameMonitors: [Left, Center, Right.ToLowerInvariant()]),
            Settings(isPerMonitorGamePauseEnabled: true)
        );

        // Assert
        state.Should().Be(new AutoPauseState(PauseReason.Game));
    }

    [Fact]
    public void I_get_every_display_paused_for_a_game_when_no_display_showing_it_is_known()
    {
        // Act
        var state = AutoPause.Evaluate(
            Conditions(gameMonitors: []),
            Settings(isPerMonitorGamePauseEnabled: true)
        );

        // Assert
        state.Should().Be(new AutoPauseState(PauseReason.Game));
    }

    // ---- Efficiency ----

    // Game detection looks processes up on its own, so it doesn't make the fullscreen check run
    [Theory]
    [InlineData(false, false, false)]
    [InlineData(true, false, true)]
    [InlineData(false, true, false)]
    [InlineData(true, true, true)]
    public void I_do_not_get_the_foreground_application_looked_up_for_the_fullscreen_check_when_only_games_pause(
        bool isPauseWhenFullScreenEnabled,
        bool isPauseWhenGamingEnabled,
        bool expected
    )
    {
        // Arrange
        var settings = new AutoPauseSettings(
            IsStreamingAutoPauseEnabled: true,
            IsPauseWhenScreenLockedEnabled: true,
            isPauseWhenFullScreenEnabled,
            IsPerMonitorFullScreenPauseEnabled: true,
            IsApplicationWhitelistEnabled: true,
            IsPauseWhenGamingEnabled: isPauseWhenGamingEnabled
        );

        // Act & assert
        settings.IsForegroundApplicationNeeded.Should().Be(expected);
    }
}
