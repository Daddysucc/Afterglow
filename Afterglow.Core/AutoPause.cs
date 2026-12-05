using System;
using System.Collections.Generic;
using System.Linq;

namespace Afterglow.Core;

public enum PauseReason
{
    None,
    RemoteStreaming,
    ScreenLocked,
    FullScreen,
    Whitelist,
    Game,
}

/// <summary>
/// Conditions observed on the system.
/// </summary>
/// <param name="FullScreenMonitor">Identifier of the display running a fullscreen foreground application, if any.</param>
/// <param name="IsWhitelistMatched">Whether a whitelisted window counts: one that belongs to a whitelisted application, or has a whitelisted title.</param>
/// <param name="WhitelistedMonitors">Identifiers of the displays that show whitelisted windows, if known.</param>
/// <param name="ConnectedMonitors">Identifiers of all connected displays, to tell when all of them are paused.</param>
/// <param name="IsGameMatched">Whether a game counts right now: the window in focus is a game (or a
/// game was in focus last, and focus is somewhere that can't be judged), or, when games pause
/// displays on their own, a game's window is on screen, whether or not it's in focus.</param>
/// <param name="GameMonitors">Identifiers of the displays that show games, if known.</param>
public readonly record struct AutoPauseConditions(
    bool IsRemoteStreamingActive,
    bool IsScreenLocked,
    string? FullScreenMonitor,
    bool IsWhitelistMatched,
    IReadOnlyCollection<string>? WhitelistedMonitors = null,
    IReadOnlyCollection<string>? ConnectedMonitors = null,
    bool IsGameMatched = false,
    IReadOnlyCollection<string>? GameMonitors = null
);

public readonly record struct AutoPauseSettings(
    bool IsStreamingAutoPauseEnabled,
    bool IsPauseWhenScreenLockedEnabled,
    bool IsPauseWhenFullScreenEnabled,
    bool IsPerMonitorFullScreenPauseEnabled,
    bool IsApplicationWhitelistEnabled,
    bool IsPerMonitorWhitelistPauseEnabled = false,
    bool IsPauseWhenGamingEnabled = false,
    bool IsPerMonitorGamePauseEnabled = false
)
{
    /// <summary>
    /// Whether the fullscreen check needs the foreground application looked up at all (which
    /// involves opening its process). The whitelist and game detection look at windows on their
    /// own, opening processes only when they need to, so neither of them turns this on.
    /// </summary>
    public bool IsForegroundApplicationNeeded => IsPauseWhenFullScreenEnabled;
}

/// <param name="Reason">Why all displays are paused, if they are.</param>
/// <param name="PausedMonitors">Displays that are paused on their own, while the others are not.</param>
public readonly record struct AutoPauseState(
    PauseReason Reason,
    IReadOnlyCollection<string>? PausedMonitors = null
)
{
    public bool IsGloballyPaused => Reason != PauseReason.None;

    // Whether any display is paused, on its own or along with all the others
    public bool IsAnyMonitorPaused => IsGloballyPaused || PausedMonitors is { Count: > 0 };

    public bool IsMonitorPaused(string monitor) =>
        IsGloballyPaused
        || PausedMonitors?.Contains(monitor, StringComparer.OrdinalIgnoreCase) == true;

    public static AutoPauseState None { get; } = new(PauseReason.None);
}

public static class AutoPause
{
    /// <summary>
    /// Determines which displays should be paused. Global reasons take precedence, in order:
    /// remote streaming, locked screen, fullscreen application (unless paused per display), games
    /// (unless paused per display), whitelisted window in focus (unless paused per display).
    /// Otherwise, the display running a fullscreen application, the displays showing games and
    /// the displays showing whitelisted windows are paused on their own, all at once. When that
    /// adds up to every connected display, all displays are paused.
    /// </summary>
    public static AutoPauseState Evaluate(
        AutoPauseConditions conditions,
        AutoPauseSettings settings
    )
    {
        if (settings.IsStreamingAutoPauseEnabled && conditions.IsRemoteStreamingActive)
            return new AutoPauseState(PauseReason.RemoteStreaming);

        if (settings.IsPauseWhenScreenLockedEnabled && conditions.IsScreenLocked)
            return new AutoPauseState(PauseReason.ScreenLocked);

        var isFullScreen =
            settings.IsPauseWhenFullScreenEnabled && conditions.FullScreenMonitor is not null;

        if (isFullScreen && !settings.IsPerMonitorFullScreenPauseEnabled)
            return new AutoPauseState(PauseReason.FullScreen);

        var isGame = settings.IsPauseWhenGamingEnabled && conditions.IsGameMatched;

        // Without knowing which displays show games, all of them are paused
        if (
            isGame
            && (
                !settings.IsPerMonitorGamePauseEnabled
                || conditions.GameMonitors is not { Count: > 0 }
            )
        )
        {
            return new AutoPauseState(PauseReason.Game);
        }

        var isWhitelisted = settings.IsApplicationWhitelistEnabled && conditions.IsWhitelistMatched;

        // Without knowing which displays show whitelisted windows, all of them are paused
        if (
            isWhitelisted
            && (
                !settings.IsPerMonitorWhitelistPauseEnabled
                || conditions.WhitelistedMonitors is not { Count: > 0 }
            )
        )
        {
            return new AutoPauseState(PauseReason.Whitelist);
        }

        var pausedMonitors = new HashSet<string>(StringComparer.OrdinalIgnoreCase);

        if (isFullScreen)
            pausedMonitors.Add(conditions.FullScreenMonitor!);

        if (isGame)
            pausedMonitors.UnionWith(conditions.GameMonitors!);

        if (isWhitelisted)
            pausedMonitors.UnionWith(conditions.WhitelistedMonitors!);

        if (pausedMonitors.Count == 0)
            return AutoPauseState.None;

        // Every display is paused anyway
        if (
            conditions.ConnectedMonitors is { Count: > 0 } connectedMonitors
            && connectedMonitors.All(pausedMonitors.Contains)
        )
        {
            return new AutoPauseState(
                isFullScreen ? PauseReason.FullScreen
                : isGame ? PauseReason.Game
                : PauseReason.Whitelist
            );
        }

        return new AutoPauseState(PauseReason.None, pausedMonitors);
    }
}
