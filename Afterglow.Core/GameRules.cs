using System;
using System.Collections.Generic;
using System.Linq;
using System.Runtime.CompilerServices;

namespace Afterglow.Core;

/// <summary>
/// A running process, as listed by a snapshot of all processes (which doesn't need to open them,
/// so it works for games protected by anti-cheat too).
/// </summary>
/// <param name="ParentProcessId">The process that started it. It may have exited since, and its
/// ID may have been reused by an unrelated process.</param>
/// <param name="ExeFileName">The executable's file name (e.g. <c>game.exe</c>).</param>
/// <param name="StartTime">When it started, if known, to tell a parent from an unrelated process
/// that reused its ID.</param>
public readonly record struct ProcessEntry(
    int ParentProcessId,
    string ExeFileName,
    DateTimeOffset? StartTime = null
);

/// <summary>
/// The processes running at one moment, and which process started which.
/// </summary>
public sealed class ProcessTree(IReadOnlyDictionary<int, ProcessEntry> processes)
{
    // Far deeper than any real launcher chain, as a backstop
    private const int MaxDepth = 32;

    public static ProcessTree Empty { get; } = new(new Dictionary<int, ProcessEntry>());

    public bool TryGet(int processId, out ProcessEntry entry) =>
        processes.TryGetValue(processId, out entry);

    /// <summary>
    /// The processes that started the given one, nearest first. Stops at a parent that has exited,
    /// at a parent that started after its child (its ID was reused by an unrelated process), and
    /// at a process seen before (IDs that loop back, which reused IDs can produce).
    /// </summary>
    public IEnumerable<ProcessEntry> GetAncestors(int processId)
    {
        if (!processes.TryGetValue(processId, out var current))
            yield break;

        var seen = new HashSet<int> { processId };

        for (var depth = 0; depth < MaxDepth; depth++)
        {
            var parentId = current.ParentProcessId;

            // The idle and system processes (0 and 4) aren't anyone's real parent
            if (parentId <= 0 || !seen.Add(parentId))
                yield break;

            if (!processes.TryGetValue(parentId, out var parent))
                yield break;

            if (parent.StartTime > current.StartTime)
                yield break;

            yield return parent;
            current = parent;
        }
    }
}

/// <summary>
/// An application to check for being a game: the process behind the window in focus, or behind
/// a window on screen.
/// </summary>
/// <param name="ExeFileName">The executable's file name, from the process snapshot, if known.</param>
/// <param name="ExecutableFilePath">The executable's full path, or <c>null</c> if it couldn't be
/// looked up (games protected by anti-cheat don't let it be).</param>
public readonly record struct GameCandidate(
    int ProcessId,
    string? ExeFileName,
    string? ExecutableFilePath
);

/// <summary>
/// A path that tells games apart, and where it came from (e.g. <c>Steam</c>, <c>Game Bar</c>).
/// </summary>
public readonly record struct GameLocation(string Path, string Source);

public enum GameMatchKind
{
    None,

    // Recognized by Windows (Game Bar), or listed by a store, by its full path or, if that's
    // hidden, its file name
    KnownGame,

    // Installed in a folder that holds only games (e.g. steamapps\common)
    GameFolder,

    // Started by a game launcher
    Launcher,
}

/// <summary>
/// Whether an application is a game, how that was told, and a short detail for why: the source
/// that knows the game or its folder (e.g. <c>Steam</c>), or the launcher that started it
/// (e.g. <c>steam.exe</c>).
/// </summary>
public readonly record struct GameMatch(GameMatchKind Kind, string? Detail = null)
{
    public bool IsMatched => Kind != GameMatchKind.None;

    public static GameMatch None { get; } = new(GameMatchKind.None);
}

/// <summary>
/// Decides whether an application is a game. In order: what the user said isn't a game, then the
/// built-in list of applications that aren't games, then games that Windows or a store knows by
/// path (or, if the path is hidden, by file name), games in a folder that holds only games, and
/// applications started by a game launcher.
/// </summary>
public sealed class GameRules
{
    /// <summary>
    /// Applications that are never games, even when a store lists them, they're installed with
    /// games, or a launcher starts them: browsers, the shell, launchers and their helpers, crash
    /// reporters, and tools sold on Steam.
    /// </summary>
    public static IReadOnlySet<string> BuiltInNonGames { get; } =
        new HashSet<string>(StringComparer.OrdinalIgnoreCase)
        {
            // Browsers
            "chrome.exe",
            "msedge.exe",
            "firefox.exe",
            "vivaldi.exe",
            "brave.exe",
            "opera.exe",
            "opera_gx.exe",
            // Windows shell and consoles
            "explorer.exe",
            "cmd.exe",
            "conhost.exe",
            "powershell.exe",
            "pwsh.exe",
            "WindowsTerminal.exe",
            "OpenConsole.exe",
            // Hosts other applications' windows (Microsoft Store apps), never a game itself
            "ApplicationFrameHost.exe",
            // Embedded web views (launchers' storefronts) and installers (games' first run)
            "msedgewebview2.exe",
            "msiexec.exe",
            // Launchers themselves
            "steam.exe",
            "EpicGamesLauncher.exe",
            "Battle.net.exe",
            "EADesktop.exe",
            "EABackgroundService.exe",
            "Origin.exe",
            "upc.exe",
            "UbisoftConnect.exe",
            "GalaxyClient.exe",
            "RiotClientServices.exe",
            "RiotClientUx.exe",
            "RiotClientUxRender.exe",
            "XboxPcApp.exe",
            // Third-party launchers and mod managers
            "Playnite.DesktopApp.exe",
            "Playnite.FullscreenApp.exe",
            "ModOrganizer.exe",
            "BsgLauncher.exe",
            "RSI Launcher.exe",
            "HYP.exe",
            // Launcher helpers and game clients' lobbies
            "steamwebhelper.exe",
            "GameOverlayUI.exe",
            "EpicWebHelper.exe",
            "Battle.net Helper.exe",
            "EALocalHostSvc.exe",
            "UplayWebCore.exe",
            "GalaxyClient Helper.exe",
            "LeagueClient.exe",
            "LeagueClientUx.exe",
            "LeagueClientUxRender.exe",
            // Anti-cheat services
            "BEService.exe",
            "EasyAntiCheat.exe",
            "EasyAntiCheat_EOS.exe",
            // Crash reporters
            "steamerrorreporter.exe",
            "steamerrorreporter64.exe",
            "CrashReportClient.exe",
            "UnityCrashHandler32.exe",
            "UnityCrashHandler64.exe",
            "crashpad_handler.exe",
            "BsSndRpt.exe",
            "BsSndRpt64.exe",
            "WerFault.exe",
            "RiotClientCrashHandler.exe",
            // Tools sold on Steam
            "wallpaper32.exe",
            "wallpaper64.exe",
            "LosslessScaling.exe",
            "obs64.exe",
            "obs32.exe",
            "blender.exe",
            "Aseprite.exe",
            "ShareX.exe",
            "Soundpad.exe",
            "BorderlessGaming.exe",
            // A desktop pet that stays on screen, which would keep its display paused for good
            "BongoCat.exe",
        };

    /// <summary>
    /// Launchers, and their background services, whose child processes are games.
    /// </summary>
    public static IReadOnlySet<string> Launchers { get; } =
        new HashSet<string>(StringComparer.OrdinalIgnoreCase)
        {
            "steam.exe",
            "EpicGamesLauncher.exe",
            "Battle.net.exe",
            "EADesktop.exe",
            "EABackgroundService.exe",
            "Origin.exe",
            "upc.exe",
            "UbisoftConnect.exe",
            "GalaxyClient.exe",
            "RiotClientServices.exe",
            "Playnite.DesktopApp.exe",
            "Playnite.FullscreenApp.exe",
            "BsgLauncher.exe",
            "RSI Launcher.exe",
            "HYP.exe",
            "BEService.exe",
        };

    // Each path and name maps to the source that knows it
    private readonly Dictionary<string, string> _knownGamePaths;
    private readonly Dictionary<string, string> _knownGameNames;
    private readonly IReadOnlyList<GameLocation> _gameFolders;
    private readonly NonGameList _nonGames;

    private GameRules(
        Dictionary<string, string> knownGamePaths,
        Dictionary<string, string> knownGameNames,
        IReadOnlyList<GameLocation> gameFolders,
        NonGameList nonGames
    )
    {
        _knownGamePaths = knownGamePaths;
        _knownGameNames = knownGameNames;
        _gameFolders = gameFolders;
        _nonGames = nonGames;
    }

    public static GameRules Empty { get; } = Create(null, null, null);

    /// <param name="knownGames">Full paths of games' executables that Windows (Game Bar) or a
    /// store knows about. When several sources know the same game, the first one is named.</param>
    /// <param name="gameFolders">Folders that hold only games (e.g. Steam's steamapps\common).</param>
    /// <param name="nonGames">What the user said isn't a game: full paths of executables, or bare
    /// file names (when the path couldn't be looked up), which match wherever they are.</param>
    public static GameRules Create(
        IEnumerable<GameLocation>? knownGames,
        IEnumerable<GameLocation>? gameFolders,
        IEnumerable<string?>? nonGames
    )
    {
        var knownGamePaths = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
        var knownGameNames = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
        foreach (var (path, source) in Normalize(knownGames))
        {
            knownGamePaths.TryAdd(path, source);

            // Used only when a game's path is hidden, so that it's still known by its name
            if (GamePaths.GetFileName(path) is { } name && !BuiltInNonGames.Contains(name))
                knownGameNames.TryAdd(name, source);
        }

        return new GameRules(
            knownGamePaths,
            knownGameNames,
            // A drive's root, or a folder as broad as Program Files, would make every
            // application in it a game, whichever store lists it
            Normalize(gameFolders)
                .Where(f => GamePaths.IsSafeGameFolder(f.Path))
                .DistinctBy(f => f.Path, StringComparer.OrdinalIgnoreCase)
                .ToArray(),
            NonGameList.Create(nonGames)
        );
    }

    /// <summary>
    /// Whether the application is a game, and how that was told. The process tree is only asked
    /// for when nothing else settles it, as taking a snapshot of all processes has a cost.
    /// </summary>
    public GameMatch Match(GameCandidate candidate, Func<ProcessTree?>? getProcessTree = null)
    {
        var path = GamePaths.Normalize(candidate.ExecutableFilePath);
        var name = GamePaths.GetFileName(candidate.ExeFileName) ?? GamePaths.GetFileName(path);

        // Nothing to go by
        if (path is null && name is null)
            return GameMatch.None;

        if (IsNonGame(path, name))
            return GameMatch.None;

        if (path is not null)
        {
            if (_knownGamePaths.TryGetValue(path, out var source))
                return new GameMatch(GameMatchKind.KnownGame, source);

            foreach (var folder in _gameFolders)
            {
                if (GamePaths.IsInFolder(path, folder.Path))
                    return new GameMatch(GameMatchKind.GameFolder, folder.Source);
            }
        }
        // Without a path, a game is only known by its name
        else if (_knownGameNames.TryGetValue(name!, out var source))
        {
            return new GameMatch(GameMatchKind.KnownGame, source);
        }

        if (getProcessTree?.Invoke() is { } tree)
        {
            foreach (var ancestor in tree.GetAncestors(candidate.ProcessId))
            {
                if (Launchers.Contains(ancestor.ExeFileName))
                    return new GameMatch(GameMatchKind.Launcher, ancestor.ExeFileName);
            }
        }

        return GameMatch.None;
    }

    private bool IsNonGame(string? path, string? name) =>
        (name is not null && BuiltInNonGames.Contains(name)) || _nonGames.Contains(path, name);

    // Full paths only: a bare file name isn't a path to know a game or a folder by
    private static IEnumerable<GameLocation> Normalize(IEnumerable<GameLocation>? locations) =>
        locations is null
            ? []
            : locations
                .Select(l => (Path: GamePaths.Normalize(l.Path), l.Source))
                .Where(l => l.Path is not null && GamePaths.IsPath(l.Path))
                .Select(l => new GameLocation(
                    l.Path!,
                    string.IsNullOrWhiteSpace(l.Source) ? "Unknown" : l.Source.Trim()
                ));
}

/// <summary>
/// What the user said isn't a game: full paths of executables, or bare file names (for games
/// that hid their path), which match wherever they are. A game that hides its path matches what
/// was said about it by path through its file name. Shared by the rules and the history of
/// detections, so that both tell the same applications apart the same way.
/// </summary>
public sealed class NonGameList
{
    // Lists from the settings are only replaced, never changed, so each is matched once
    private static readonly ConditionalWeakTable<IReadOnlyList<string>, NonGameList> Cache = [];

    private readonly HashSet<string> _paths;
    private readonly HashSet<string> _names;
    private readonly HashSet<string> _pathFileNames;

    private NonGameList(HashSet<string> paths, HashSet<string> names)
    {
        _paths = paths;
        _names = names;
        _pathFileNames = new HashSet<string>(
            paths.Select(GamePaths.GetFileName).OfType<string>(),
            StringComparer.OrdinalIgnoreCase
        );
    }

    public static NonGameList Empty { get; } = Create(null);

    public static NonGameList Create(IEnumerable<string?>? entries)
    {
        var paths = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        var names = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        foreach (var entry in entries?.Select(GamePaths.Normalize).OfType<string>() ?? [])
        {
            if (GamePaths.IsPath(entry))
                paths.Add(entry);
            else
                names.Add(entry);
        }

        return new NonGameList(paths, names);
    }

    /// <summary>
    /// The list for the given entries, made once for each list (which is never changed).
    /// </summary>
    public static NonGameList Of(IReadOnlyList<string>? entries) =>
        entries is null ? Empty : Cache.GetValue(entries, e => Create(e));

    /// <summary>
    /// Whether the user said the application isn't a game, by its executable's full path (if
    /// known) and its file name.
    /// </summary>
    public bool Contains(string? executableFilePath, string? exeFileName)
    {
        var path = GamePaths.Normalize(executableFilePath);
        var name = GamePaths.GetFileName(exeFileName) ?? GamePaths.GetFileName(path);

        if (name is not null && _names.Contains(name))
            return true;

        if (path is not null)
            return _paths.Contains(path);

        // The path is hidden, so what the user said by path counts by the file name
        return name is not null && _pathFileNames.Contains(name);
    }

    public bool Contains(GameDetection detection) =>
        Contains(detection.ExecutableFilePath, detection.ExeFileName);
}
