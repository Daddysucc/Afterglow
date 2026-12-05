using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using Afterglow.Core;
using Afterglow.PlatformInterop;
using Process = Afterglow.PlatformInterop.Process;

namespace Afterglow.Services;

/// <summary>
/// Detects games on screen, to pause while they're played. Only reads what Windows hands out to
/// every application, so it never disturbs anti-cheat: windows (in focus, or visible), the list
/// of processes and their parents, processes' paths by ID (without opening them), and, where a
/// process allows it, its start time (opened only to query limited information, and closed
/// right after).
/// It never reads a process's memory or modules, and never hooks input.
/// </summary>
public sealed class GameDetectionService(SettingsService settingsService)
{
    // Games said not to be games are hidden from the history rather than taken out of it, so
    // that they show again in their place if that's undone
    private readonly GameDetector _detector = new(
        new Win32GameEnvironment(),
        new RecentGameDetections(isHidden: detection =>
            NonGameList.Of(settingsService.NonGameApplications).Contains(detection)
        )
    );

    private GameSourceData _sources = GameSourceData.Empty;
    private DateTimeOffset? _sourcesLoadedAt;
    private int _isLoadingSources;

    private GameRules _rules = GameRules.Empty;
    private GameSourceData? _rulesSources;
    private IReadOnlyList<string>? _rulesNonGames;

    private bool _isActive;

    /// <summary>
    /// The games detected most recently (newest first, up to ten), to show with a way to say
    /// that one isn't a game. In memory only.
    /// </summary>
    public RecentGameDetections Recent => _detector.Recent;

    /// <summary>
    /// The games that count right now, as of the last update.
    /// </summary>
    public GameDetectionResult Current { get; private set; } = GameDetectionResult.None;

    /// <summary>
    /// Looks for games: only the window in focus, or, when games pause displays on their own,
    /// every window on screen. Called about once a second, while pausing for games is on.
    /// </summary>
    /// <param name="visibleWindows">The windows on screen, if they were already listed for this
    /// update (e.g. for the whitelist too); otherwise they're listed here, when needed.</param>
    public GameDetectionResult Update(
        bool isPerMonitor,
        IReadOnlyList<IScreenWindow>? visibleWindows = null
    )
    {
        var now = DateTimeOffset.Now;
        _isActive = true;

        var judgedWindowCount = _detector.JudgedWindowCount;

        try
        {
            Current = _detector.Update(GetRules(), isPerMonitor, now, visibleWindows);
        }
        // Windows can fail in unexpected ways while windows and processes come and go; that's
        // no reason to bring the app down, and the next update tries again
        catch (Exception ex) when (ex is not OutOfMemoryException)
        {
            Debug.WriteLine($"Failed to detect games: {ex}");
            Current = GameDetectionResult.None;
        }

        // Stores change their lists only when games are installed or removed, which matters
        // only once a window that wasn't seen before turns up
        if (
            GameSourceSchedule.IsDue(
                _sourcesLoadedAt,
                _detector.JudgedWindowCount != judgedWindowCount,
                now
            )
        )
        {
            RefreshSources(now);
        }

        return Current;
    }

    /// <summary>
    /// Stops following games (keeping the history), when pausing for them is turned off.
    /// </summary>
    public void Stop()
    {
        if (!_isActive)
            return;

        _isActive = false;
        _detector.Reset();
        Current = GameDetectionResult.None;
    }

    /// <summary>
    /// Says that a detected application isn't a game: it's added to the list of non-games (a new
    /// list, so the rules are rebuilt on the next update), which is saved right away, and that
    /// hides it from the recent detections. Whoever shows the pause should update it right away.
    /// </summary>
    public void MarkAsNotAGame(GameDetection detection)
    {
        var nonGames = settingsService.NonGameApplications ?? [];
        if (!nonGames.Contains(detection.Key, StringComparer.OrdinalIgnoreCase))
            settingsService.NonGameApplications = [.. nonGames, detection.Key];

        settingsService.TrySaveToFile();
    }

    /// <summary>
    /// Undoes <see cref="MarkAsNotAGame"/>: the application counts as a game again, if it is one,
    /// and shows again in the recent detections where it was, if it's still among them.
    /// </summary>
    public void UnmarkAsNotAGame(string key)
    {
        var nonGames = settingsService.NonGameApplications ?? [];
        if (!nonGames.Contains(key, StringComparer.OrdinalIgnoreCase))
            return;

        settingsService.NonGameApplications =
        [
            .. nonGames.Where(k => !string.Equals(k, key, StringComparison.OrdinalIgnoreCase)),
        ];

        settingsService.TrySaveToFile();
    }

    // The rules are only rebuilt when what they're made of changes, as that makes every window
    // and process be judged again
    private GameRules GetRules()
    {
        var sources = Volatile.Read(ref _sources);
        var nonGames = settingsService.NonGameApplications;

        // (the sources are only ever replaced by different ones, so the same instance will do)
        if (ReferenceEquals(sources, _rulesSources) && ReferenceEquals(nonGames, _rulesNonGames))
        {
            return _rules;
        }

        _rules = GameRules.Create(sources.KnownGames, sources.GameFolders, nonGames);
        _rulesSources = sources;
        _rulesNonGames = nonGames;
        return _rules;
    }

    // Reads the stores in the background, so that the update isn't held up; until the first
    // read finishes, games are only told by the launchers that start them
    private void RefreshSources(DateTimeOffset now)
    {
        if (Interlocked.Exchange(ref _isLoadingSources, 1) != 0)
            return;

        _sourcesLoadedAt = now;

        _ = Task.Run(() =>
        {
            try
            {
                var sources = GameSources.Load();
                if (!sources.IsSameAs(Volatile.Read(ref _sources)))
                    Volatile.Write(ref _sources, sources);
            }
            catch (Exception ex) when (ex is not OutOfMemoryException)
            {
                Debug.WriteLine($"Failed to read game sources: {ex}");
            }
            finally
            {
                Volatile.Write(ref _isLoadingSources, 0);
            }
        });
    }

    private sealed class Win32GameEnvironment : IGameEnvironment
    {
        public IScreenWindow? TryGetForegroundWindow()
        {
            var window = Window.TryGetForeground();
            if (window is null)
                return null;

            var (processId, threadId) = window.GetProcessAndThreadId();

            // This app's own windows, and the shell (taskbar, desktop), can't be judged
            if (processId <= 0 || processId == Environment.ProcessId || window.IsSystemWindow())
            {
                return null;
            }

            return new Win32ScreenWindow(window, processId, threadId);
        }

        public IEnumerable<IScreenWindow> GetVisibleWindows() => ScreenWindows.GetVisible();

        public ProcessDetails GetProcessDetails(int processId) =>
            Win32Processes.Instance.GetProcessDetails(processId);

        public IReadOnlyDictionary<int, ProcessEntry>? TryListProcesses()
        {
            if (ProcessSnapshot.TryTake() is not { } snapshot)
                return null;

            var processes = new Dictionary<int, ProcessEntry>(snapshot.Count);
            foreach (var entry in snapshot)
            {
                processes[entry.ProcessId] = new ProcessEntry(
                    entry.ParentProcessId,
                    entry.ExeFileName
                );
            }

            return processes;
        }

        // Only where the process allows limited information, and closed right after
        public DateTimeOffset? TryGetStartTime(int processId)
        {
            using var process = Process.TryGet(processId);
            return process?.TryGetStartTime();
        }
    }
}
