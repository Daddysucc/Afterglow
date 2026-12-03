using System;
using System.Runtime.InteropServices;
using System.Threading;
using Afterglow.PlatformInterop.Internal;

namespace Afterglow.PlatformInterop;

public readonly record struct DesktopSyncResult(
    bool HandleChanged,
    bool ParentChanged,
    bool BoundsChanged,
    bool IsParentAligned
);

/// <summary>
/// Hosts a borderless GPU swap-chain window inside Windows' desktop WorkerW layer
/// behind desktop icons, supporting both Windows 10/11 classic WorkerW and Windows 11 24H2+
/// raised desktop hierarchies, with top-level TaskbarCreated / display change recovery and
/// zero-wakeup MsgWaitForMultipleObjectsEx idling.
/// </summary>
public sealed partial class WorkerWHost : IDisposable
{
    private const int WsPopup = unchecked((int)0x80000000);
    private const int WsChild = 0x40000000;
    private const int WsVisible = 0x10000000;
    private const int WsClipsiblings = 0x04000000;
    private const int WsExNoActivate = 0x08000000;
    private const int WsExToolWindow = 0x00000080;
    private const int WsExTransparent = 0x00000020;
    private const int GwlStyle = -16;

    private const int SmXVirtualScreen = 76;
    private const int SmYVirtualScreen = 77;
    private const int SmCxVirtualScreen = 78;
    private const int SmCyVirtualScreen = 79;

    private const uint SwpNoActivate = 0x0010;
    private const uint SwpShowWindow = 0x0040;
    private const uint SwpFrameChanged = 0x0020;
    private const uint SmtoNormal = 0x0000;
    private const int WmEraseBkgnd = 0x0014;
    private const int WmSettingChange = 0x001A;
    private const int WmDisplayChange = 0x007E;
    private const int WmDpiChanged = 0x02E0;
    private const int WmDpiChangedAfterParent = 0x02E3;
    private const int SpiSetDeskWallpaper = 0x0014;
    private const int SpiSetWorkArea = 0x002F;
    private const uint RdwInvalidate = 0x0001;
    private const uint RdwErase = 0x0004;
    private const uint RdwAllChildren = 0x0080;
    private const uint RdwUpdateNow = 0x0100;
    private const nint DpiAwarenessContextPerMonitorAwareV2 = -4;
    private const uint QsAllInput = 0x04FF;
    private const uint MwmoInputAvailable = 0x0004;

    private static readonly nint HwndBottom = 1;

    private delegate nint WndProcDelegate(nint hWnd, uint msg, nint wParam, nint lParam);

    private delegate bool EnumWindowsDelegate(nint hWnd, nint lParam);

    private readonly WndProcDelegate _wndProcDelegate;
    private readonly uint _taskbarCreatedMsg;
    private string? _className;
    private string? _watcherClassName;
    private nint _hwnd;
    private nint _watcherHwnd;
    private nint _parentHwnd;
    private int _pendingForceReattach;
    private bool _disposed;

    public nint Handle => _hwnd;
    public (int X, int Y, int Width, int Height) VirtualBounds { get; private set; }

    public event EventHandler? SurfaceInvalidated;

    public WorkerWHost()
    {
        TrySetPerMonitorV2DpiAwareness();
        _wndProcDelegate = WindowProc;
        _taskbarCreatedMsg = RegisterWindowMessage("TaskbarCreated");
        VirtualBounds = QueryVirtualBounds();

        CreateWatcherWindow();
        CreateHostWindow();
        SyncWithDesktop(forceReattach: true);
    }

    public bool ConsumePendingForceReattach() =>
        Interlocked.Exchange(ref _pendingForceReattach, 0) != 0;

    private static void TrySetPerMonitorV2DpiAwareness()
    {
        try
        {
            SetThreadDpiAwarenessContext(DpiAwarenessContextPerMonitorAwareV2);
        }
        catch (Exception ex) when (ex is EntryPointNotFoundException or DllNotFoundException)
        {
            // Fall back cleanly on older Windows builds without Per-Monitor V2
        }
    }

    public static (int X, int Y, int Width, int Height) QueryVirtualBounds()
    {
        var vx = GetSystemMetrics(SmXVirtualScreen);
        var vy = GetSystemMetrics(SmYVirtualScreen);
        var vw = Math.Max(1, GetSystemMetrics(SmCxVirtualScreen));
        var vh = Math.Max(1, GetSystemMetrics(SmCyVirtualScreen));
        return (vx, vy, vw, vh);
    }

    public void PumpEvents()
    {
        while (PeekMessage(out var msg, 0, 0, 0, 1))
        {
            TranslateMessage(ref msg);
            DispatchMessage(ref msg);
        }
    }

    /// <summary>
    /// Blocks on both a synchronization event and Win32 thread messages without polling,
    /// keeping the STA render thread at 0 wakeups/sec while idle.
    /// </summary>
    public void WaitForMessageOrSignal(WaitHandle signal, int timeoutMs)
    {
        if (_disposed)
            return;

        var safeHandle = signal.SafeWaitHandle;
        var addedRef = false;
        try
        {
            safeHandle.DangerousAddRef(ref addedRef);
            var rawHandle = safeHandle.DangerousGetHandle();
            MsgWaitForMultipleObjectsEx(
                1,
                ref rawHandle,
                unchecked((uint)timeoutMs),
                QsAllInput,
                MwmoInputAvailable
            );
        }
        finally
        {
            if (addedRef)
                safeHandle.DangerousRelease();
        }
    }

    public DesktopSyncResult SyncWithDesktop(
        bool forceReattach = false,
        (int X, int Y, int Width, int Height)? targetVirtualBounds = null
    )
    {
        if (_disposed)
            return new DesktopSyncResult(false, false, false, true);

        var handleChanged = false;
        var parentChanged = false;
        var boundsChanged = false;

        if (_hwnd == 0 || !IsWindow(_hwnd))
        {
            CreateHostWindow();
            handleChanged = _hwnd != 0;
        }

        if (_hwnd == 0)
            return new DesktopSyncResult(handleChanged, false, false, false);

        var progman = FindWindow("Progman", "Program Manager");
        if (progman == 0)
            progman = FindWindow("Progman", null);

        if (progman != 0)
        {
            var expectedParent = FindWallpaperHostWindow(progman);
            if (
                forceReattach
                || expectedParent == 0
                || expectedParent == progman
                || _parentHwnd == 0
                || !IsWindow(_parentHwnd)
                || !IsWindowVisible(_parentHwnd)
            )
            {
                SendMessageTimeout(progman, 0x052C, 0x0D, 0x01, SmtoNormal, 1000, out _);
                expectedParent = FindWallpaperHostWindow(progman);
            }

            if (expectedParent == 0)
                expectedParent = progman;

            var needsAttach =
                handleChanged
                || _parentHwnd != expectedParent
                || GetParent(_hwnd) != expectedParent
                || !IsWindowVisible(_hwnd);

            if (needsAttach)
            {
                ApplyChildHostStyle(_hwnd);
                if (GetParent(_hwnd) != expectedParent)
                    SetParent(_hwnd, expectedParent);

                _parentHwnd = expectedParent;
                parentChanged = true;
            }
        }

        if (_parentHwnd == 0 || !IsWindow(_parentHwnd))
            return new DesktopSyncResult(handleChanged, parentChanged, false, false);

        var rawVirtual = targetVirtualBounds ?? QueryVirtualBounds();
        var expectedVirtual = (
            rawVirtual.X,
            rawVirtual.Y,
            Math.Max(1, rawVirtual.Width),
            Math.Max(1, rawVirtual.Height)
        );
        var (vx, vy, vw, vh) = expectedVirtual;
        var expectedRect = new Rect(vx, vy, vx + vw, vy + vh);

        var hasHostRect = GetWindowRect(_hwnd, out var actualHostRect);
        if (
            handleChanged
            || parentChanged
            || expectedVirtual != VirtualBounds
            || !hasHostRect
            || actualHostRect != expectedRect
        )
        {
            ResizeToBounds(expectedVirtual);
            boundsChanged = true;
        }

        var parentRect = default(Rect);
        var hasParentRect = _parentHwnd != 0 && GetWindowRect(_parentHwnd, out parentRect);
        var hasPostHostRect = GetWindowRect(_hwnd, out var postHostRect);
        var isParentAligned =
            hasParentRect
            && parentRect == expectedRect
            && hasPostHostRect
            && postHostRect == expectedRect;

        return new DesktopSyncResult(handleChanged, parentChanged, boundsChanged, isParentAligned);
    }

    public bool IsAttachedAndVisible() =>
        !_disposed
        && _hwnd != 0
        && IsWindow(_hwnd)
        && _parentHwnd != 0
        && IsWindow(_parentHwnd)
        && GetParent(_hwnd) == _parentHwnd
        && IsWindowVisible(_hwnd);

    public bool EnsureAttached()
    {
        var result = SyncWithDesktop(forceReattach: false);
        return result.HandleChanged || result.ParentChanged || result.BoundsChanged;
    }

    public void ResizeToVirtualDesktop() => ResizeToBounds(QueryVirtualBounds());

    private void ResizeToBounds((int X, int Y, int Width, int Height) bounds)
    {
        if (_hwnd == 0)
            return;

        var expected = (bounds.X, bounds.Y, Math.Max(1, bounds.Width), Math.Max(1, bounds.Height));
        VirtualBounds = expected;
        var (vx, vy, vw, vh) = expected;

        var pt = new NativePt { X = vx, Y = vy };
        if (_parentHwnd != 0)
            ScreenToClient(_parentHwnd, ref pt);

        SetWindowPos(
            _hwnd,
            HwndBottom,
            pt.X,
            pt.Y,
            vw,
            vh,
            SwpNoActivate | SwpShowWindow | SwpFrameChanged
        );
    }

    public bool Reattach()
    {
        var result = SyncWithDesktop(forceReattach: true);
        return result.HandleChanged || result.ParentChanged || result.BoundsChanged;
    }

    private void CreateWatcherWindow()
    {
        var hInstance = GetModuleHandle(null);
        _watcherClassName = "AfterglowDesktopWatcher_" + Guid.NewGuid().ToString("N");

        var wc = new WndClassEx
        {
            CbSize = (uint)Marshal.SizeOf<WndClassEx>(),
            LpfnWndProc = Marshal.GetFunctionPointerForDelegate(_wndProcDelegate),
            HInstance = hInstance,
            LpszClassName = _watcherClassName,
        };

        RegisterClassEx(ref wc);

        // Top-level unshown WS_POPUP reliably receives broadcast TaskbarCreated and WM_DISPLAYCHANGE
        _watcherHwnd = CreateWindowEx(
            WsExNoActivate | WsExToolWindow,
            _watcherClassName,
            "Afterglow Sky Watcher",
            WsPopup,
            0,
            0,
            0,
            0,
            0,
            0,
            hInstance,
            0
        );
    }

    private void CreateHostWindow()
    {
        var hInstance = GetModuleHandle(null);
        if (_className is null)
        {
            _className = "AfterglowDesktopHost_" + Guid.NewGuid().ToString("N");

            var wc = new WndClassEx
            {
                CbSize = (uint)Marshal.SizeOf<WndClassEx>(),
                LpfnWndProc = Marshal.GetFunctionPointerForDelegate(_wndProcDelegate),
                HInstance = hInstance,
                LpszClassName = _className,
            };

            RegisterClassEx(ref wc);
        }

        var (vx, vy, vw, vh) = VirtualBounds;
        _hwnd = CreateWindowEx(
            WsExNoActivate | WsExToolWindow | WsExTransparent,
            _className,
            "Afterglow Sky Surface",
            WsPopup | WsClipsiblings,
            vx,
            vy,
            vw,
            vh,
            0,
            0,
            hInstance,
            0
        );
    }

    private static void ApplyChildHostStyle(nint hwnd)
    {
        var style =
            IntPtr.Size == 8
                ? unchecked((uint)(long)NativeMethods.GetWindowLongPtr(hwnd, GwlStyle))
                : unchecked((uint)NativeMethods.GetWindowLong32(hwnd, GwlStyle));
        style &= ~unchecked((uint)WsPopup);
        style |= (uint)(WsChild | WsVisible | WsClipsiblings);

        if (IntPtr.Size == 8)
            NativeMethods.SetWindowLongPtr(hwnd, GwlStyle, unchecked((nint)(long)style));
        else
            NativeMethods.SetWindowLong32(hwnd, GwlStyle, unchecked((int)style));
    }

    private static nint FindWallpaperHostWindow(nint progman)
    {
        // Windows 11 24H2+ raised desktop keeps SHELLDLL_DefView and its wallpaper WorkerW as
        // children of Progman directly.
        var progmanShellView = FindWindowEx(progman, 0, "SHELLDLL_DefView", null);
        var childWorker = FindWindowEx(progman, 0, "WorkerW", null);
        if (progmanShellView != 0 && childWorker != 0)
            return childWorker;

        nint workerW = 0;

        EnumWindows(
            (topHandle, _) =>
            {
                var shellView = FindWindowEx(topHandle, 0, "SHELLDLL_DefView", null);
                if (shellView != 0)
                    workerW = FindWindowEx(0, topHandle, "WorkerW", null);

                return workerW == 0;
            },
            0
        );

        if (workerW != 0)
            return workerW;

        return childWorker != 0 ? childWorker : progman;
    }

    private nint WindowProc(nint hWnd, uint msg, nint wParam, nint lParam)
    {
        if (msg == WmEraseBkgnd && hWnd == _hwnd)
            return 1;

        var isWatcher = _watcherHwnd == 0 || hWnd == _watcherHwnd;

        if (msg == _taskbarCreatedMsg && isWatcher)
        {
            Interlocked.Exchange(ref _pendingForceReattach, 1);
            SurfaceInvalidated?.Invoke(this, EventArgs.Empty);
        }
        else if (msg == WmDisplayChange && isWatcher)
        {
            Interlocked.Exchange(ref _pendingForceReattach, 1);
            SurfaceInvalidated?.Invoke(this, EventArgs.Empty);
        }
        else if (msg == WmDpiChanged || msg == WmDpiChangedAfterParent)
        {
            SurfaceInvalidated?.Invoke(this, EventArgs.Empty);
        }
        else if (
            msg == WmSettingChange
            && isWatcher
            && (wParam == SpiSetWorkArea || wParam == SpiSetDeskWallpaper)
        )
        {
            SurfaceInvalidated?.Invoke(this, EventArgs.Empty);
        }

        return DefWindowProc(hWnd, msg, wParam, lParam);
    }

    public void Dispose()
    {
        if (_disposed)
            return;

        _disposed = true;
        var hInstance = GetModuleHandle(null);
        var parent = _parentHwnd;
        _parentHwnd = 0;

        if (_watcherHwnd != 0)
        {
            DestroyWindow(_watcherHwnd);
            _watcherHwnd = 0;
        }

        if (_hwnd != 0)
        {
            DestroyWindow(_hwnd);
            _hwnd = 0;
        }

        if (parent != 0 && IsWindow(parent))
            RedrawWindow(parent, 0, 0, RdwInvalidate | RdwErase | RdwAllChildren | RdwUpdateNow);

        if (_watcherClassName is not null)
        {
            UnregisterClass(_watcherClassName, hInstance);
            _watcherClassName = null;
        }

        if (_className is not null)
        {
            UnregisterClass(_className, hInstance);
            _className = null;
        }
    }

    [StructLayout(LayoutKind.Sequential, CharSet = CharSet.Unicode)]
    private struct WndClassEx
    {
        public uint CbSize;
        public uint Style;
        public nint LpfnWndProc;
        public int CbClsExtra;
        public int CbWndExtra;
        public nint HInstance;
        public nint HIcon;
        public nint HCursor;
        public nint HbrBackground;
        public string? LpszMenuName;
        public string LpszClassName;
        public nint HIconSm;
    }

    [StructLayout(LayoutKind.Sequential)]
    private struct NativePt
    {
        public int X;
        public int Y;
    }

    [StructLayout(LayoutKind.Sequential)]
    private struct Msg
    {
        public nint Hwnd;
        public uint Message;
        public nint WParam;
        public nint LParam;
        public uint Time;
        public NativePt Pt;
    }

    [DllImport("user32.dll", CharSet = CharSet.Unicode, SetLastError = true)]
    private static extern ushort RegisterClassEx(ref WndClassEx lpwcx);

    [DllImport("user32.dll", CharSet = CharSet.Unicode, SetLastError = true)]
    private static extern nint CreateWindowEx(
        int dwExStyle,
        string lpClassName,
        string lpWindowName,
        int dwStyle,
        int x,
        int y,
        int nWidth,
        int nHeight,
        nint hWndParent,
        nint hMenu,
        nint hInstance,
        nint lpParam
    );

    [DllImport("user32.dll", SetLastError = true)]
    private static extern bool DestroyWindow(nint hWnd);

    [DllImport("user32.dll", CharSet = CharSet.Unicode)]
    private static extern nint DefWindowProc(nint hWnd, uint uMsg, nint wParam, nint lParam);

    [DllImport("user32.dll", CharSet = CharSet.Unicode)]
    private static extern bool PeekMessage(
        out Msg lpMsg,
        nint hWnd,
        uint wMsgFilterMin,
        uint wMsgFilterMax,
        uint wRemoveMsg
    );

    [DllImport("user32.dll")]
    private static extern bool TranslateMessage(ref Msg lpMsg);

    [DllImport("user32.dll", CharSet = CharSet.Unicode)]
    private static extern nint DispatchMessage(ref Msg lpMsg);

    [DllImport("user32.dll")]
    private static extern int GetSystemMetrics(int nIndex);

    [DllImport("user32.dll", CharSet = CharSet.Unicode, SetLastError = true)]
    private static extern nint FindWindow(string? lpClassName, string? lpWindowName);

    [DllImport("user32.dll", CharSet = CharSet.Unicode, SetLastError = true)]
    private static extern nint FindWindowEx(
        nint hWndParent,
        nint hWndChildAfter,
        string? lpszClass,
        string? lpszWindow
    );

    [DllImport("user32.dll", CharSet = CharSet.Unicode, SetLastError = true)]
    private static extern nint SendMessageTimeout(
        nint hWnd,
        uint msg,
        nint wParam,
        nint lParam,
        uint fuFlags,
        uint uTimeout,
        out nint lpdwResult
    );

    [DllImport("user32.dll", SetLastError = true)]
    private static extern nint SetParent(nint hWndChild, nint hWndNewParent);

    [DllImport("user32.dll", SetLastError = true)]
    private static extern bool SetWindowPos(
        nint hWnd,
        nint hWndInsertAfter,
        int x,
        int y,
        int cx,
        int cy,
        uint uFlags
    );

    [DllImport("user32.dll")]
    private static extern bool EnumWindows(EnumWindowsDelegate lpEnumFunc, nint lParam);

    [DllImport("user32.dll", CharSet = CharSet.Unicode)]
    private static extern uint RegisterWindowMessage(string lpString);

    [DllImport("kernel32.dll", CharSet = CharSet.Unicode)]
    private static extern nint GetModuleHandle(string? lpModuleName);

    [DllImport("user32.dll")]
    private static extern bool ScreenToClient(nint hWnd, ref NativePt lpPoint);

    [DllImport("user32.dll")]
    private static extern bool IsWindow(nint hWnd);

    [DllImport("user32.dll")]
    private static extern nint GetParent(nint hWnd);

    [DllImport("user32.dll", SetLastError = true)]
    private static extern bool GetWindowRect(nint hWnd, out Rect lpRect);

    [DllImport("user32.dll")]
    private static extern bool IsWindowVisible(nint hWnd);

    [DllImport("user32.dll")]
    private static extern bool RedrawWindow(
        nint hWnd,
        nint lprcUpdate,
        nint hrgnUpdate,
        uint flags
    );

    [DllImport("user32.dll")]
    private static extern nint SetThreadDpiAwarenessContext(nint dpiContext);

    [DllImport("user32.dll", CharSet = CharSet.Unicode)]
    private static extern bool UnregisterClass(string lpClassName, nint hInstance);

    [DllImport("user32.dll", SetLastError = true)]
    private static extern uint MsgWaitForMultipleObjectsEx(
        uint nCount,
        ref nint pHandles,
        uint dwMilliseconds,
        uint dwWakeMask,
        uint dwFlags
    );
}
