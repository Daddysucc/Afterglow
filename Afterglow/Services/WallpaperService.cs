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

    private sealed record RenderSnapshot(WallpaperTarget Target, long Sequence);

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
    private volatile bool _forceJumpRequested = true;
    private volatile bool _surfaceReattachRequested;
    private volatile bool _isDisplayOff;
    private volatile bool _isSessionLocked;

    private bool _isStarted;
    private volatile bool _isDisposed;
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
    private bool _legacyWallpapersCleaned;

    private SkyKind? _reachedKind;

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

        _isSessionLocked = InputDesktop.IsLocked();
        _sessionSubscription = PowerKit.Disposable.Merge(
            PowerSettingNotification.TryRegister(
                PowerSettingNotification.Ids.ConsoleDisplayStateChanged,
                state =>
                {
                    var isOff = state == 0;
                    if (isOff == _isDisplayOff)
                        return;

                    _isDisplayOff = isOff;
                    if (!isOff)
                    {
                        _forceJumpRequested = true;
                        _surfaceReattachRequested = true;
                    }
                    Dispatcher.UIThread.Post(OnSessionPowerStateChanged);
                }
            ) ?? PowerKit.Disposable.Null,
            SessionEvents.RegisterLock(isLocked =>
            {
                _isSessionLocked = isLocked;
                if (!isLocked)
                    _forceJumpRequested = true;
                Dispatcher.UIThread.Post(OnSessionPowerStateChanged);
            }),
            SessionEvents.RegisterSleep(isSuspending =>
            {
                if (!isSuspending)
                {
                    _forceJumpRequested = true;
                    _surfaceReattachRequested = true;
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

        if (IsEnabled)
        {
            if (!_legacyWallpapersCleaned)
            {
                _legacyWallpapersCleaned = true;
                _ = RunLockedAsync(() => RestoreWallpapers(_dirPath));
            }

            StartRenderWorker();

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

            _isLockScreenRequested = IsLockScreenMatched && !_wasLockScreenMatched;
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
            _lastSteppedTarget = null;
            _reachedKind = null;
            Status = null;
            _appliedAccentColor = null;
            _isAccentRequested = false;
            _wasAccentColorMatched = false;
            _appliedLockScreenImage = null;
            _appliedLockScreenGradient = null;
            _isLockScreenRequested = false;
            _wasLockScreenMatched = false;

            _ = RunLockedAsync(() =>
            {
                RestoreAccentColor(_dirPath);
                RestoreLockScreen(_dirPath);
                RestoreWallpapers(_dirPath);
            });
        }
    }

    public void ShowNow()
    {
        _forceJumpRequested = true;
        NotifyTargetChanged();
    }

    public void NotifyTargetChanged()
    {
        if (!IsEnabled)
            return;

        SampleTargetAndSync();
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
        }

        if (cts is not null)
        {
            cts.Cancel();
            signal?.Set();
            thread?.Join(TimeSpan.FromSeconds(2));
            cts.Dispose();
            signal?.Dispose();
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

        if (_wasImmediate && !target.IsImmediate)
        {
            _isAccentRequested = true;
            _forceJumpRequested = true;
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

        var prevSnap = _snapshot;
        if (prevSnap is null || prevSnap.Target != target)
        {
            var seq = Interlocked.Increment(ref _snapshotSeq);
            _snapshot = new RenderSnapshot(target, seq);
            _wakeSignal?.Set();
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
        _reachedKind ??= targetKind;
        Status = new WallpaperStatus(targetKind, _reachedKind != targetKind ? _reachedKind : null);
        _reachedKind = targetKind;

        SyncAccentAndLockScreen(target);
    }

    private void SyncAccentAndLockScreen(WallpaperTarget target)
    {
        if (_isSyncBusy)
            return;

        var accent = DynamicWallpaper.GetAccentColor(
            DynamicWallpaper.GetAccentTime(target.Stage, target.SunElevation)
        );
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
        if (_isDisposed)
            return;

        _isSyncBusy = true;
        try
        {
            await _syncLock.WaitAsync();
            try
            {
                if (_isDisposed)
                    return;

                await Task.Run(() =>
                {
                    if (accent is { } accentColor && IsAccentColorMatched)
                    {
                        if (SetAccentColor(accentColor))
                            _appliedAccentColor = accentColor;
                        _isAccentRequested = false;
                    }

                    if (lockScreenGradient is { } grad && IsLockScreenMatched)
                    {
                        var bounds =
                            Afterglow
                                .PlatformInterop.Monitor.GetAll()
                                .Select(m => m.TryGetBounds())
                                .FirstOrDefault(b => b is { Left: 0, Top: 0 })
                            ?? Afterglow
                                .PlatformInterop.Monitor.GetAll()
                                .Select(m => m.TryGetBounds())
                                .FirstOrDefault();

                        var w = bounds is { } b1 ? Math.Clamp(b1.Right - b1.Left, 640, 2560) : 1920;
                        var h = bounds is { } b2 ? Math.Clamp(b2.Bottom - b2.Top, 480, 1440) : 1080;
                        var path = Path.Combine(_dirPath, LockScreenImageFileName);

                        RenderGradientToPng(grad, w, h, path);
                        SetLockScreen(path);
                        _appliedLockScreenImage = path;
                        _appliedLockScreenGradient = grad;
                        _isLockScreenRequested = false;
                        _lockScreenSetAt = DateTimeOffset.Now;
                    }
                });
            }
            finally
            {
                _syncLock.Release();
            }
        }
        catch (Exception ex)
        {
            Debug.WriteLine($"Dynamic wallpaper sync: {ex}");
        }
        finally
        {
            _isSyncBusy = false;
        }
    }

    private static Rect[] QueryMonitorBounds()
    {
        var list = new List<Rect>();
        foreach (var monitor in Afterglow.PlatformInterop.Monitor.GetAll())
        {
            if (
                monitor.TryGetBounds() is { } bounds
                && bounds.Right > bounds.Left
                && bounds.Bottom > bounds.Top
            )
                list.Add(bounds);
        }

        return list.ToArray();
    }

    private void RenderLoop(CancellationToken token, AutoResetEvent wakeSignal)
    {
        var backoffSeconds = 5;
        while (!token.IsCancellationRequested)
        {
            try
            {
                RunRenderSession(token, wakeSignal);
                return;
            }
            catch (Exception ex)
            {
                Debug.WriteLine($"Sky wallpaper render session recovered from error: {ex}");
                wakeSignal.WaitOne(backoffSeconds * 1000);
                backoffSeconds = Math.Min(60, backoffSeconds * 2);
            }
        }
    }

    private void RunRenderSession(CancellationToken token, AutoResetEvent wakeSignal)
    {
        using var host = new WorkerWHost();
        var initBounds = host.VirtualBounds;
        var monitorBounds = QueryMonitorBounds();
        using var renderer = new D3D11SkyRenderer(host.Handle, initBounds.Width, initBounds.Height);

        var surfaceInvalidated = true;
        host.SurfaceInvalidated += (_, _) =>
        {
            var (_, _, rw, rh) = host.VirtualBounds;
            monitorBounds = QueryMonitorBounds();
            renderer.RebindTarget(host.Handle, rw, rh);
            surfaceInvalidated = true;
            wakeSignal.Set();
        };

        var sceneState = new SkySceneState();
        var activityStopwatch = Stopwatch.StartNew();
        var frameStopwatch = Stopwatch.StartNew();
        var lastActivityCheck = TimeSpan.FromSeconds(-10);
        var lastFrameTime = TimeSpan.Zero;
        var cachedPaused = false;
        var hasDeferredRender = false;
        SkyUniforms? lastPresentedUniforms = null;
        RenderSnapshot? lastComputedSnap = null;
        SkyGradient lastComputedGradient = default;

        while (!token.IsCancellationRequested)
        {
            host.PumpEvents();

            if (_surfaceReattachRequested)
            {
                _surfaceReattachRequested = false;
                host.Reattach();
                monitorBounds = QueryMonitorBounds();
                var (_, _, rw, rh) = host.VirtualBounds;
                renderer.RebindTarget(host.Handle, rw, rh);
                surfaceInvalidated = true;
            }
            else if (host.EnsureAttached())
            {
                monitorBounds = QueryMonitorBounds();
                var (_, _, rw, rh) = host.VirtualBounds;
                renderer.RebindTarget(host.Handle, rw, rh);
                surfaceInvalidated = true;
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
            }

            if (_forceJumpRequested || immediate)
            {
                sceneState.Snap(lastComputedGradient);
                _forceJumpRequested = false;
            }
            else if (!sceneState.IsSettled(lastComputedGradient))
            {
                sceneState.Step(dt, lastComputedGradient, rate: 3.0);
            }

            var virtualBounds = host.VirtualBounds;
            var uniforms = BuildUniforms(
                sceneState.CurrentGradient,
                virtualBounds.Width,
                virtualBounds.Height
            );
            var needsPresent =
                surfaceInvalidated
                || lastPresentedUniforms is not { } prev
                || !uniforms.Equals(prev);

            if (needsPresent)
            {
                var elapsed = activityStopwatch.Elapsed;
                if (
                    immediate
                    || hasDeferredRender
                    || elapsed - lastActivityCheck >= TimeSpan.FromSeconds(1)
                )
                {
                    lastActivityCheck = elapsed;
                    cachedPaused = !immediate && ShouldPauseGpuRendering();
                }

                if (cachedPaused)
                {
                    hasDeferredRender = true;
                }
                else if (renderer.Render(in uniforms, monitorBounds, virtualBounds))
                {
                    lastPresentedUniforms = uniforms;
                    surfaceInvalidated = false;
                    hasDeferredRender = false;
                }
                else
                {
                    hasDeferredRender = true;
                }
            }
            else
            {
                hasDeferredRender = false;
            }

            var isSettled = sceneState.IsSettled(lastComputedGradient) && !surfaceInvalidated;
            if (snap.Target.IsPreviewPlaying || !isSettled)
            {
                host.WaitForMessageOrSignal(wakeSignal, 33);
            }
            else if (hasDeferredRender)
            {
                host.WaitForMessageOrSignal(wakeSignal, 1500);
            }
            else
            {
                // True 0-wakeup idle until a new snapshot or Win32 display/shell event arrives
                host.WaitForMessageOrSignal(wakeSignal, Timeout.Infinite);
            }
        }
    }

    private bool ShouldPauseGpuRendering()
    {
        if (InputDesktop.IsLocked() || _isDisplayOff || UserActivity.IsScreenSaverRunning())
            return true;

        if (
            _externalApplicationService.TryGetForegroundFullScreenMonitor(out var fsMonitor)
            && fsMonitor is not null
        )
            return true;

        var monitorCount = Afterglow.PlatformInterop.Monitor.GetAll().Count;
        if (monitorCount > 0 && DesktopCoverage.GetCoveredMonitorBounds().Count >= monitorCount)
            return true;

        return false;
    }

    private static SkyGradient ComputeGradientForSnapshot(RenderSnapshot snap)
    {
        var target = snap.Target;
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

        var pixels = bitmap.GetPixels();
        var rowBytes = bitmap.RowBytes;
        var row = new byte[w * 4];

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

                var idx = px * 4;
                row[idx] = Dither(LinearToSrgb(r) * 255f, px, py, 0);
                row[idx + 1] = Dither(LinearToSrgb(gr) * 255f, px, py, 1);
                row[idx + 2] = Dither(LinearToSrgb(b) * 255f, px, py, 2);
                row[idx + 3] = 255;
            }

            System.Runtime.InteropServices.Marshal.Copy(row, 0, pixels + py * rowBytes, row.Length);
        }

        using var pixmap = bitmap.PeekPixels();
        using var data =
            pixmap.Encode(new SKPngEncoderOptions(SKPngEncoderFilterFlags.Sub, 1))
            ?? throw new InvalidOperationException("Failed to encode the lock screen wallpaper.");

        var tempPath = $"{filePath}.{Guid.NewGuid():N}.tmp";
        using (var stream = File.Create(tempPath))
            data.SaveTo(stream);
        File.Move(tempPath, filePath, true);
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
            Debug.WriteLine($"Dynamic wallpaper: {ex}");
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
    }

    private void SetLockScreen(string imagePath)
    {
        if (!IsLockScreenMatched || !File.Exists(imagePath))
            return;

        var appliedPath = Path.Combine(_dirPath, AppliedLockScreenFileName);
        var originalPath = Path.Combine(_dirPath, OriginalLockScreenFileName);
        if (!File.Exists(appliedPath) && !File.Exists(originalPath))
            LockScreenImage.TrySave(originalPath);

        if (LockScreenImage.TrySet(imagePath))
            File.WriteAllText(appliedPath, imagePath);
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

    private static void RestoreWallpapers(string dirPath)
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
                imagePath.EndsWith(".png", StringComparison.OrdinalIgnoreCase)
                || imagePath.EndsWith(".jpg", StringComparison.OrdinalIgnoreCase)
                || imagePath.EndsWith(".tmp", StringComparison.OrdinalIgnoreCase)
            )
                TryDelete(imagePath);
        }
    }

    private static void RestoreAccentColor(string dirPath)
    {
        TryDelete(Path.Combine(dirPath, AppliedAccentColorFileName));

        var filePath = Path.Combine(dirPath, OriginalAccentColorFileName);
        if (!File.Exists(filePath))
            return;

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
        if (_isDisposed)
            return;

        _isDisposed = true;
        StopRenderWorker();
        _targetTimer?.Stop();
        _accentDebounceTimer?.Stop();
        _settingsSubscription.Dispose();
        _sessionSubscription?.Dispose();
    }
}
