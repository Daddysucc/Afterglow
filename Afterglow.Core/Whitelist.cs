using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;

namespace Afterglow.Core;

public static class WindowTitleKeywords
{
    /// <summary>
    /// Trims the keywords, and drops empty ones and duplicates (ignoring case).
    /// </summary>
    public static IReadOnlyList<string> Normalize(IEnumerable<string?>? keywords) =>
        keywords is null
            ? []
            : keywords
                .Select(k => k?.Trim())
                .OfType<string>()
                .Where(k => k.Length > 0)
                .Distinct(StringComparer.OrdinalIgnoreCase)
                .ToArray();

    /// <summary>
    /// Whether the title contains any of the keywords, ignoring case (e.g. "net" matches both
    /// "Netflix - Google Chrome" and "Network Connections"). Blank keywords never match, so that
    /// an empty entry can't match every window.
    /// </summary>
    public static bool IsMatch(string? title, IReadOnlyList<string> keywords)
    {
        if (string.IsNullOrEmpty(title))
            return false;

        foreach (var keyword in keywords)
        {
            var trimmed = keyword.AsSpan().Trim();
            if (
                !trimmed.IsEmpty
                && title.AsSpan().Contains(trimmed, StringComparison.OrdinalIgnoreCase)
            )
                return true;
        }

        return false;
    }
}

/// <summary>
/// What makes a window whitelisted: belonging to one of the whitelisted applications, or having
/// a title that contains one of the whitelisted keywords. Each can be turned off on its own,
/// without losing its list.
/// </summary>
public sealed class WhitelistRules
{
    private readonly HashSet<string> _applicationFilePaths;
    private readonly IReadOnlyList<string> _titleKeywords;

    private WhitelistRules(
        HashSet<string> applicationFilePaths,
        IReadOnlyList<string> titleKeywords
    )
    {
        _applicationFilePaths = applicationFilePaths;
        _titleKeywords = titleKeywords;
    }

    public static WhitelistRules None { get; } =
        new(new HashSet<string>(StringComparer.OrdinalIgnoreCase), []);

    public static WhitelistRules Create(
        bool isApplicationMatchingEnabled,
        IEnumerable<string>? applicationFilePaths,
        bool isTitleMatchingEnabled,
        IEnumerable<string?>? titleKeywords
    ) =>
        new(
            isApplicationMatchingEnabled && applicationFilePaths is not null
                ? new HashSet<string>(
                    applicationFilePaths.Where(p => !string.IsNullOrWhiteSpace(p)),
                    StringComparer.OrdinalIgnoreCase
                )
                : new HashSet<string>(StringComparer.OrdinalIgnoreCase),
            isTitleMatchingEnabled ? WindowTitleKeywords.Normalize(titleKeywords) : []
        );

    // Whether windows' processes need to be looked up at all
    public bool IsApplicationChecked => _applicationFilePaths.Count > 0;

    // Whether windows' titles need to be read at all
    public bool IsTitleChecked => _titleKeywords.Count > 0;

    // Whether there's nothing to look for, in which case windows don't need to be looked at
    public bool IsEmpty => !IsApplicationChecked && !IsTitleChecked;

    /// <summary>
    /// Whether a window matches. Its title and executable are only looked up if needed.
    /// </summary>
    public bool IsMatch(Func<string?> getTitle, Func<string?> getExecutableFilePath) =>
        IsTitleMatch(IsTitleChecked ? getTitle() : null)
        || (IsApplicationChecked && IsApplicationMatch(getExecutableFilePath()));

    // Whether a title contains one of the keywords
    public bool IsTitleMatch(string? title) =>
        IsTitleChecked && WindowTitleKeywords.IsMatch(title, _titleKeywords);

    // Whether an executable is one of the whitelisted applications (compared as full paths,
    // normalized the same way as theirs)
    public bool IsApplicationMatch(string? filePath) =>
        IsApplicationChecked
        && !string.IsNullOrWhiteSpace(filePath)
        && (
            _applicationFilePaths.Contains(filePath)
            || _applicationFilePaths.Contains(NormalizeFilePath(filePath))
        );

    private static string NormalizeFilePath(string filePath)
    {
        try
        {
            return Path.GetFullPath(filePath);
        }
        catch (Exception ex)
            when (ex is ArgumentException or NotSupportedException or PathTooLongException)
        {
            return filePath;
        }
    }

    /// <summary>
    /// Checks the window, and if it matches, finds the display that shows it.
    /// </summary>
    public WhitelistMatch Match(IWhitelistWindow window)
    {
        if (IsEmpty || !IsMatch(window.TryGetTitle, window.TryGetExecutableFilePath))
            return WhitelistMatch.None;

        return new WhitelistMatch(true, window.TryGetMonitor());
    }
}

/// <summary>
/// A window to check against the whitelist. Its details are only looked up when asked for,
/// as some are costly (e.g. the executable requires opening the window's process).
/// </summary>
public interface IWhitelistWindow
{
    string? TryGetTitle();

    string? TryGetExecutableFilePath();

    // Identifier of the display that shows the window (or the nearest one)
    string? TryGetMonitor();

    // Whether the window is still open and on screen (checked while focus is somewhere that can't
    // be judged, to tell whether its match still holds)
    bool IsStillShown() => true;
}

/// <summary>
/// Whether the window in focus is whitelisted, and the display that shows it.
/// </summary>
public readonly record struct WhitelistMatch(bool IsMatched, string? Monitor)
{
    public static WhitelistMatch None { get; } = new(false, null);
}

/// <summary>
/// Follows the window in focus: only that window is checked, never the ones behind it, so moving
/// focus to a window that doesn't match clears the match right away. A window that can't be judged
/// (e.g. the taskbar, the desktop, or this app) keeps the previous result, so that clicking the
/// taskbar doesn't briefly lift the pause, but only for as long as the matched window is still
/// on screen: closing or minimizing it (and landing on the desktop) clears the match.
/// </summary>
public sealed class ForegroundWhitelist
{
    private WhitelistRules? _rules;
    private IWhitelistWindow? _matchedWindow;

    public WhitelistMatch Current { get; private set; } = WhitelistMatch.None;

    /// <param name="foregroundWindow">The window in focus, or <c>null</c> if it can't be judged.</param>
    public WhitelistMatch Update(WhitelistRules rules, IWhitelistWindow? foregroundWindow)
    {
        if (foregroundWindow is not null)
        {
            Current = rules.Match(foregroundWindow);
            _matchedWindow = Current.IsMatched ? foregroundWindow : null;
        }
        // The previous result was for other rules (e.g. a keyword was removed while this app was
        // in focus), or the window it was for has been closed or minimized since, so it can't
        // be kept
        else if (
            !ReferenceEquals(rules, _rules)
            || (_matchedWindow is not null && !_matchedWindow.IsStillShown())
        )
        {
            Current = WhitelistMatch.None;
            _matchedWindow = null;
        }

        _rules = rules;
        return Current;
    }

    public WhitelistMatch Reset()
    {
        _rules = null;
        _matchedWindow = null;
        return Current = WhitelistMatch.None;
    }
}

/// <param name="Monitors">The displays that show whitelisted windows.</param>
public sealed record WhitelistDetectionResult(IReadOnlyCollection<string> Monitors)
{
    public bool IsMatched => Monitors.Count > 0;

    public static WhitelistDetectionResult None { get; } = new([]);
}

/// <summary>
/// Finds whitelisted windows on screen, in focus or not, so that the displays showing them stay
/// paused while another display is used; minimizing or closing them, or covering most of one
/// with other windows (see <see cref="WindowOcclusion"/>), lifts it. Titles are read again at
/// every update, as they change on the same window (e.g. a browser's tabs); a window's
/// application is only looked up when the window is first seen on screen. Nothing more is
/// looked into for windows that don't match.
/// </summary>
public sealed class WhitelistDetector(IProcessDetailsSource processes)
{
    // Whether each window belongs to a whitelisted application
    private readonly WindowJudgements<bool> _applications = new();
    private readonly WindowStack _stack = new();

    private WhitelistRules? _rules;

    // How many windows are remembered (to check that the cache doesn't grow without end)
    public int CachedWindowCount => _applications.Count;

    /// <param name="windows">The visible windows of other applications, front to back.</param>
    public WhitelistDetectionResult Update(
        WhitelistRules rules,
        IEnumerable<IScreenWindow> windows,
        DateTimeOffset now
    )
    {
        if (!ReferenceEquals(rules, _rules))
        {
            _applications.Clear();
            _rules = rules;
        }

        if (rules.IsEmpty)
            return WhitelistDetectionResult.None;

        var seen = new HashSet<WindowKey>();
        var matched = new List<(nint Handle, WindowKey Key)>();
        HashSet<string>? monitors = null;

        // Windows come front to back, so those passed already are the ones above the next
        _stack.Begin();

        foreach (var window in windows)
        {
            var key = WindowKey.Of(window);
            seen.Add(key);

            if (IsMatch(rules, window, key, now, out var isShown))
            {
                // A display that's paused already needs no more looking into
                if (
                    (isShown ?? window.IsShown())
                    && window.TryGetMonitor() is { } monitor
                    && monitors?.Contains(monitor) != true
                    && !_stack.IsOccluded(window, (w, k) => IsPassedOver(w, k, window, matched))
                )
                {
                    (monitors ??= new HashSet<string>(StringComparer.OrdinalIgnoreCase)).Add(
                        monitor
                    );
                }

                matched.Add((window.Handle, key));
            }

            _stack.Push(window, key);
        }

        // Windows that are gone are forgotten, so that a new window that happens to get the same
        // handle is judged afresh
        _applications.Prune(seen);
        _stack.Finish(seen);

        return monitors is null ? WhitelistDetectionResult.None : new(monitors);
    }

    /// <summary>
    /// Forgets what's known about windows, e.g. when the whitelist is turned off or only follows
    /// the window in focus.
    /// </summary>
    public void Reset()
    {
        _applications.Clear();
        _stack.Clear();
        _rules = null;
    }

    // Whether a window matches: by its title (read every time), or by its application (looked
    // up once, when the window is first seen on screen)
    private bool IsMatch(
        WhitelistRules rules,
        IScreenWindow window,
        WindowKey key,
        DateTimeOffset now,
        out bool? isShown
    )
    {
        isShown = null;

        if (rules.IsTitleMatch(rules.IsTitleChecked ? window.TryGetTitle() : null))
            return true;

        if (!rules.IsApplicationChecked)
            return false;

        if (_applications.TryGet(key, out var isApplication))
            return isApplication;

        // Minimized and cloaked windows (e.g. suspended Microsoft Store apps, whose frames hold no
        // app window to find) are passed over until they're shown
        isShown = window.IsShown();
        return isShown.Value
            && _applications.Judge(key, now, () => TryJudgeApplication(rules, window)) == true;
    }

    // Null if the window's application can't be told right now (e.g. a Microsoft Store app
    // that's starting); it's then tried again at the next few updates, then every so often
    private bool? TryJudgeApplication(WhitelistRules rules, IScreenWindow window)
    {
        if (window.TryResolveAppProcessId() is not (> 0 and var processId))
            return null;

        var details = processes.GetProcessDetails(processId);
        if (!details.IsKnown)
            return null;

        // An application that hides its path can't be told from another with the same name
        return rules.IsApplicationMatch(details.ExecutableFilePath);
    }

    // Other whitelisted windows don't hide a whitelisted window, nor do the windows that belong
    // to it (e.g. its dialogs): a browser's other windows do, though they're the same process
    private static bool IsPassedOver(
        IScreenWindow cover,
        WindowKey coverKey,
        IScreenWindow window,
        List<(nint Handle, WindowKey Key)> matched
    )
    {
        foreach (var (_, key) in matched)
        {
            if (key == coverKey)
                return true;
        }

        if (coverKey.ProcessId != window.ProcessId)
            return false;

        var owner = cover.GetRootOwnerHandle();
        if (owner == cover.Handle)
            return false;

        if (owner == window.Handle)
            return true;

        foreach (var (handle, _) in matched)
        {
            if (handle == owner)
                return true;
        }

        return false;
    }
}
