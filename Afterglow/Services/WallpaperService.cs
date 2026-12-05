using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Numerics;
using System.Threading;
using System.Threading.Tasks;
using Afterglow.Core;
using Afterglow.PlatformInterop;
using Avalonia.Threading;
using PowerKit.Extensions;
using SkiaSharp;

namespace Afterglow.Services;

/// <summary>
/// What the dynamic wallpaper follows.
/// </summary>
public readonly record struct WallpaperTarget(
    CycleStage Stage,
    double SunElevation,
    bool IsImmediate = false,
    SkyConditions Weather = default,
    DateTimeOffset? Instant = null,
    GeoLocation? Location = null,
    double? SunAzimuth = null,
    bool IsPreviewPlaying = false
);

/// <summary>
/// What the dynamic wallpaper shows (for the dashboard).
/// </summary>
public readonly record struct WallpaperStatus(
    SkyKind To,
    SkyKind? From = null,
    bool IsWaiting = false
);

/// <summary>
/// Renders a real-time 19-band physical sky gradient directly behind desktop icons inside
/// Windows' <c>WorkerW</c> desktop layer using Direct3D 11 with differential uniform skipping
/// (0% GPU while settled) and low-VRAM swap-chain scaling, leaving the user's own wallpaper
/// intact underneath while syncing optional Windows accent colors and lock screen snapshots.
/// </summary>
public class WallpaperService : IDisposable
{
    private static readonly TimeSpan TwilightPollInterval = TimeSpan.FromSeconds(5);
    private static readonly TimeSpan DayNightPollInterval = TimeSpan.FromSeconds(15);
    private static readonly TimeSpan PreviewPollInterval = TimeSpan.FromMilliseconds(50);

    private static readonly TimeSpan LockScreenInterval = TimeSpan.FromMinutes(10);
    private static readonly TimeSpan AccentStepDebounceDelay = TimeSpan.FromMilliseconds(1200);
    private static readonly TimeSpan AccentIdleAwayThreshold = TimeSpan.FromMinutes(5);

    private const string OriginalWallpapersFileName = "Original wallpapers.txt";
    private const string OriginalAccentColorFileName = "Original accent color.txt";
    private const string AppliedAccentColorFileName = "Applied accent color.txt";
    private const string OriginalLockScreenFileName = "Original lock screen picture";
    private const string AppliedLockScreenFileName = "Applied lock screen.txt";
    private const string LockScreenImageFileName = "LockScreen.png";
    private const string OriginalSlideshowIntervalFileName = "Original slideshow interval.txt";

    private sealed record RenderSnapshot(
        WallpaperTarget Target,
        long Sequence,
        bool ForceJump = false
    );

    private sealed record RenderedGradientCache(RenderSnapshot Snapshot, SkyGradient Gradient);

    private readonly SettingsService _settingsService;
    private readonly ExternalApplicationService _externalApplicationService;
    private readonly string _dirPath;
    private readonly IDisposable _settingsSubscription;
    private readonly SemaphoreSlim _syncLock = new(1, 1);

    private IDisposable? _sessionSubscription;
    private Func<WallpaperTarget?>? _getTarget;
    private DispatcherTimer? _targetTimer;
    private DispatcherTimer? _accentDebounceTimer;

    private readonly object _renderControlGate = new();
    private Thread? _renderThread;
    private CancellationTokenSource? _renderCts;
    private AutoResetEvent? _wakeSignal;
    private volatile RenderSnapshot? _snapshot;
    private volatile RenderedGradientCache? _renderedGradientCache;
    private long _snapshotSeq;
    private long _lastProcessedSnapshotSeq;
    private int _jumpOnNextSnapshot;
    private volatile bool _surfaceReattachRequested;
    private volatile bool _spanMonitors;
    private volatile bool _isDisplayOff;
    private volatile bool _isSessionLocked;

    private bool _isStarted;
    private int _isDisposed;
    private bool IsDisposed => Volatile.Read(ref _isDisposed) != 0;
    private WallpaperColor? _appliedAccentColor;
    private WallpaperTarget? _lastSteppedTarget;
    private DateTimeOffset _lastStepChangedAt = DateTimeOffset.MinValue;
    private bool _isAccentRequested;
    private bool _wasImmediate;
    private bool _wasAccentColorMatched;

    private string? _appliedLockScreenImage;
    private SkyGradient? _appliedLockScreenGradient;
    private DateTimeOffset _lockScreenSetAt = DateTimeOffset.MinValue;
    private bool _isLockScreenRequested;
    private bool _wasLockScreenMatched;
    private bool _isSyncBusy;
    private bool _isSyncPendingWhileBusy;
    private bool _legacyWallpapersCleaned;
    private bool _isSlideshowHeld;

    private SkyKind? _reachedKind;
    private volatile bool _isSkyTransitioning;

    public WallpaperStatus? Status { get; private set; }

    public WallpaperService(
        SettingsService settingsService,
        ExternalApplicationService externalApplicationService
    )
    {
        _settingsService = settingsService;
        _externalApplicationService = externalApplicationService;
        _dirPath = GetDirPath();

        _settingsSubscription = settingsService.WatchProperties(
            [
                o => o.IsDynamicWallpaperEnabled,
                o => o.IsWallpaperSpanningMonitors,
                o => o.IsAccentColorMatched,
                o => o.IsLockScreenMatched,
                o => o.Location,
            ],
            Evaluate
        );
    }

    private static string GetDirPath() =>
        Path.Combine(
            Path.GetDirectoryName(StartOptions.Current.SettingsPath) ?? AppContext.BaseDirectory,
            "Wallpapers"
        );

    public void SetTargetSource(Func<WallpaperTarget?> getTarget) => _getTarget = getTarget;

    public void Start()
    {
        _isStarted = true;

        _sessionSubscription = PowerKit.Disposable.Merge(
            // (the display of this session, rather than the console's: in a Remote Desktop session
            // the console's monitor can turn off while the remote user is still looking)
            PowerSettingNotification.TryRegister(
                PowerSettingNotification.Ids.SessionDisplayStatusChanged,
                state =>
                {
                    var isOff = state == 0;
                    if (isOff == _isDisplayOff)
                        return;

                    _isDisplayOff = isOff;
                    if (!isOff)
                    {
                        Interlocked.Exchange(ref _jumpOnNextSnapshot, 1);
                        _surfaceReattachRequested = true;
                        SignalRenderWorker();

                        // The accent catches up with what changed while the display was off as it
                        // comes back on (by the time this runs, it no longer counts as unseen)
                        Dispatcher.UIThread.Post(() =>
                        {
                            if (IsAccentColorMatched)
                                _isAccentRequested = true;

                            OnSessionPowerStateChanged();
                        });
                        return;
                    }
                    Dispatcher.UIThread.Post(OnSessionPowerStateChanged);
                }
            ) ?? PowerKit.Disposable.Null,
            SessionEvents.RegisterLock(isLocked =>
            {
                _isSessionLocked = isLocked;
                if (!isLocked)
                {
                    Interlocked.Exchange(ref _jumpOnNextSnapshot, 1);
                    SignalRenderWorker();
                }
                Dispatcher.UIThread.Post(OnSessionPowerStateChanged);
            }),
            SessionEvents.RegisterSleep(isSuspending =>
            {
                if (!isSuspending)
                {
                    Interlocked.Exchange(ref _jumpOnNextSnapshot, 1);
                    _surfaceReattachRequested = true;
                    SignalRenderWorker();
                    Dispatcher.UIThread.Post(
                        OnSessionPowerStateChanged,
                        DispatcherPriority.Background
                    );
                }
            }),
            SystemEvent.Register(
                SystemEvent.Ids.DisplayChanged,
                () =>
                {
                    _surfaceReattachRequested = true;
                    SignalRenderWorker();
                    Dispatcher.UIThread.Post(NotifyTargetChanged);
                }
            )
        );

        _wasAccentColorMatched = IsAccentColorMatched;
        _appliedAccentColor = TryGetStillAppliedAccentColor();
        _wasLockScreenMatched = IsLockScreenMatched;
        _appliedLockScreenImage = TryReadAppliedLockScreen(_dirPath);
        Evaluate();
    }

    private bool IsEnabled => _isStarted && _settingsService.IsDynamicWallpaperEnabled;
    private bool IsAccentColorMatched => IsEnabled && _settingsService.IsAccentColorMatched;
    private bool IsLockScreenMatched => IsEnabled && _settingsService.IsLockScreenMatched;

    private void Evaluate()
    {
        if (!_isStarted)
            return;

        var nextSpan = _settingsService.IsWallpaperSpanningMonitors;
        var spanChanged = _spanMonitors != nextSpan;
        _spanMonitors = nextSpan;

        if (IsEnabled)
        {
            if (!_legacyWallpapersCleaned)
            {
                _legacyWallpapersCleaned = true;
                _ = RunLockedAsync(() => RestoreWallpapers(_dirPath, includeLockScreen: false));
            }

            StartRenderWorker();

            if (!_isSlideshowHeld)
            {
                _isSlideshowHeld = true;
                _ = RunLockedAsync(() => HoldSlideshow(_dirPath));
            }

            if (spanChanged)
                SignalRenderWorker();

            if (_targetTimer is null)
            {
                _targetTimer = new DispatcherTimer(DispatcherPriority.Background)
                {
                    Interval = TwilightPollInterval,
                };
                _targetTimer.Tick += (_, _) => SampleTargetAndSync();
            }

            UpdateTargetTimerActivity();

            if (!IsAccentColorMatched && _appliedAccentColor is not null)
            {
                _appliedAccentColor = null;
                _ = RunLockedAsync(() => RestoreAccentColor(_dirPath));
            }

            if (IsAccentColorMatched && !_wasAccentColorMatched)
                _isAccentRequested = true;
            else if (!IsAccentColorMatched)
                _isAccentRequested = false;
            _wasAccentColorMatched = IsAccentColorMatched;

            if (!IsLockScreenMatched && _appliedLockScreenImage is not null)
            {
                _appliedLockScreenImage = null;
                _appliedLockScreenGradient = null;
                _ = RunLockedAsync(() => RestoreLockScreen(_dirPath));
            }

            if (IsLockScreenMatched && !_wasLockScreenMatched)
                _isLockScreenRequested = true;
            else if (!IsLockScreenMatched)
                _isLockScreenRequested = false;
            _wasLockScreenMatched = IsLockScreenMatched;

            SampleTargetAndSync();
        }
        else
        {
            _targetTimer?.Stop();
            _targetTimer = null;
            _accentDebounceTimer?.Stop();
            _accentDebounceTimer = null;
            StopRenderWorker();

            _snapshot = null;
            _renderedGradientCache = null;
            Volatile.Write(ref _lastProcessedSnapshotSeq, 0);
            Interlocked.Exchange(ref _jumpOnNextSnapshot, 0);
            _lastSteppedTarget = null;
            _reachedKind = null;
            _isSkyTransitioning = false;
            Status = null;
            _appliedAccentColor = null;
            _isAccentRequested = false;
            _wasAccentColorMatched = false;
            _appliedLockScreenImage = null;
            _appliedLockScreenGradient = null;
            _isLockScreenRequested = false;
            _wasLockScreenMatched = false;

            _isSlideshowHeld = false;

            _ = RunLockedAsync(() =>
            {
                RestoreAccentColor(_dirPath);
                RestoreLockScreen(_dirPath);
                RestoreWallpapers(_dirPath);
                RestoreSlideshow(_dirPath);
            });
        }
    }

    public void ShowNow()
    {
        Interlocked.Exchange(ref _jumpOnNextSnapshot, 1);
        NotifyTargetChanged();
    }

    public void NotifyTargetChanged()
    {
        if (!IsEnabled)
            return;

        SampleTargetAndSync();
    }

    private void SignalRenderWorker()
    {
        lock (_renderControlGate)
        {
            if (_renderCts is { IsCancellationRequested: false })
                _wakeSignal?.Set();
        }
    }

    private void StartRenderWorker()
    {
        lock (_renderControlGate)
        {
            if (_renderThread is not null)
                return;

            _renderCts = new CancellationTokenSource();
            _wakeSignal = new AutoResetEvent(initialState: true);
            var token = _renderCts.Token;
            var signal = _wakeSignal;

            _renderThread = new Thread(() => RenderLoop(token, signal))
            {
                IsBackground = true,
                Name = "Afterglow.SkyWallpaper",
            };
            _renderThread.SetApartmentState(ApartmentState.STA);
            _renderThread.Start();
        }
    }

    private void StopRenderWorker()
    {
        Thread? thread;
        CancellationTokenSource? cts;
        AutoResetEvent? signal;

        lock (_renderControlGate)
        {
            thread = _renderThread;
            cts = _renderCts;
            signal = _wakeSignal;
            _renderThread = null;
            _renderCts = null;
            _wakeSignal = null;
            _isSkyTransitioning = false;
            Volatile.Write(ref _lastProcessedSnapshotSeq, 0);

            cts?.Cancel();
            signal?.Set();
        }

        if (cts is not null)
        {
            var exited = thread is null || thread.Join(TimeSpan.FromSeconds(3));
            if (exited)
            {
                cts.Dispose();
                signal?.Dispose();
            }
        }
    }

    private void OnSessionPowerStateChanged()
    {
        if (!IsEnabled)
            return;

        UpdateTargetTimerActivity();
        SampleTargetAndSync();
    }

    private void UpdateTargetTimerActivity()
    {
        if (_targetTimer is null)
            return;

        if (_isDisplayOff || _isSessionLocked)
        {
            if (_targetTimer.IsEnabled)
                _targetTimer.Stop();
        }
        else if (!_targetTimer.IsEnabled)
        {
            _targetTimer.Start();
        }
    }

    private void ScheduleAccentStepDebounce()
    {
        if (_accentDebounceTimer is null)
        {
            _accentDebounceTimer = new DispatcherTimer(DispatcherPriority.Background)
            {
                Interval = AccentStepDebounceDelay + TimeSpan.FromMilliseconds(50),
            };
            _accentDebounceTimer.Tick += (_, _) =>
            {
                _accentDebounceTimer?.Stop();
                NotifyTargetChanged();
            };
        }

        _accentDebounceTimer.Stop();
        _accentDebounceTimer.Start();
    }

    internal static bool ShouldApplyAccentNow(
        bool isAccentRequested,
        bool isImmediate,
        bool isPreviewPlaying,
        bool isStepDebouncedReady,
        bool isUnseen,
        TimeSpan idleTime,
        bool isDisplayKeptOn,
        bool isFullScreen
    )
    {
        // Continuous 24h preview never stalls Explorer/taskbar by re-theming every frame
        if (isPreviewPlaying)
            return false;

        // Manual 1.5h stepping waits until the user pauses clicking so rapid skips stay fluid
        if (isImmediate)
            return isStepDebouncedReady;

        if (isAccentRequested || isUnseen)
            return true;

        // Unnoticeable background accent transition: user stepped away with no video/game active
        return idleTime >= AccentIdleAwayThreshold && !isDisplayKeptOn && !isFullScreen;
    }

    private void SampleTargetAndSync()
    {
        if (!IsEnabled || _getTarget?.Invoke() is not { } target)
            return;

        var exitedImmediate = _wasImmediate && !target.IsImmediate;
        if (exitedImmediate)
        {
            _isAccentRequested = true;
            _lastSteppedTarget = null;
            _accentDebounceTimer?.Stop();
        }
        else if (target.IsImmediate && !target.IsPreviewPlaying)
        {
            if (_lastSteppedTarget is not { } prevStep || prevStep != target)
            {
                _lastSteppedTarget = target;
                _lastStepChangedAt = DateTimeOffset.Now;
                ScheduleAccentStepDebounce();
            }
        }
        _wasImmediate = target.IsImmediate;

        var jumpNow = exitedImmediate || Interlocked.Exchange(ref _jumpOnNextSnapshot, 0) != 0;

        var processedSeq = Volatile.Read(ref _lastProcessedSnapshotSeq);
        var prevSnap = _snapshot;
        var prevPendingJump = prevSnap is { ForceJump: true } && processedSeq < prevSnap.Sequence;
        if (prevSnap is null || prevSnap.Target != target || jumpNow)
        {
            var seq = Interlocked.Increment(ref _snapshotSeq);
            _snapshot = new RenderSnapshot(
                target,
                seq,
                ForceJump: jumpNow || prevSnap is null || prevPendingJump
            );
            SignalRenderWorker();
        }

        var pollInterval = target.IsPreviewPlaying
            ? PreviewPollInterval
            : (
                target.SunElevation is >= -12.0 and <= 10.0
                    ? TwilightPollInterval
                    : DayNightPollInterval
            );
        if (_targetTimer is not null && _targetTimer.Interval != pollInterval)
            _targetTimer.Interval = pollInterval;

        UpdateTargetTimerActivity();

        var targetKind = target.Weather.Kind;
        if (target.IsImmediate || jumpNow)
        {
            _reachedKind = targetKind;
            Status = new WallpaperStatus(targetKind);
        }
        else
        {
            _reachedKind ??= targetKind;
            if (
                _reachedKind != targetKind
                && !_isSkyTransitioning
                && prevSnap is not null
                && processedSeq >= prevSnap.Sequence
                && prevSnap.Target.Weather.Kind == targetKind
            )
            {
                _reachedKind = targetKind;
            }

            Status = new WallpaperStatus(
                targetKind,
                _reachedKind != targetKind ? _reachedKind : null
            );
        }

        SyncAccentAndLockScreen(target);
    }

    private void SyncAccentAndLockScreen(WallpaperTarget target)
    {
        if (_isSyncBusy)
        {
            // (looked at again once the current one is done)
            _isSyncPendingWhileBusy = true;
            return;
        }

        var accent = DynamicWallpaper.GetAccentColor(
            DynamicWallpaper.GetAccentTime(target.Stage, target.SunElevation)
        );

        // A request is met when the accent is already right, so that it doesn't linger and let a
        // later change through while the user is looking
        if (IsAccentColorMatched && _appliedAccentColor == accent)
            _isAccentRequested = false;

        var isAccentNeeded = IsAccentColorMatched && _appliedAccentColor != accent;
        if (isAccentNeeded)
        {
            var nowStep = DateTimeOffset.Now;
            var isStepReady =
                target.IsImmediate
                && !target.IsPreviewPlaying
                && (nowStep - _lastStepChangedAt) >= AccentStepDebounceDelay;

            var isUnseen =
                _isSessionLocked
                || _isDisplayOff
                || InputDesktop.IsLocked()
                || UserActivity.IsScreenSaverRunning();

            var idleTime = TimeSpan.Zero;
            var isDisplayKeptOn = false;
            var isFullScreen = false;

            if (!isUnseen && !_isAccentRequested && !target.IsImmediate && !target.IsPreviewPlaying)
            {
                idleTime = UserActivity.GetIdleTime();
                if (idleTime >= AccentIdleAwayThreshold)
                {
                    isDisplayKeptOn = UserActivity.IsDisplayKeptOn();
                    isFullScreen =
                        _externalApplicationService.TryGetForegroundFullScreenMonitor(out var fsMon)
                        && fsMon is not null;
                }
            }

            isAccentNeeded = ShouldApplyAccentNow(
                _isAccentRequested,
                target.IsImmediate,
                target.IsPreviewPlaying,
                isStepReady,
                isUnseen,
                idleTime,
                isDisplayKeptOn,
                isFullScreen
            );
        }

        var now = DateTimeOffset.Now;
        SkyGradient? lockScreenGradient = null;
        var isLockScreenNeeded = false;
        if (
            IsLockScreenMatched
            && !target.IsImmediate
            && (
                _isLockScreenRequested
                || _isSessionLocked
                || InputDesktop.IsLocked()
                || now - _lockScreenSetAt >= LockScreenInterval
            )
        )
        {
            var cached = _renderedGradientCache;
            var gradient =
                cached is not null && cached.Snapshot.Target == target
                    ? cached.Gradient
                    : ComputeGradientForSnapshot(new RenderSnapshot(target, 0));

            var changed =
                _appliedLockScreenGradient is not { } prevGrad
                || SkyGradient.GetMaxChannelDifference(prevGrad, gradient) >= 4
                || Math.Abs(prevGrad.GlowStrength - gradient.GlowStrength) >= 0.04;

            if (changed)
            {
                lockScreenGradient = gradient;
                isLockScreenNeeded = true;
            }
        }

        if (!isAccentNeeded && !isLockScreenNeeded)
            return;

        _ = ApplyStaticSyncAsync(isAccentNeeded ? accent : null, lockScreenGradient);
    }

    private async Task ApplyStaticSyncAsync(WallpaperColor? accent, SkyGradient? lockScreenGradient)
    {
        if (IsDisposed)
            return;

        _isSyncBusy = true;
        try
        {
            await _syncLock.WaitAsync();
            try
            {
                if (IsDisposed)
                    return;

                var (accentDone, lockScreenDone, lockScreenPath) = await Task.Run(() =>
                {
                    var didAccent = false;
                    var didLockScreen = false;
                    string? writtenLockPath = null;

                    // Each part fails on its own (e.g. a file in use), and a failure counts as
                    // done for now: it's tried again on the next regular update rather than
                    // straight away, which would spin on a lasting error
                    try
                    {
                        if (accent is { } accentColor && IsAccentColorMatched)
                            didAccent = SetAccentColor(accentColor);
                    }
                    catch (Exception ex)
                    {
                        LogError("Accent color", ex);
                    }

                    try
                    {
                        if (lockScreenGradient is { } grad && IsLockScreenMatched)
                            (didLockScreen, writtenLockPath) = ApplyLockScreen(grad);
                    }
                    catch (Exception ex)
                    {
                        LogError("Lock screen", ex);
                    }

                    return (didAccent, didLockScreen, writtenLockPath);
                });

                if (!IsDisposed && IsEnabled)
                {
                    if (accent is { } appliedAccent && IsAccentColorMatched)
                    {
                        if (accentDone)
                            _appliedAccentColor = appliedAccent;
                        _isAccentRequested = false;
                    }

                    if (lockScreenGradient is { } appliedGrad && IsLockScreenMatched)
                    {
                        if (lockScreenDone)
                        {
                            _appliedLockScreenImage = lockScreenPath;
                            _appliedLockScreenGradient = appliedGrad;
                        }

                        _isLockScreenRequested = false;
                        _lockScreenSetAt = DateTimeOffset.Now;
                    }
                }
            }
            finally
            {
                _syncLock.Release();
            }
        }
        catch (Exception ex)
        {
            LogError("Accent color and lock screen", ex);
        }
        finally
        {
            _isSyncBusy = false;

            // Only what came up while this one was running is looked at again right away (a
            // request that this one didn't meet waits for the next regular update, rather than
            // being retried back to back)
            if (_isSyncPendingWhileBusy)
            {
                _isSyncPendingWhileBusy = false;
                if (!IsDisposed && IsEnabled)
                    SampleTargetAndSync();
            }
        }
    }

    // Renders the sky for the primary display's size and sets it as the lock screen picture
    private (bool IsDone, string? Path) ApplyLockScreen(SkyGradient gradient)
    {
        var monitorBounds = Afterglow
            .PlatformInterop.Monitor.GetAll()
            .Select(m => m.TryGetBounds())
            .ToArray();
        var bounds =
            monitorBounds.FirstOrDefault(b => b is { Left: 0, Top: 0 })
            ?? monitorBounds.FirstOrDefault();

        var (w, h) = bounds is { } b
            ? D3D11SkyRenderer.ComputeBackBufferSize(
                b.Right - b.Left,
                b.Bottom - b.Top,
                maxDimension: 2560
            )
            : (1920, 1080);
        var path = Path.Combine(_dirPath, LockScreenImageFileName);

        RenderGradientToPng(gradient, w, h, path);
        return SetLockScreen(path) ? (true, path) : (false, null);
    }

    private static readonly object LogGate = new();
    private const long MaxLogSize = 256 * 1024;

    /// <summary>
    /// Notes an error of the dynamic wallpaper in a small log file next to the settings, so a
    /// hiccup that shows for a moment on the desktop (like the sky dropping away for a few
    /// seconds) can be traced afterwards. Kept small: it starts over once it's grown too big.
    /// </summary>
    internal static void LogError(string context, Exception ex)
    {
        Debug.WriteLine($"Dynamic wallpaper ({context}): {ex}");
        WriteLog($"{context}: {ex}");
    }

    /// <summary>
    /// Notes something the sky did that can show on the desktop (e.g. rebuilding its graphics, and
    /// why), in the same log as the errors, so that a flicker can be traced to what caused it.
    /// </summary>
    internal static void LogNote(string message)
    {
        Debug.WriteLine($"Dynamic wallpaper: {message}");
        WriteLog(message);
    }

    private static void WriteLog(string message)
    {
        try
        {
            var filePath = Path.Combine(
                Path.GetDirectoryName(StartOptions.Current.SettingsPath)
                    ?? AppContext.BaseDirectory,
                "Wallpaper errors.log"
            );
            var line =
                $"{DateTimeOffset.Now:yyyy-MM-dd HH:mm:ss.fff zzz}  {message}"
                + Environment.NewLine
                + Environment.NewLine;

            lock (LogGate)
            {
                var info = new FileInfo(filePath);
                if (info.Exists && info.Length > MaxLogSize)
                    info.Delete();

                File.AppendAllText(filePath, line);
            }
        }
        catch (Exception logEx) when (logEx is IOException or UnauthorizedAccessException) { }
    }

    private static Rect[] QueryMonitorBounds()
    {
        var seen = new HashSet<Rect>();
        var list = new List<Rect>();
        foreach (var monitor in Afterglow.PlatformInterop.Monitor.GetAll())
        {
            if (
                monitor.TryGetBounds() is { } bounds
                && bounds.Right > bounds.Left
                && bounds.Bottom > bounds.Top
                && seen.Add(bounds)
            )
                list.Add(bounds);
        }

        list.Sort(
            static (a, b) =>
            {
                var cmp = a.Left.CompareTo(b.Left);
                if (cmp != 0)
                    return cmp;
                cmp = a.Top.CompareTo(b.Top);
                if (cmp != 0)
                    return cmp;
                cmp = a.Right.CompareTo(b.Right);
                return cmp != 0 ? cmp : a.Bottom.CompareTo(b.Bottom);
            }
        );

        return list.ToArray();
    }

    private static bool MonitorBoundsEqual(Rect[] a, Rect[] b)
    {
        if (a.Length != b.Length)
            return false;

        for (var i = 0; i < a.Length; i++)
        {
            if (a[i] != b[i])
                return false;
        }

        return true;
    }

    private void RenderLoop(CancellationToken token, AutoResetEvent wakeSignal)
    {
        var backoffSeconds = 5;
        while (!token.IsCancellationRequested)
        {
            var sessionWatch = Stopwatch.StartNew();
            try
            {
                RunRenderSession(token, wakeSignal);
                return;
            }
            catch (Exception ex)
            {
                LogError("Sky renderer (restarting)", ex);
                if (sessionWatch.Elapsed >= TimeSpan.FromSeconds(30))
                    backoffSeconds = 5;

                token.WaitHandle.WaitOne(backoffSeconds * 1000);
                backoffSeconds = Math.Min(60, backoffSeconds * 2);
            }
        }
    }

    private void RunRenderSession(CancellationToken token, AutoResetEvent wakeSignal)
    {
        // Wait for the initial snapshot (e.g., while startup weather loads) before creating the
        // WorkerW host window so the user's wallpaper isn't covered by an undrawn black host.
        while (!token.IsCancellationRequested && _snapshot is null)
            wakeSignal.WaitOne(Timeout.Infinite);

        if (token.IsCancellationRequested)
            return;

        using var host = new WorkerWHost();
        var monitorBounds = QueryMonitorBounds();
        var systemVirtual = WorkerWHost.QueryVirtualBounds();
        var virtualBounds = D3D11SkyRenderer.ResolveVirtualBounds(monitorBounds, systemVirtual);
        var initSync = host.SyncWithDesktop(
            forceReattach: false,
            targetVirtualBounds: virtualBounds
        );
        using var renderer = new D3D11SkyRenderer(
            host.Handle,
            virtualBounds.Width,
            virtualBounds.Height,
            (context, ex) => LogError($"Sky renderer: {context}", ex),
            monitorBounds
        );

        // Retrying a renderer that can't be set up gets slower each time (up to a minute), rather
        // than re-creating the graphics device every 1.5 seconds for as long as it keeps failing
        var notReadyRetries = 0;
        var nextRendererRetryAt = TimeSpan.Zero;

        var surfaceInvalidated = true;
        var topologyCheckRequested = false;
        var lastMonitorBounds = monitorBounds;
        var lastVirtualBounds = virtualBounds;

        host.SurfaceInvalidated += (_, _) =>
        {
            topologyCheckRequested = true;
            wakeSignal.Set();
        };

        // A window moving out of the way shows the desktop: the sky is presented again right away
        // (cheap: the same frame), as Windows doesn't always keep a covered surface's content
        // (e.g. on a hardware overlay plane of an HDR display), which would otherwise show the
        // desktop's own picture until the next frame
        // (and once more after a minimize's animation, by when the window is really gone)
        var revealRequested = false;
        TimeSpan? nextRevealPresentAt = null;
        host.DesktopMayBeRevealed += (_, _) => revealRequested = true;

        var sceneState = new SkySceneState();
        var activityStopwatch = Stopwatch.StartNew();
        var frameStopwatch = Stopwatch.StartNew();
        var lastActivityCheck = TimeSpan.FromSeconds(-10);
        var lastFrameTime = TimeSpan.Zero;
        var cachedPaused = false;
        var cachedCovered = false;
        var lastPresentedAt = TimeSpan.FromDays(-1);
        var hasDeferredRender = false;
        SkyUniforms? lastPresentedUniforms = null;
        bool? lastPresentedSpanMonitors = null;
        RenderSnapshot? lastComputedSnap = null;
        SkyGradient lastComputedGradient = default;

        // Explorer moves/recreates WorkerW asynchronously after WM_DISPLAYCHANGE; run a brief,
        // bounded settle sequence to catch late layout updates, then drop back to 0-wakeup idle.
        int[] settleDelaysMs = [150, 450, 1000, 2000, 3500];
        var maxSettleSpan = TimeSpan.FromSeconds(10);
        var settleIndex = -1;
        TimeSpan? nextSettleAt = null;
        TimeSpan? settleStartedAt = null;
        var settleAnchor = TimeSpan.Zero;

        void ArmSettle(TimeSpan now, bool resetAnchor)
        {
            settleStartedAt ??= now;
            if (now - settleStartedAt.Value >= maxSettleSpan)
            {
                settleIndex = -1;
                nextSettleAt = null;
                return;
            }

            if (resetAnchor || settleIndex < 0)
            {
                settleAnchor = now;
                settleIndex = 0;
                nextSettleAt = now + TimeSpan.FromMilliseconds(settleDelaysMs[0]);
            }
        }

        if (!initSync.IsParentAligned || virtualBounds != systemVirtual)
            ArmSettle(activityStopwatch.Elapsed, resetAnchor: true);

        // When the sky stopped showing (to say how long it was gone once it's back)
        TimeSpan? notShownSince = null;

        // Notes why the sky's graphics are rebuilt (which blanks it for a moment), as it's the
        // desktop changing under it rather than anything the app does
        void LogRebuild(bool handleChanged, bool parentChanged, bool forceReattach)
        {
            if (!handleChanged && !parentChanged)
                return;

            LogNote(
                "Rebuilding the sky's graphics: "
                    + (
                        handleChanged ? "Explorer re-created the desktop layer"
                        : forceReattach ? "the sky was asked to re-attach to the desktop"
                        : "Explorer moved the desktop layer"
                    )
            );
        }

        while (!token.IsCancellationRequested)
        {
            host.PumpEvents();

            var nowLoop = activityStopwatch.Elapsed;
            var forceReattach = _surfaceReattachRequested;
            if (forceReattach)
                _surfaceReattachRequested = false;
            if (host.ConsumePendingForceReattach())
                forceReattach = true;

            var settleDue = nextSettleAt is { } due && nowLoop >= due;
            if (forceReattach || topologyCheckRequested || settleDue)
            {
                if (forceReattach || topologyCheckRequested)
                {
                    settleStartedAt = nowLoop;
                    ArmSettle(nowLoop, resetAnchor: true);

                    // (presented again, which is cheap, in case the desktop layer was hidden and
                    // shown and didn't keep the sky's content)
                    surfaceInvalidated = true;
                }

                topologyCheckRequested = false;

                var currentMonitors = QueryMonitorBounds();
                var currentSystemVirtual = WorkerWHost.QueryVirtualBounds();
                var isHeadless =
                    currentMonitors.Length == 0
                    && currentSystemVirtual.Width <= 1
                    && currentSystemVirtual.Height <= 1;

                if (isHeadless)
                {
                    monitorBounds = currentMonitors;
                    lastMonitorBounds = currentMonitors;
                    surfaceInvalidated = true;
                    settleIndex = -1;
                    nextSettleAt = null;
                    settleStartedAt = null;
                }
                else
                {
                    var currentVirtual = D3D11SkyRenderer.ResolveVirtualBounds(
                        currentMonitors,
                        currentSystemVirtual
                    );
                    var sync = host.SyncWithDesktop(forceReattach, currentVirtual);
                    var layoutChanged =
                        sync.HandleChanged
                        || sync.ParentChanged
                        || sync.BoundsChanged
                        || currentVirtual != lastVirtualBounds
                        || !MonitorBoundsEqual(currentMonitors, lastMonitorBounds);

                    if (layoutChanged || forceReattach)
                    {
                        monitorBounds = currentMonitors;
                        lastMonitorBounds = currentMonitors;
                        lastVirtualBounds = currentVirtual;
                        virtualBounds = currentVirtual;
                        LogRebuild(sync.HandleChanged, sync.ParentChanged, forceReattach);
                        renderer.RebindTarget(
                            host.Handle,
                            currentVirtual.Width,
                            currentVirtual.Height,
                            forceRecreate: sync.HandleChanged || sync.ParentChanged,
                            forceResize: sync.BoundsChanged || layoutChanged || forceReattach,
                            monitorBounds: currentMonitors
                        );
                        surfaceInvalidated = true;

                        if (settleDue && layoutChanged)
                            ArmSettle(nowLoop, resetAnchor: true);
                    }
                    else if (settleDue)
                    {
                        settleIndex++;
                        var nextAt =
                            settleIndex < settleDelaysMs.Length
                                ? settleAnchor
                                    + TimeSpan.FromMilliseconds(settleDelaysMs[settleIndex])
                                : (TimeSpan?)null;
                        if (
                            nextAt is { } validNext
                            && settleStartedAt is { } started
                            && validNext - started < maxSettleSpan
                        )
                        {
                            nextSettleAt = validNext;
                        }
                        else
                        {
                            settleIndex = -1;
                            nextSettleAt = null;
                            settleStartedAt = null;
                        }
                    }
                }
            }
            else if (nextSettleAt is null && !host.IsAttachedAndVisible())
            {
                var currentMonitors = QueryMonitorBounds();
                var currentSystemVirtual = WorkerWHost.QueryVirtualBounds();
                if (
                    currentMonitors.Length == 0
                    && currentSystemVirtual.Width <= 1
                    && currentSystemVirtual.Height <= 1
                )
                {
                    monitorBounds = currentMonitors;
                    lastMonitorBounds = currentMonitors;
                    surfaceInvalidated = true;
                }
                else
                {
                    var currentVirtual = D3D11SkyRenderer.ResolveVirtualBounds(
                        currentMonitors,
                        currentSystemVirtual
                    );
                    var sync = host.SyncWithDesktop(
                        forceReattach: false,
                        targetVirtualBounds: currentVirtual
                    );
                    monitorBounds = currentMonitors;
                    lastMonitorBounds = currentMonitors;
                    lastVirtualBounds = currentVirtual;
                    virtualBounds = currentVirtual;

                    // (the device is only rebuilt when the window itself was re-created or moved)
                    LogRebuild(sync.HandleChanged, sync.ParentChanged, forceReattach: false);
                    renderer.RebindTarget(
                        host.Handle,
                        currentVirtual.Width,
                        currentVirtual.Height,
                        forceRecreate: sync.HandleChanged || sync.ParentChanged,
                        forceResize: true,
                        monitorBounds: currentMonitors
                    );
                    surfaceInvalidated = true;
                    settleStartedAt = nowLoop;
                    ArmSettle(nowLoop, resetAnchor: true);
                }
            }

            if (nextRevealPresentAt is { } revealDue && activityStopwatch.Elapsed >= revealDue)
            {
                nextRevealPresentAt = null;
                revealRequested = true;
            }
            else if (revealRequested)
            {
                nextRevealPresentAt = activityStopwatch.Elapsed + TimeSpan.FromMilliseconds(300);
            }

            if (revealRequested)
            {
                revealRequested = false;
                surfaceInvalidated = true;
                // (not held back for being covered: the window covering it is going)
                lastPresentedAt = TimeSpan.FromDays(-1);
            }

            var snap = _snapshot;
            if (snap is null)
            {
                host.WaitForMessageOrSignal(wakeSignal, Timeout.Infinite);
                lastFrameTime = frameStopwatch.Elapsed;
                continue;
            }

            var immediate = snap.Target.IsImmediate;
            var nowFrame = frameStopwatch.Elapsed;
            var dt = (nowFrame - lastFrameTime).TotalSeconds;
            lastFrameTime = nowFrame;

            if (lastComputedSnap is null || lastComputedSnap.Sequence != snap.Sequence)
            {
                lastComputedGradient = ComputeGradientForSnapshot(snap);
                lastComputedSnap = snap;
                _renderedGradientCache = new RenderedGradientCache(snap, lastComputedGradient);

                if (snap.ForceJump)
                    sceneState.Snap(lastComputedGradient);
            }

            if (immediate)
            {
                sceneState.Snap(lastComputedGradient);
            }
            else if (!sceneState.IsSettled(lastComputedGradient))
            {
                sceneState.Step(dt, lastComputedGradient);
            }

            var spanMonitors = _spanMonitors;
            var modeChanged = lastPresentedSpanMonitors != spanMonitors;
            var uniforms = BuildUniforms(
                sceneState.CurrentGradient,
                virtualBounds.Width,
                virtualBounds.Height
            );
            var needsPresent =
                surfaceInvalidated
                || modeChanged
                || lastPresentedUniforms is not { } prev
                || !uniforms.Equals(prev);

            if (needsPresent)
            {
                var elapsed = activityStopwatch.Elapsed;
                if (
                    immediate
                    || surfaceInvalidated
                    || modeChanged
                    || hasDeferredRender
                    || elapsed - lastActivityCheck >= TimeSpan.FromSeconds(1)
                )
                {
                    lastActivityCheck = elapsed;
                    cachedPaused = !immediate && ShouldPauseGpuRendering();
                    cachedCovered = !immediate && !cachedPaused && IsDesktopCovered();
                }

                // While windows cover every display, the sky is still drawn now and then, so
                // that it's up to date (rather than as it was minutes ago, e.g. during a sunset)
                // the moment they're minimized
                var isHeldWhileCovered =
                    cachedCovered && elapsed - lastPresentedAt < CoveredPresentInterval;

                if (
                    cachedPaused
                    || isHeldWhileCovered
                    || (!renderer.IsReady && elapsed < nextRendererRetryAt)
                )
                {
                    hasDeferredRender = true;
                }
                else if (renderer.Render(in uniforms, monitorBounds, virtualBounds, spanMonitors))
                {
                    lastPresentedUniforms = uniforms;
                    lastPresentedSpanMonitors = spanMonitors;
                    lastPresentedAt = elapsed;
                    surfaceInvalidated = false;
                    hasDeferredRender = false;
                    notReadyRetries = 0;

                    if (notShownSince is { } since)
                    {
                        LogNote(
                            $"The sky is showing again (after {(elapsed - since).TotalMilliseconds:F0} ms)"
                        );
                        notShownSince = null;
                    }
                }
                else
                {
                    hasDeferredRender = true;
                    notReadyRetries = renderer.IsReady ? 0 : notReadyRetries + 1;
                    if (notReadyRetries > 0)
                    {
                        notShownSince ??= elapsed;
                        nextRendererRetryAt = elapsed + GetRendererRetryDelay(notReadyRetries);
                    }
                }
            }
            else
            {
                hasDeferredRender = false;
            }

            var isAnimating = !sceneState.IsSettled(lastComputedGradient);
            _isSkyTransitioning = isAnimating;
            Volatile.Write(ref _lastProcessedSnapshotSeq, snap.Sequence);
            var isPendingPresent = surfaceInvalidated || lastPresentedSpanMonitors != spanMonitors;
            var isDisplayOrSessionPaused = !immediate && (_isDisplayOff || _isSessionLocked);
            var waitTimeoutMs =
                isDisplayOrSessionPaused ? Timeout.Infinite
                : hasDeferredRender
                    ? (
                        notReadyRetries > 0
                            ? Math.Max(
                                1,
                                (int)
                                    Math.Ceiling(
                                        (
                                            nextRendererRetryAt - activityStopwatch.Elapsed
                                        ).TotalMilliseconds
                                    )
                            )
                            : 1500
                    )
                : (snap.Target.IsPreviewPlaying || isPendingPresent) ? 33
                : isAnimating ? 500
                : Timeout.Infinite;

            if (nextRevealPresentAt is { } nextReveal)
            {
                var revealMs = Math.Max(
                    1,
                    (int)Math.Ceiling((nextReveal - activityStopwatch.Elapsed).TotalMilliseconds)
                );
                if (waitTimeoutMs == Timeout.Infinite || revealMs < waitTimeoutMs)
                    waitTimeoutMs = revealMs;
            }

            if (nextSettleAt is { } nextCheck)
            {
                var remainingMs = Math.Max(
                    1,
                    (int)Math.Ceiling((nextCheck - activityStopwatch.Elapsed).TotalMilliseconds)
                );
                if (waitTimeoutMs == Timeout.Infinite || remainingMs < waitTimeoutMs)
                    waitTimeoutMs = remainingMs;
            }

            // True 0-wakeup idle once settled and outside the post-display-change settle window
            host.WaitForMessageOrSignal(wakeSignal, waitTimeoutMs);
        }
    }

    /// <summary>
    /// How long to wait before trying again to draw the sky, after the given number of attempts
    /// in a row that couldn't (1 for the first). A failure is usually a passing one (e.g. the
    /// desktop layer being re-created), so the first retries come quickly, to keep the sky from
    /// being gone for longer than a blink, and only then slow down (up to a minute), rather than
    /// re-creating the graphics device over and over while something is really wrong.
    /// </summary>
    internal static TimeSpan GetRendererRetryDelay(int attempt) =>
        attempt switch
        {
            <= 1 => TimeSpan.FromMilliseconds(100),
            2 => TimeSpan.FromMilliseconds(400),
            _ => TimeSpan.FromMilliseconds(Math.Min(60_000, 1500L << Math.Min(attempt - 3, 6))),
        };

    // How often the sky is drawn while windows cover every display (it's not seen, but is
    // there, up to date, as soon as they're minimized)
    private static readonly TimeSpan CoveredPresentInterval = TimeSpan.FromSeconds(10);

    // Whether the sky can't be seen at all, nor will be the moment anything changes on screen
    private bool ShouldPauseGpuRendering() =>
        InputDesktop.IsLocked()
        || _isDisplayOff
        || UserActivity.IsScreenSaverRunning()
        || Afterglow.PlatformInterop.Monitor.GetAll().Count == 0;

    // Whether windows cover every display (e.g. a maximized window on each)
    private static bool IsDesktopCovered() =>
        DesktopCoverage.GetCoveredMonitorBounds().Count
        >= Afterglow.PlatformInterop.Monitor.GetAll().Count;

    private static SkyGradient ComputeGradientForSnapshot(RenderSnapshot snap) =>
        ComputeGradient(snap.Target);

    /// <summary>
    /// The sky as the wallpaper draws it now (or at the time stepped to), with the weather, the
    /// moon and the glow of towns, or <c>null</c> while it's waiting for the weather. It's
    /// worked out the same way as the wallpaper's, so that a preview of it matches it.
    /// </summary>
    public SkyGradient? ComputeCurrentGradient() =>
        _getTarget?.Invoke() is { } target ? ComputeGradient(target) : null;

    private static SkyGradient ComputeGradient(WallpaperTarget target)
    {
        var instant = target.Instant ?? DateTimeOffset.Now;
        var loc = target.Location;
        var conditions = target.Weather;

        if (loc is { IsValid: true } validLoc && target.SunElevation > -1.0)
        {
            conditions = conditions with
            {
                EclipseCoverage = Astronomy.EstimateSolarEclipseCoverage(validLoc, instant),
            };
        }

        var sunAzimuth =
            target.SunAzimuth
            ?? (
                loc is { IsValid: true } vLoc
                    ? Astronomy.ComputeSolarPosition(vLoc, instant).Azimuth
                    : 180.0
            );

        return DynamicWallpaper.ComputeSkyGradient(
            target.SunElevation,
            sunAzimuth,
            instant,
            loc,
            conditions,
            includeMoonlight: true,
            alignHorizonWithSunAzimuth: true,
            includeLightPollution: true,
            includeAurora: true,
            viewAzimuthDeg: null
        );
    }

    internal static SkyUniforms BuildUniforms(SkyGradient g, int virtualWidth, int virtualHeight)
    {
        static Vector4 ToLinearVec4(SkyColor c, float w)
        {
            var (r, gr, b) = c.ToLinearRgb();
            return new Vector4(r, gr, b, w);
        }

        var (bw, bh) = D3D11SkyRenderer.ComputeBackBufferSize(virtualWidth, virtualHeight);
        return new SkyUniforms
        {
            Stop0 = ToLinearVec4(g.Zenith, 0.00f),
            Stop1 = ToLinearVec4(g.Upper, 0.22f),
            Stop2 = ToLinearVec4(g.Mid, 0.45f),
            Stop3 = ToLinearVec4(g.Lower, 0.68f),
            Stop4 = ToLinearVec4(g.NearHorizon, 0.86f),
            Stop5 = ToLinearVec4(g.Horizon, 1.00f),
            GlowColor = ToLinearVec4(g.Glow, (float)g.GlowStrength),
            ViewportAndSun = new Vector4(
                bw,
                bh,
                (float)g.SunHorizontalPosition,
                (float)g.GlowSpread
            ),
        };
    }

    /// <summary>
    /// Renders the sky (as <see cref="RenderGradientToPng" /> draws it) to RGBA pixels, row by
    /// row from the top (e.g. for the preview in the settings).
    /// </summary>
    internal static byte[] RenderGradientPixels(SkyGradient gradient, int w, int h)
    {
        Span<(float R, float G, float B)> cols = stackalloc (float, float, float)[6];
        cols[0] = gradient.Zenith.ToLinearRgb();
        cols[1] = gradient.Upper.ToLinearRgb();
        cols[2] = gradient.Mid.ToLinearRgb();
        cols[3] = gradient.Lower.ToLinearRgb();
        cols[4] = gradient.NearHorizon.ToLinearRgb();
        cols[5] = gradient.Horizon.ToLinearRgb();
        ReadOnlySpan<float> pos = [0.00f, 0.22f, 0.45f, 0.68f, 0.86f, 1.00f];

        Span<float> dR = stackalloc float[5],
            dG = stackalloc float[5],
            dB = stackalloc float[5];
        for (var i = 0; i < 5; i++)
        {
            var invH = 1.0f / (pos[i + 1] - pos[i]);
            dR[i] = (cols[i + 1].R - cols[i].R) * invH;
            dG[i] = (cols[i + 1].G - cols[i].G) * invH;
            dB[i] = (cols[i + 1].B - cols[i].B) * invH;
        }

        Span<float> mR = stackalloc float[6],
            mG = stackalloc float[6],
            mB = stackalloc float[6];
        mR[0] = dR[0];
        mG[0] = dG[0];
        mB[0] = dB[0];
        mR[5] = dR[4];
        mG[5] = dG[4];
        mB[5] = dB[4];
        for (var k = 1; k < 5; k++)
        {
            mR[k] = MonotoneSlope(dR[k - 1], dR[k]);
            mG[k] = MonotoneSlope(dG[k - 1], dG[k]);
            mB[k] = MonotoneSlope(dB[k - 1], dB[k]);
        }

        var glowLin = gradient.Glow.ToLinearRgb();
        var strength = (float)gradient.GlowStrength;
        var sunX = (float)gradient.SunHorizontalPosition;
        var spread = MathF.Max(0.5f, (float)gradient.GlowSpread);
        var aspect = w / (float)h;

        var rgba = new byte[w * h * 4];

        for (var py = 0; py < h; py++)
        {
            var y = h > 1 ? (float)py / (h - 1) : 0f;
            var seg =
                y <= pos[1] ? 0
                : y <= pos[2] ? 1
                : y <= pos[3] ? 2
                : y <= pos[4] ? 3
                : 4;
            var segH = pos[seg + 1] - pos[seg];
            var t = Math.Clamp((y - pos[seg]) / segH, 0f, 1f);
            var t2 = t * t;
            var t3 = t2 * t;
            var h00 = 2f * t3 - 3f * t2 + 1f;
            var h10 = t3 - 2f * t2 + t;
            var h01 = -2f * t3 + 3f * t2;
            var h11 = t3 - t2;

            var baseR = MathF.Max(
                0f,
                h00 * cols[seg].R
                    + h10 * segH * mR[seg]
                    + h01 * cols[seg + 1].R
                    + h11 * segH * mR[seg + 1]
            );
            var baseG = MathF.Max(
                0f,
                h00 * cols[seg].G
                    + h10 * segH * mG[seg]
                    + h01 * cols[seg + 1].G
                    + h11 * segH * mG[seg + 1]
            );
            var baseB = MathF.Max(
                0f,
                h00 * cols[seg].B
                    + h10 * segH * mB[seg]
                    + h01 * cols[seg + 1].B
                    + h11 * segH * mB[seg + 1]
            );

            for (var px = 0; px < w; px++)
            {
                var r = baseR;
                var gr = baseG;
                var b = baseB;

                if (strength > 0.001f)
                {
                    var u = w > 1 ? (float)px / (w - 1) : 0.5f;
                    var dx = (u - sunX) * aspect * (0.55f / spread);
                    var dy = (y - 0.98f) * (1.35f / spread);
                    var dist = MathF.Sqrt(dx * dx + dy * dy);
                    var radial = MathF.Exp(-dist * 2.65f) * strength;
                    var horiz = MathF.Exp(-MathF.Abs(1f - y) * (4.2f / spread)) * strength * 0.40f;
                    var mask = Math.Clamp(radial * 0.65f + horiz * 0.35f, 0f, 1f);
                    r += (glowLin.R - r) * mask;
                    gr += (glowLin.G - gr) * mask;
                    b += (glowLin.B - b) * mask;
                }

                var idx = (py * w + px) * 4;
                rgba[idx] = Dither(LinearToSrgb(r) * 255f, px, py, 0);
                rgba[idx + 1] = Dither(LinearToSrgb(gr) * 255f, px, py, 1);
                rgba[idx + 2] = Dither(LinearToSrgb(b) * 255f, px, py, 2);
                rgba[idx + 3] = 255;
            }
        }

        return rgba;
    }

    /// <summary>
    /// Renders a 6-stop linear-light monotone cubic Hermite sky gradient with directional glow and
    /// 8x8 Bayer dithering to a PNG file (used for Lock Screen synchronization).
    /// </summary>
    internal static void RenderGradientToPng(
        SkyGradient gradient,
        int width,
        int height,
        string filePath
    )
    {
        var w = Math.Max(64, width);
        var h = Math.Max(64, height);
        Directory.CreateDirectory(Path.GetDirectoryName(filePath)!);

        var info = new SKImageInfo(w, h, SKColorType.Rgba8888, SKAlphaType.Opaque);
        using var bitmap = new SKBitmap(info);

        var rgba = RenderGradientPixels(gradient, w, h);
        var pixels = bitmap.GetPixels();
        var rowBytes = bitmap.RowBytes;
        for (var py = 0; py < h; py++)
            System.Runtime.InteropServices.Marshal.Copy(
                rgba,
                py * w * 4,
                pixels + py * rowBytes,
                w * 4
            );

        using var pixmap = bitmap.PeekPixels();
        using var data =
            pixmap.Encode(new SKPngEncoderOptions(SKPngEncoderFilterFlags.Sub, 1))
            ?? throw new InvalidOperationException("Failed to encode the lock screen wallpaper.");

        var tempPath = $"{filePath}.{Guid.NewGuid():N}.tmp";
        try
        {
            using (var stream = File.Create(tempPath))
                data.SaveTo(stream);
            File.Move(tempPath, filePath, true);
        }
        catch
        {
            TryDelete(tempPath);
            throw;
        }
    }

    private static float MonotoneSlope(float d0, float d1)
    {
        if (d0 * d1 <= 0f)
            return 0f;
        var avg = 0.5f * (d0 + d1);
        var denom = d0 + d1;
        var harm = MathF.Abs(denom) > 1e-5f ? 2f * d0 * d1 / denom : 0f;
        return avg + (harm - avg) * 0.5f;
    }

    private static float LinearToSrgb(float c)
    {
        var clamped = Math.Clamp(c, 0f, 1f);
        return clamped <= 0.0031308f
            ? clamped * 12.92f
            : 1.055f * MathF.Pow(clamped, 1f / 2.4f) - 0.055f;
    }

    private static readonly float[] Bayer = CreateBayer();

    private static float[] CreateBayer()
    {
        int[] quadrants = [0, 2, 3, 1];
        var matrix = new float[64];

        for (var y = 0; y < 8; y++)
        for (var x = 0; x < 8; x++)
        {
            var value = 0;
            for (var bit = 0; bit < 3; bit++)
                value = value * 4 + quadrants[((y >> (2 - bit)) & 1) * 2 + ((x >> (2 - bit)) & 1)];

            matrix[y * 8 + x] = (value + 0.5f) / 64;
        }

        return matrix;
    }

    private static byte Dither(float value, int x, int y, int channel)
    {
        var threshold = Bayer[((y + channel * 3) & 7) * 8 + ((x + channel * 5) & 7)];
        return (byte)Math.Clamp(MathF.Floor(value + threshold), 0, 255);
    }

    private async Task RunLockedAsync(Action action)
    {
        await _syncLock.WaitAsync();
        try
        {
            await Task.Run(action);
        }
        catch (Exception ex)
        {
            LogError("Restoring the desktop", ex);
        }
        finally
        {
            _syncLock.Release();
        }
    }

    public static void RestoreDesktop()
    {
        var dirPath = GetDirPath();

        try
        {
            RestoreAccentColor(dirPath);
        }
        catch (Exception ex)
        {
            Debug.WriteLine($"Dynamic wallpaper: {ex}");
        }

        try
        {
            RestoreLockScreen(dirPath);
        }
        catch (Exception ex)
        {
            Debug.WriteLine($"Dynamic wallpaper: {ex}");
        }

        try
        {
            RestoreWallpapers(dirPath);
        }
        catch (Exception ex)
        {
            Debug.WriteLine($"Dynamic wallpaper: {ex}");
        }

        try
        {
            RestoreSlideshow(dirPath);
        }
        catch (Exception ex)
        {
            Debug.WriteLine($"Dynamic wallpaper: {ex}");
        }
    }

    // Windows' slideshow (of the wallpaper under the sky) changes pictures by fading the next one
    // in over the desktop, which shows through the sky for a moment until it's drawn again. While
    // the sky is drawn, the slideshow is held on its picture (its interval stretched as far as it
    // goes), and its own interval is kept to put back when the sky is turned off or the app exits.
    // (A slideshow that isn't on is held too, which changes nothing.)
    private static void HoldSlideshow(string dirPath)
    {
        using var desktop = DesktopWallpaper.TryCreate();
        if (desktop?.SlideshowInterval is not { } interval)
            return;

        // (already held, e.g. by a run of the app that didn't get to put it back)
        if (interval >= DesktopWallpaper.LongestSlideshowInterval)
            return;

        Directory.CreateDirectory(dirPath);
        File.WriteAllText(
            Path.Combine(dirPath, OriginalSlideshowIntervalFileName),
            ((long)interval.TotalMilliseconds).ToString(CultureInfo.InvariantCulture)
        );

        desktop.SlideshowInterval = DesktopWallpaper.LongestSlideshowInterval;
        LogNote($"Holding Windows' slideshow while the sky is drawn (it was every {interval})");
    }

    private static void RestoreSlideshow(string dirPath)
    {
        var filePath = Path.Combine(dirPath, OriginalSlideshowIntervalFileName);
        if (!File.Exists(filePath))
            return;

        // (kept for later while Explorer isn't there to put it back)
        using var desktop = DesktopWallpaper.TryCreate();
        if (desktop?.SlideshowInterval is not { } interval)
            return;

        // The interval is only put back while it's still the one this app set: one the user has
        // chosen since then is theirs to keep
        if (
            interval >= DesktopWallpaper.LongestSlideshowInterval
            && long.TryParse(
                File.ReadAllText(filePath).Trim(),
                NumberStyles.None,
                CultureInfo.InvariantCulture,
                out var milliseconds
            )
            && milliseconds > 0
        )
        {
            desktop.SlideshowInterval = TimeSpan.FromMilliseconds(milliseconds);
        }

        File.Delete(filePath);
    }

    private bool SetLockScreen(string imagePath)
    {
        if (!IsLockScreenMatched || !File.Exists(imagePath))
            return false;

        var appliedPath = Path.Combine(_dirPath, AppliedLockScreenFileName);
        var originalPath = Path.Combine(_dirPath, OriginalLockScreenFileName);
        if (!File.Exists(appliedPath) && !File.Exists(originalPath))
            LockScreenImage.TrySave(originalPath);

        if (!LockScreenImage.TrySet(imagePath))
            return false;

        File.WriteAllText(appliedPath, imagePath);
        return true;
    }

    private static void RestoreLockScreen(string dirPath)
    {
        var appliedPath = Path.Combine(dirPath, AppliedLockScreenFileName);
        var originalPath = Path.Combine(dirPath, OriginalLockScreenFileName);

        if (
            File.Exists(appliedPath)
            && File.Exists(originalPath)
            && !LockScreenImage.TrySet(originalPath)
        )
            return;

        TryDelete(appliedPath);
        TryDelete(originalPath);
    }

    private static string? TryReadAppliedLockScreen(string dirPath)
    {
        try
        {
            var filePath = Path.Combine(dirPath, AppliedLockScreenFileName);
            return File.Exists(filePath) ? File.ReadAllText(filePath).Trim() : null;
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            return null;
        }
    }

    private static void RestoreWallpapers(string dirPath, bool includeLockScreen = true)
    {
        if (!Directory.Exists(dirPath))
            return;

        var filePath = Path.Combine(dirPath, OriginalWallpapersFileName);
        if (File.Exists(filePath))
        {
            using var desktop = DesktopWallpaper.TryCreate();
            if (desktop is null)
                return;

            var originals = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
            foreach (var line in File.ReadAllLines(filePath))
            {
                var parts = line.Split('\t', 2);
                if (parts.Length != 2)
                    continue;

                if (parts[0] == "position")
                {
                    if (int.TryParse(parts[1], out var position))
                        desktop.Position = position;

                    continue;
                }

                originals[parts[0]] = parts[1];
            }

            var connected = desktop.GetMonitors().Select(m => m.Id).ToArray();
            var images = connected
                .Select(id => (Id: id, Path: originals.GetValueOrDefault(id)))
                .ToArray();

            var known = images.Where(i => i.Path is not null).ToArray();
            if (known.Length > 0 && known.All(i => i.Path == ""))
            {
                DesktopWallpaper.ShowSolidColor();
            }
            else
            {
                foreach (var (id, path) in images)
                {
                    // A display that wasn't recorded (e.g. connected since) still has its own
                    // wallpaper, which is left alone
                    if (path is null)
                        continue;

                    var image =
                        !string.IsNullOrEmpty(path) && File.Exists(path)
                            ? path
                            : DesktopWallpaper.TryGetDefaultWallpaper();

                    if (image is not null)
                        desktop.SetWallpaper(id, image);
                }
            }

            File.Delete(filePath);
        }

        foreach (var imagePath in Directory.EnumerateFiles(dirPath))
        {
            if (
                !includeLockScreen
                && string.Equals(
                    Path.GetFileName(imagePath),
                    LockScreenImageFileName,
                    StringComparison.OrdinalIgnoreCase
                )
            )
                continue;

            if (
                imagePath.EndsWith(".png", StringComparison.OrdinalIgnoreCase)
                || imagePath.EndsWith(".jpg", StringComparison.OrdinalIgnoreCase)
                || imagePath.EndsWith(".tmp", StringComparison.OrdinalIgnoreCase)
            )
                TryDelete(imagePath);
        }
    }

    private static void RestoreAccentColor(string dirPath)
    {
        var applied = TryReadAppliedAccentColor(dirPath);
        TryDelete(Path.Combine(dirPath, AppliedAccentColorFileName));

        var filePath = Path.Combine(dirPath, OriginalAccentColorFileName);
        if (!File.Exists(filePath))
            return;

        // The accent is only put back while it's still the one this app set: one the user has
        // chosen since then is theirs to keep
        if (applied is null || AccentColor.TryGetCurrent() is not { } current || current == applied)
            AccentColor.Restore(File.ReadAllText(filePath));

        File.Delete(filePath);
    }

    private static uint? TryReadAppliedAccentColor(string dirPath)
    {
        try
        {
            var filePath = Path.Combine(dirPath, AppliedAccentColorFileName);
            return
                File.Exists(filePath)
                && uint.TryParse(
                    File.ReadAllText(filePath).Trim(),
                    NumberStyles.None,
                    CultureInfo.InvariantCulture,
                    out var value
                )
                ? value
                : null;
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            return null;
        }
    }

    private WallpaperColor? TryGetStillAppliedAccentColor()
    {
        if (TryReadAppliedAccentColor(_dirPath) is not { } value)
            return null;

        if (AccentColor.TryGetCurrent() != value)
            return null;

        return new WallpaperColor(
            (byte)(value & 0xFF),
            (byte)((value >> 8) & 0xFF),
            (byte)((value >> 16) & 0xFF)
        );
    }

    private bool SetAccentColor(WallpaperColor color)
    {
        Directory.CreateDirectory(_dirPath);

        var originalPath = Path.Combine(_dirPath, OriginalAccentColorFileName);
        var appliedPath = Path.Combine(_dirPath, AppliedAccentColorFileName);
        var lastApplied = TryReadAppliedAccentColor(_dirPath);

        if (
            !File.Exists(originalPath)
            || (
                lastApplied is not null
                && AccentColor.TryGetCurrent() is { } current
                && current != lastApplied
            )
        )
        {
            File.WriteAllText(originalPath, AccentColor.Save());
        }

        if (!AccentColor.Set(color.Red, color.Green, color.Blue))
            return false;

        File.WriteAllText(
            appliedPath,
            AccentColor
                .ToValue(color.Red, color.Green, color.Blue)
                .ToString(CultureInfo.InvariantCulture)
        );

        return true;
    }

    private static void TryDelete(string filePath)
    {
        try
        {
            if (File.Exists(filePath))
                File.Delete(filePath);
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            Debug.WriteLine($"Dynamic wallpaper: {ex}");
        }
    }

    public void Dispose()
    {
        if (Interlocked.Exchange(ref _isDisposed, 1) != 0)
            return;

        StopRenderWorker();
        if (Dispatcher.UIThread.CheckAccess())
        {
            _targetTimer?.Stop();
            _accentDebounceTimer?.Stop();
        }

        _settingsSubscription.Dispose();
        _sessionSubscription?.Dispose();

        // (the slideshow goes on once the sky is no longer drawn over it; anything else restored
        // stays as it is, as it's still the sky's when the app runs again)
        if (_isSlideshowHeld)
        {
            // (after holding it, if that's still under way)
            var isLocked = _syncLock.Wait(TimeSpan.FromSeconds(2));
            try
            {
                RestoreSlideshow(_dirPath);
            }
            catch (Exception ex)
            {
                LogError("Restoring the slideshow", ex);
            }
            finally
            {
                if (isLocked)
                    _syncLock.Release();
            }
        }
    }
}
