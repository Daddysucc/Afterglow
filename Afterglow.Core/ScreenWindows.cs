using System;
using System.Collections.Generic;

namespace Afterglow.Core;

/// <summary>
/// A top-level window, as looked at by game detection and the whitelist. Its details are only
/// looked up when asked for.
/// </summary>
public interface IScreenWindow
{
    nint Handle { get; }

    // The process and thread that own the window, as Windows reports them (cheap). For a
    // Microsoft Store app, that's the frame host, not the app.
    int ProcessId { get; }

    int ThreadId { get; }

    /// <summary>
    /// The process the window shows: its own, or, for a Microsoft Store app's frame, the app's.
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

    // Whether it's part of the shell (the desktop, the taskbar), which never hides a window
    bool IsShellWindow();

    // The window at the top of the chain of windows that own this one (e.g. the main window a
    // dialog belongs to), or the window itself if nothing owns it
    nint GetRootOwnerHandle() => Handle;
}

/// <summary>
/// Where the details of a process come from, read without ever touching its memory.
/// </summary>
public interface IProcessDetailsSource
{
    ProcessDetails GetProcessDetails(int processId);
}

/// <summary>
/// Tells a window apart: a handle can be reused once its window is destroyed, so the window is
/// told by the process and thread that own it as well.
/// </summary>
public readonly record struct WindowKey(nint Handle, int ProcessId, int ThreadId)
{
    public static WindowKey Of(IScreenWindow window) =>
        new(window.Handle, window.ProcessId, window.ThreadId);
}

/// <summary>
/// What's been concluded about each window, so that a window is judged only once. One that can't
/// be judged yet (e.g. a Microsoft Store frame while its app starts) is tried again at each of
/// the next few updates, and after that only every so often.
/// </summary>
public sealed class WindowJudgements<T>
    where T : struct
{
    public const int MaxQuickAttempts = 3;

    public static TimeSpan RetryInterval { get; } = TimeSpan.FromSeconds(10);

    private readonly Dictionary<WindowKey, T> _judged = [];
    private readonly Dictionary<WindowKey, (int Attempts, DateTimeOffset RetryAt)> _unresolved = [];

    // How many windows are remembered (to check that it doesn't grow without end)
    public int Count => _judged.Count;

    // How many windows were judged (not counting those remembered), ever
    public int JudgedCount { get; private set; }

    public bool TryGet(WindowKey key, out T judgement) => _judged.TryGetValue(key, out judgement);

    /// <summary>
    /// What's remembered about the window, or else what <paramref name="tryJudge"/> makes of it,
    /// which is then remembered. <c>null</c> if it can't be judged right now, or it was tried
    /// too recently.
    /// </summary>
    public T? Judge(WindowKey key, DateTimeOffset now, Func<T?> tryJudge)
    {
        if (_judged.TryGetValue(key, out var judged))
            return judged;

        _unresolved.TryGetValue(key, out var unresolved);
        if (unresolved.Attempts > 0 && now < unresolved.RetryAt)
            return null;

        if (tryJudge() is not { } judgement)
        {
            var attempts = unresolved.Attempts + 1;
            _unresolved[key] = (attempts, attempts >= MaxQuickAttempts ? now + RetryInterval : now);

            return null;
        }

        _unresolved.Remove(key);
        _judged[key] = judgement;
        JudgedCount++;
        return judgement;
    }

    /// <summary>
    /// Forgets the windows that are gone, so that a new window that happens to get the same
    /// handle is judged afresh.
    /// </summary>
    public void Prune(IReadOnlySet<WindowKey> seen)
    {
        foreach (var key in _judged.Keys)
        {
            if (!seen.Contains(key))
                _judged.Remove(key);
        }

        foreach (var key in _unresolved.Keys)
        {
            if (!seen.Contains(key))
                _unresolved.Remove(key);
        }
    }

    // A backstop against growing without end where windows that are gone can't be told
    public void Trim(int maxCount)
    {
        if (_judged.Count > maxCount)
            _judged.Clear();

        if (_unresolved.Count > maxCount)
            _unresolved.Clear();
    }

    public void Clear()
    {
        _judged.Clear();
        _unresolved.Clear();
    }
}

/// <summary>
/// The windows on screen, gone through front to back in an update, to tell whether the windows
/// above one hide most of it (see <see cref="WindowOcclusion"/>). The windows above are only
/// looked into once a window needs it, and then only as far as it takes to tell. What's learned
/// about each is kept for the rest of the update, and whether it's part of the shell (by its
/// class, which never changes) for as long as it's there.
/// </summary>
public sealed class WindowStack
{
    private readonly Dictionary<WindowKey, bool> _shellWindows = [];
    private readonly List<(IScreenWindow Window, WindowKey Key)> _above = [];
    private readonly Dictionary<WindowKey, Cover> _covers = [];

    // Starts an update, from the front
    public void Begin()
    {
        _above.Clear();
        _covers.Clear();
    }

    // Puts a window above those that come after it
    public void Push(IScreenWindow window, WindowKey key) => _above.Add((window, key));

    /// <summary>
    /// Whether the windows above this one hide most of what shows of it on its display (one
    /// partly off screen is judged by what can be seen of it), passing over the windows
    /// <paramref name="isPassedOver"/> says can't hide it (e.g. its own dialogs).
    /// </summary>
    public bool IsOccluded(IScreenWindow window, Func<IScreenWindow, WindowKey, bool> isPassedOver)
    {
        if (_above.Count == 0 || window.TryGetBounds() is not { IsEmpty: false } bounds)
            return false;

        var target = window.TryGetMonitorBounds() is { } monitor
            ? bounds.Intersect(monitor)
            : bounds;

        if (target.IsEmpty)
            return false;

        return WindowOcclusion.IsOccluded(target, GetCovers(target, isPassedOver));
    }

    // What the windows above hide of the target, front to back, looked into lazily
    private IEnumerable<ScreenRect> GetCovers(
        ScreenRect target,
        Func<IScreenWindow, WindowKey, bool> isPassedOver
    )
    {
        foreach (var (window, key) in _above)
        {
            if (isPassedOver(window, key))
                continue;

            if (!_covers.TryGetValue(key, out var cover))
            {
                cover = new Cover(window.TryGetBounds());
                _covers[key] = cover;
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
    private bool CanCover(IScreenWindow window, WindowKey key)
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

    /// <summary>
    /// Ends the update: lets go of the windows gone through, and forgets what's known about
    /// those that are gone.
    /// </summary>
    public void Finish(IReadOnlySet<WindowKey> seen)
    {
        _above.Clear();
        _covers.Clear();

        foreach (var key in _shellWindows.Keys)
        {
            if (!seen.Contains(key))
                _shellWindows.Remove(key);
        }
    }

    public void Clear()
    {
        _above.Clear();
        _covers.Clear();
        _shellWindows.Clear();
    }

    private sealed class Cover(ScreenRect? bounds)
    {
        public ScreenRect? Bounds { get; } = bounds;

        public bool? CanCover { get; set; }
    }
}
