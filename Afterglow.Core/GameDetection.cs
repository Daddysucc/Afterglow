using System;
using System.Collections.Generic;
using System.Linq;

namespace Afterglow.Core;

/// <summary>
/// What can be learned about a process without reading its memory: its full path and start time
/// (only when it can be opened just to query limited information, which games protected by
/// anti-cheat refuse), and otherwise its file name.
/// </summary>
public readonly record struct ProcessDetails(
    string? ExeFileName,
    string? ExecutableFilePath,
    DateTimeOffset? StartTime
)
{
    public string? FileName =>
        GamePaths.GetFileName(ExeFileName) ?? GamePaths.GetFileName(ExecutableFilePath);

    // Whether there's anything to judge the process by
    public bool IsKnown => FileName is not null;

    /// <summary>
    /// Whether these are the details of the same process as the other ones, rather than of an
    /// unrelated process that was given the same ID after the first one exited. Start times
    /// settle it when both are known; otherwise the file names have to match.
    /// </summary>
    public bool IsSameProcessAs(ProcessDetails other)
    {
        var name = FileName;
        var otherName = other.FileName;
        var isSameName =
            name is not null
            && otherName is not null
            && string.Equals(name, otherName, StringComparison.OrdinalIgnoreCase);

        if (StartTime is { } startTime && other.StartTime is { } otherStartTime)
            return startTime == otherStartTime && (isSameName || name is null || otherName is null);

        return isSameName;
    }
}

/// <summary>
/// Remembers whether each process is a game, so that a process is only judged (and the process
/// tree only taken) the first time it's seen. A remembered result is dropped when the process ID
/// turns out to belong to a different process, or when the rules change.
/// </summary>
public sealed class GameProcessCache
{
    // Far more processes than are ever looked at, as a backstop against growing without end
    private const int MaxEntries = 512;

    private readonly Dictionary<int, (ProcessDetails Details, GameMatch Match)> _entries = [];
    private GameRules? _rules;

    public int Count => _entries.Count;

    public bool TryGet(GameRules rules, int processId, ProcessDetails current, out GameMatch match)
    {
        match = GameMatch.None;

        if (!ReferenceEquals(rules, _rules))
        {
            _entries.Clear();
            _rules = rules;
            return false;
        }

        if (!_entries.TryGetValue(processId, out var entry))
            return false;

        // The ID was reused by another process since
        if (!entry.Details.IsSameProcessAs(current))
        {
            _entries.Remove(processId);
            return false;
        }

        match = entry.Match;
        return true;
    }

    public void Set(GameRules rules, int processId, ProcessDetails details, GameMatch match)
    {
        if (!ReferenceEquals(rules, _rules))
        {
            _entries.Clear();
            _rules = rules;
        }

        if (_entries.Count >= MaxEntries && !_entries.ContainsKey(processId))
            _entries.Clear();

        _entries[processId] = (details, match);
    }

    public void Clear()
    {
        _entries.Clear();
        _rules = null;
    }
}

/// <summary>
/// Microsoft Store apps' windows are frames owned by <c>ApplicationFrameHost.exe</c>, with the
/// app's own window (a <c>Windows.UI.Core.CoreWindow</c>, owned by the app's process) inside.
/// </summary>
public static class UwpWindows
{
    public const string FrameClassName = "ApplicationFrameWindow";
    public const string CoreWindowClassName = "Windows.UI.Core.CoreWindow";

    public static bool IsFrame(string? className) =>
        string.Equals(className, FrameClassName, StringComparison.OrdinalIgnoreCase);

    /// <summary>
    /// The app's process behind a frame, from the frame's child windows (their class names and
    /// owning processes), or <c>null</c> if it can't be found: the app's window isn't there (yet,
    /// or any more, while the app starts or closes), or it belongs to the frame host itself.
    /// </summary>
    public static int? ResolveAppProcessId(
        int frameProcessId,
        IEnumerable<(string? ClassName, int ProcessId)>? children
    )
    {
        if (children is null)
            return null;

        foreach (var (className, processId) in children)
        {
            // A window that's closing no longer reports its process
            if (processId <= 0 || processId == frameProcessId)
                continue;

            if (string.Equals(className, CoreWindowClassName, StringComparison.OrdinalIgnoreCase))
                return processId;
        }

        return null;
    }
}

/// <summary>
/// A game that was detected: its window's title, its executable, and why it counts as a game.
/// </summary>
/// <param name="ExecutableFilePath">The normalized full path, or <c>null</c> if the game hides it.</param>
/// <param name="Detail">The source that knows it (e.g. <c>Game Bar</c>, <c>Steam</c>), or the
/// launcher that started it (e.g. <c>steam.exe</c>).</param>
public sealed record GameDetection(
    string? Title,
    string ExeFileName,
    string? ExecutableFilePath,
    GameMatchKind Kind,
    string? Detail,
    DateTimeOffset LastSeen
)
{
    /// <summary>
    /// What tells games apart in the history, and what "Not a game" is said about: the full path,
    /// or the file name if the path is hidden.
    /// </summary>
    public string Key => ExecutableFilePath ?? ExeFileName;
}

/// <summary>
/// The games detected most recently, newest first, each once (by full path, or file name when
/// the path is hidden). Detecting a game again moves it to the top. Kept in memory only.
/// Safe to use from several threads.
/// </summary>
/// <param name="isHidden">Tells a game that's left out of the list for now (one said not to be
/// a game). It keeps its place, and shows there again once it isn't hidden any more; only games
/// that show count towards the capacity.</param>
public sealed class RecentGameDetections(
    int capacity = 10,
    Func<GameDetection, bool>? isHidden = null
)
{
    // Games that show, and those hidden among them, together: a backstop for when many are
    // hidden while few show
    public const int MaxEntries = 30;

    private readonly System.Threading.Lock _lock = new();
    private readonly List<GameDetection> _items = [];

    public int Capacity { get; } = capacity > 0 ? capacity : 1;

    // Raised when games are added, moved to the top, given a title they lacked, or removed (not
    // when only a time changes)
    public event EventHandler? Changed;

    // The games that show, newest first
    public IReadOnlyList<GameDetection> Items
    {
        get
        {
            using (_lock.EnterScope())
                return _items.Where(i => !IsHidden(i)).Take(Capacity).ToArray();
        }
    }

    // How many games are kept, hidden ones included (to check that it never grows past the
    // maximum)
    public int EntryCount
    {
        get
        {
            using (_lock.EnterScope())
                return _items.Count;
        }
    }

    private bool IsHidden(GameDetection detection) => isHidden?.Invoke(detection) == true;

    /// <summary>
    /// Puts the game at the top, and returns it as it's kept: with the title it had before, if
    /// its window has none right now.
    /// </summary>
    public GameDetection Record(GameDetection detection)
    {
        using (_lock.EnterScope())
        {
            var index = IndexOf(detection.Key);
            if (index >= 0)
            {
                if (detection.Title is null && _items[index].Title is { } title)
                    detection = detection with { Title = title };

                _items.RemoveAt(index);
            }

            _items.Insert(0, detection);

            // Past the last game that shows, hidden ones could never show again in their place
            var shown = 0;
            for (var i = 0; i < _items.Count; i++)
            {
                if (IsHidden(_items[i]) || ++shown < Capacity)
                    continue;

                _items.RemoveRange(i + 1, _items.Count - i - 1);
                break;
            }

            // The oldest hidden games make room first
            for (var i = _items.Count - 1; i >= 0 && _items.Count > MaxEntries; i--)
            {
                if (IsHidden(_items[i]))
                    _items.RemoveAt(i);
            }

            // (only if more games show than can be kept, i.e. a capacity above the maximum)
            if (_items.Count > MaxEntries)
                _items.RemoveRange(MaxEntries, _items.Count - MaxEntries);
        }

        Changed?.Invoke(this, EventArgs.Empty);
        return detection;
    }

    /// <summary>
    /// Updates when a game was last seen, without moving it.
    /// </summary>
    public void Touch(string key, DateTimeOffset lastSeen)
    {
        using (_lock.EnterScope())
        {
            var index = IndexOf(key);
            if (index >= 0 && _items[index].LastSeen < lastSeen)
                _items[index] = _items[index] with { LastSeen = lastSeen };
        }
    }

    /// <summary>
    /// Gives a game the title its window lacked when it was detected (games often show their
    /// window before they name it), without moving it. A title it already has is kept.
    /// </summary>
    public void SetMissingTitle(string key, string title)
    {
        if (string.IsNullOrWhiteSpace(title))
            return;

        bool isChanged;
        using (_lock.EnterScope())
        {
            var index = IndexOf(key);
            isChanged = index >= 0 && _items[index].Title is null;
            if (isChanged)
                _items[index] = _items[index] with { Title = title };
        }

        if (isChanged)
            Changed?.Invoke(this, EventArgs.Empty);
    }

    public bool Remove(string key)
    {
        bool isRemoved;
        using (_lock.EnterScope())
        {
            var index = IndexOf(key);
            isRemoved = index >= 0;
            if (isRemoved)
                _items.RemoveAt(index);
        }

        if (isRemoved)
            Changed?.Invoke(this, EventArgs.Empty);

        return isRemoved;
    }

    private int IndexOf(string key) =>
        _items.FindIndex(i => string.Equals(i.Key, key, StringComparison.OrdinalIgnoreCase));
}

/// <summary>
/// A top-level window, as looked at by game detection. Its details are only looked up when
/// asked for.
/// </summary>
public interface IGameWindow
{
    nint Handle { get; }

    // The process and thread that own the window, as Windows reports them (cheap). For a
    // Microsoft Store app, that's the frame host, not the app.
    int ProcessId { get; }

    int ThreadId { get; }

    /// <summary>
    /// The process to judge: the window's own, or, for a Microsoft Store app's frame, the app's.
    /// <c>null</c> if it can't be found (e.g. the app is starting or closing).
    /// </summary>
    int? TryResolveAppProcessId();

    string? TryGetTitle();

    // The display that shows most of the window, or null if it's off screen
    string? TryGetMonitor();

    // Whether the window still exists and is on screen: visible, not minimized, not cloaked
    bool IsShown();

    // What the window draws on screen (without invisible borders), or null if unknown
    ScreenRect? TryGetBounds();

    // The bounds of the display that shows most of the window, or null if it's off screen
    ScreenRect? TryGetMonitorBounds();

    // What tells whether the window may let what's below it show through (overlays)
    CoverStyle GetCoverStyle();

    // Whether it's part of the shell (the desktop, the taskbar), which never hides a game
    bool IsShellWindow();
}

/// <summary>
/// The system, as game detection sees it. Only reads metadata that Windows hands out freely:
/// windows, process IDs and names, and (where allowed) limited process information.
/// </summary>
public interface IGameEnvironment
{
    /// <summary>
    /// The window in focus, or <c>null</c> if it can't be judged: there's none, or it's part of
    /// the shell (e.g. the taskbar), or one of this app's own windows.
    /// </summary>
    IGameWindow? TryGetForegroundWindow();

    /// <summary>
    /// The visible top-level windows of other applications, which might show games.
    /// </summary>
    IEnumerable<IGameWindow> GetVisibleWindows();

    ProcessDetails GetProcessDetails(int processId);

    /// <summary>
    /// A snapshot of all processes and their parents, with start times filled in where they can
    /// be, along the given process's line of ancestors. <c>null</c> if it can't be taken.
    /// </summary>
    /// <summary>
    /// Every running process, with its parent and its executable's file name (without start
    /// times), or <c>null</c> if they can't be listed. Taken at most once per update.
    /// </summary>
    IReadOnlyDictionary<int, ProcessEntry>? TryListProcesses();

    /// <summary>
    /// When a process started, if it allows that much to be known about it.
    /// </summary>
    DateTimeOffset? TryGetStartTime(int processId);
}

/// <param name="IsMatched">Whether a game counts right now.</param>
/// <param name="Monitors">The displays that show games (when they pause displays on their own),
/// or <c>null</c> when every display is paused for the game in focus.</param>
/// <param name="Games">The games that count right now.</param>
public sealed record GameDetectionResult(
    bool IsMatched,
    IReadOnlyCollection<string>? Monitors,
    IReadOnlyList<GameDetection> Games
)
{
    public static GameDetectionResult None { get; } = new(false, null, []);
}

/// <summary>
/// When to read the game stores again: right away the first time, and after that only when a
/// window not seen before turns up (e.g. a game that was just installed) and the last read is
/// old enough. Nothing is read while the same windows stay on screen.
/// </summary>
public static class GameSourceSchedule
{
    public static readonly TimeSpan RefreshInterval = TimeSpan.FromMinutes(5);

    public static bool IsDue(
        DateTimeOffset? loadedAt,
        bool isNewWindowJudged,
        DateTimeOffset now
    ) => loadedAt is not { } at || isNewWindowJudged && (now - at).Duration() >= RefreshInterval;
}

/// <summary>
/// Finds games on screen. With every display paused at once, only the window in focus counts:
/// a window that can't be judged (the taskbar, this app) keeps the previous result for as long as
/// the game's window is still on screen. With displays paused on their own, every game window on
/// screen counts, in focus or not, so that the displays showing games stay paused while another
/// display is used; minimizing or closing a game lifts it. Each window and process is only
/// judged when it's first seen.
/// </summary>
public sealed class GameDetector(IGameEnvironment environment, RecentGameDetections recent)
{
    // A backstop against the window cache growing without end while only the focus is followed
    private const int MaxCachedWindows = 256;

    // A window shown on screen whose app can't be found yet (e.g. a Microsoft Store frame while
    // its app starts) is tried at every update this many times, then only every so often
    public const int MaxQuickAttempts = 3;
    public static readonly TimeSpan RetryInterval = TimeSpan.FromSeconds(10);

    private readonly GameProcessCache _processCache = new();
    private readonly Dictionary<WindowKey, Judgement> _windowCache = [];
    private readonly Dictionary<WindowKey, (int Attempts, DateTimeOffset RetryAt)> _unresolved = [];

    // Whether a window is part of the shell, by its class, which never changes
    private readonly Dictionary<WindowKey, bool> _shellWindows = [];

    // Processes listed for this update, shared by every window judged in it
    private SharedProcessTree? _processTree;

    private GameRules? _rules;
    private bool? _isPerMonitor;

    // Global mode: the game window in focus last
    private (IGameWindow Window, WindowKey Key, GameDetection Detection)? _focusedGame;

    // Per-display mode: the game windows on screen at the last update
    private Dictionary<WindowKey, GameDetection> _shownGames = [];

    public RecentGameDetections Recent { get; } = recent;

    // How many windows are remembered (to check that the cache doesn't grow without end)
    public int CachedWindowCount => _windowCache.Count;

    // How many windows were judged (not counting those remembered), so that what's only worth
    // doing when something new turns up (e.g. reading the stores again) can wait for it
    public int JudgedWindowCount { get; private set; }

    public GameDetectionResult Update(GameRules rules, bool isPerMonitor, DateTimeOffset now)
    {
        // Processes are listed afresh for each update, and only if a window needs them
        _processTree = null;

        var isRulesChanged = !ReferenceEquals(rules, _rules);
        if (isRulesChanged)
        {
            _windowCache.Clear();
            _unresolved.Clear();
            _rules = rules;
        }

        if (_isPerMonitor != isPerMonitor)
        {
            _focusedGame = null;
            _shownGames = [];
            _isPerMonitor = isPerMonitor;
        }

        return isPerMonitor
            ? UpdateShownGames(rules, now)
            : UpdateFocusedGame(rules, isRulesChanged, now);
    }

    /// <summary>
    /// Forgets the games being followed and what's known about windows and processes (but not
    /// the history), e.g. when detection is turned off.
    /// </summary>
    public void Reset()
    {
        _windowCache.Clear();
        _unresolved.Clear();
        _shellWindows.Clear();
        _processCache.Clear();
        _processTree = null;
        _focusedGame = null;
        _shownGames = [];
        _rules = null;
        _isPerMonitor = null;
    }

    private GameDetectionResult UpdateFocusedGame(
        GameRules rules,
        bool isRulesChanged,
        DateTimeOffset now
    )
    {
        var window = environment.TryGetForegroundWindow();

        if (window is null)
        {
            // Kept while the game is still on screen, and still a game under the current rules
            if (_focusedGame is { } focused)
            {
                if (!focused.Window.IsShown())
                    _focusedGame = null;
                else if (
                    isRulesChanged && Judge(rules, focused.Window, now) is not { IsGame: true }
                )
                {
                    _focusedGame = null;
                }
            }
        }
        else
        {
            var key = WindowKey.Of(window);
            var judgement = Judge(rules, window, now);

            if (judgement is { IsGame: true } game)
            {
                if (_focusedGame is { } focused && focused.Key == key)
                {
                    _focusedGame = focused with
                    {
                        Detection = Refresh(window, focused.Detection, now),
                    };
                }
                else
                {
                    var detection = Recent.Record(game.ToDetection(window.TryGetTitle(), now));
                    _focusedGame = (window, key, detection);
                }
            }
            else
            {
                _focusedGame = null;
            }

            if (_windowCache.Count > MaxCachedWindows)
                _windowCache.Clear();

            if (_unresolved.Count > MaxCachedWindows)
                _unresolved.Clear();
        }

        return _focusedGame is { } current
            ? new GameDetectionResult(true, null, [current.Detection])
            : GameDetectionResult.None;
    }

    private GameDetectionResult UpdateShownGames(GameRules rules, DateTimeOffset now)
    {
        var seen = new HashSet<WindowKey>();
        var shownGames = new Dictionary<WindowKey, GameDetection>();
        var monitors = new HashSet<string>(StringComparer.OrdinalIgnoreCase);

        // Windows come front to back, so those passed already are the ones above the next
        var above = new List<(IGameWindow Window, WindowKey Key)>();
        var covers = new Dictionary<WindowKey, Cover>();

        foreach (var window in environment.GetVisibleWindows())
        {
            var key = WindowKey.Of(window);
            seen.Add(key);

            var shown = TryGetShownGame(rules, window, key, above, covers, now);
            above.Add((window, key));

            if (shown is not { } found)
                continue;

            var (game, monitor) = found;

            monitors.Add(monitor);

            if (_shownGames.TryGetValue(key, out var detection))
            {
                detection = Refresh(window, detection, now);
            }
            else
            {
                detection = Recent.Record(game.ToDetection(window.TryGetTitle(), now));
            }

            shownGames[key] = detection;
        }

        _shownGames = shownGames;

        // Windows that are gone are forgotten, so that a new window that happens to get the same
        // handle is judged afresh
        foreach (var key in _windowCache.Keys.Where(k => !seen.Contains(k)).ToArray())
            _windowCache.Remove(key);

        foreach (var key in _unresolved.Keys.Where(k => !seen.Contains(k)).ToArray())
            _unresolved.Remove(key);

        foreach (var key in _shellWindows.Keys.Where(k => !seen.Contains(k)).ToArray())
            _shellWindows.Remove(key);

        return monitors.Count > 0
            ? new GameDetectionResult(true, monitors, shownGames.Values.ToArray())
            : GameDetectionResult.None;
    }

    // The game a window shows, and the display it's on, if it's a game that can be seen
    private (Judgement Game, string Monitor)? TryGetShownGame(
        GameRules rules,
        IGameWindow window,
        WindowKey key,
        List<(IGameWindow Window, WindowKey Key)> above,
        Dictionary<WindowKey, Cover> covers,
        DateTimeOffset now
    )
    {
        // A window seen before is told by what's remembered, and only games are looked at
        // any further. One not seen before is only judged once it's on screen: minimized and
        // cloaked windows (e.g. suspended Microsoft Store apps, whose frames hold no app
        // window to find) are passed over until they're shown.
        bool? isShown = null;
        if (!_windowCache.TryGetValue(key, out var judgement))
        {
            isShown = window.IsShown();
            if (!isShown.Value || Judge(rules, window, now) is not { } judged)
                return null;

            judgement = judged;
        }

        if (judgement is not { IsGame: true } game)
            return null;

        if (!(isShown ?? window.IsShown()) || window.TryGetMonitor() is not { } monitor)
            return null;

        // A game behind other windows (e.g. a maximized browser) isn't being looked at
        if (IsOccluded(window, key, above, covers))
            return null;

        return (game, monitor);
    }

    // Whether the windows above a game hide most of it. Only looked into once a game is found
    // on screen, so it costs nothing while none is.
    private bool IsOccluded(
        IGameWindow game,
        WindowKey gameKey,
        List<(IGameWindow Window, WindowKey Key)> above,
        Dictionary<WindowKey, Cover> covers
    )
    {
        if (above.Count == 0 || game.TryGetBounds() is not { IsEmpty: false } bounds)
            return false;

        // Only the part of the game on its display can be covered (one partly off screen is
        // judged by what can be seen of it)
        var target = game.TryGetMonitorBounds() is { } monitor ? bounds.Intersect(monitor) : bounds;
        if (target.IsEmpty)
            return false;

        return WindowOcclusion.IsOccluded(target, GetCovers(target, gameKey, above, covers));
    }

    // What the windows above a game hide of it, front to back, looked into only as far as it
    // takes to tell. What's learned about each window is kept for the rest of the update, for
    // other games further down.
    private IEnumerable<ScreenRect> GetCovers(
        ScreenRect target,
        WindowKey gameKey,
        List<(IGameWindow Window, WindowKey Key)> above,
        Dictionary<WindowKey, Cover> covers
    )
    {
        foreach (var (window, key) in above)
        {
            // The game's own windows (e.g. its dialogs), and other games, don't hide it
            if (key.ProcessId == gameKey.ProcessId)
                continue;

            if (_windowCache.TryGetValue(key, out var judgement) && judgement.IsGame)
                continue;

            if (!covers.TryGetValue(key, out var cover))
            {
                cover = new Cover(window.TryGetBounds());
                covers[key] = cover;
            }

            // Windows elsewhere (on another display, or minimized out of sight) are passed over
            // on their bounds alone
            if (cover.Bounds is not { } rect || target.Intersect(rect).IsEmpty)
                continue;

            cover.CanCover ??= CanCover(window, key);
            if (cover.CanCover.Value)
                yield return rect;
        }
    }

    // Whether a window hides what's below it: not if it's part of the shell, may be see-through
    // (overlays), or isn't on screen. Quickest checks first.
    private bool CanCover(IGameWindow window, WindowKey key)
    {
        if (!_shellWindows.TryGetValue(key, out var isShell))
        {
            isShell = window.IsShellWindow();
            _shellWindows[key] = isShell;
        }

        return !isShell
            && !WindowOcclusion.IsSeeThrough(window.GetCoverStyle())
            && window.IsShown();
    }

    private sealed class Cover(ScreenRect? bounds)
    {
        public ScreenRect? Bounds { get; } = bounds;

        public bool? CanCover { get; set; }
    }

    // A game that's still there: when it was last seen, and its title, if it had none before
    // (it's only looked up until it's found)
    private GameDetection Refresh(IGameWindow window, GameDetection detection, DateTimeOffset now)
    {
        detection = detection with { LastSeen = now };
        Recent.Touch(detection.Key, now);

        if (
            detection.Title is null
            && window.TryGetTitle() is { } title
            && !string.IsNullOrWhiteSpace(title)
        )
        {
            detection = detection with { Title = title };
            Recent.SetMissingTitle(detection.Key, title);
        }

        return detection;
    }

    // Returns null if the window can't be judged right now (its app's process can't be found,
    // or nothing can be learned about it). It's then tried again at the next few updates, and
    // after that only every so often.
    private Judgement? Judge(GameRules rules, IGameWindow window, DateTimeOffset now)
    {
        var key = WindowKey.Of(window);
        if (_windowCache.TryGetValue(key, out var cached))
            return cached;

        _unresolved.TryGetValue(key, out var unresolved);
        if (unresolved.Attempts > 0 && now < unresolved.RetryAt)
            return null;

        if (TryJudge(rules, window) is not { } judgement)
        {
            var attempts = unresolved.Attempts + 1;
            _unresolved[key] = (attempts, attempts >= MaxQuickAttempts ? now + RetryInterval : now);

            return null;
        }

        _unresolved.Remove(key);
        _windowCache[key] = judgement;
        JudgedWindowCount++;
        return judgement;
    }

    private Judgement? TryJudge(GameRules rules, IGameWindow window)
    {
        if (window.TryResolveAppProcessId() is not (> 0 and var processId))
            return null;

        var details = environment.GetProcessDetails(processId);
        if (!details.IsKnown)
            return null;

        if (!_processCache.TryGet(rules, processId, details, out var match))
        {
            var processTree = _processTree ??= new SharedProcessTree(environment);
            match = rules.Match(
                new GameCandidate(processId, details.ExeFileName, details.ExecutableFilePath),
                () => processTree.TryGet(processId)
            );

            _processCache.Set(rules, processId, details, match);
        }

        return new Judgement(match, details);
    }

    // The processes listed once for an update, however many windows need them. Start times,
    // which tell a real parent from an unrelated process given the ID of one that exited, are
    // looked up only along the lines of the processes judged, and once each.
    private sealed class SharedProcessTree(IGameEnvironment environment)
    {
        // Far more than any launcher chain
        private const int MaxAncestors = 32;

        private readonly HashSet<int> _timedProcessIds = [];
        private Dictionary<int, ProcessEntry>? _processes;
        private bool _isListed;

        public ProcessTree? TryGet(int processId)
        {
            if (!_isListed)
            {
                _isListed = true;
                if (environment.TryListProcesses() is { } processes)
                    _processes = new Dictionary<int, ProcessEntry>(processes);
            }

            if (_processes is null)
                return null;

            var current = processId;
            for (var depth = 0; depth <= MaxAncestors && current > 0; depth++)
            {
                // A process already timed has had its own ancestors timed too
                if (!_timedProcessIds.Add(current))
                    break;

                if (!_processes.TryGetValue(current, out var entry))
                    break;

                if (entry.StartTime is null && environment.TryGetStartTime(current) is { } time)
                    _processes[current] = entry with { StartTime = time };

                current = entry.ParentProcessId;
            }

            return new ProcessTree(_processes);
        }
    }

    // A window handle can be reused once its window is destroyed, so the window is told apart by
    // the process and thread that own it as well
    private readonly record struct WindowKey(nint Handle, int ProcessId, int ThreadId)
    {
        public static WindowKey Of(IGameWindow window) =>
            new(window.Handle, window.ProcessId, window.ThreadId);
    }

    private readonly record struct Judgement(GameMatch Match, ProcessDetails Details)
    {
        public bool IsGame => Match.IsMatched;

        public GameDetection ToDetection(string? title, DateTimeOffset now) =>
            new(
                string.IsNullOrWhiteSpace(title) ? null : title,
                Details.FileName!,
                GamePaths.Normalize(Details.ExecutableFilePath),
                Match.Kind,
                Match.Detail,
                now
            );
    }
}
