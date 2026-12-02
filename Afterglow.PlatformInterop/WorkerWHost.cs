using System;
using System.Runtime.InteropServices;
using System.Threading;
using Afterglow.PlatformInterop.Internal;

namespace Afterglow.PlatformInterop;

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
    private const int WmDisplayChange = 0x007E;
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
    private bool _disposed;

    public nint Handle => _hwnd;
    public (int X, int Y, int Width, int Height) VirtualBounds { get; private set; }

    public event EventHandler? SurfaceInvalidated;

    public WorkerWHost()
    {
        _wndProcDelegate = WindowProc;
        _taskbarCreatedMsg = RegisterWindowMessage("TaskbarCreated");
        VirtualBounds = QueryVirtualBounds();

        CreateWatcherWindow();
        CreateHostWindow();
        AttachToDesktopWorkerW();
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

    public bool EnsureAttached()
    {
        if (_disposed)
            return false;

        if (_hwnd == 0 || !IsWindow(_hwnd))
        {
            CreateHostWindow();
            AttachToDesktopWorkerW();
            return true;
        }

        if (_parentHwnd == 0 || !IsWindow(_parentHwnd) || GetParent(_hwnd) != _parentHwnd)
        {
            AttachToDesktopWorkerW();
            return true;
        }

        return false;
    }

    public void ResizeToVirtualDesktop()
    {
        if (_hwnd == 0)
            return;

        VirtualBounds = QueryVirtualBounds();
        var (vx, vy, vw, vh) = VirtualBounds;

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

    public bool Reattach() => EnsureAttached() || (_hwnd != 0 && AttachToDesktopWorkerW());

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

    private bool AttachToDesktopWorkerW()
    {
        if (_hwnd == 0)
            return false;

        var progman = FindWindow("Progman", "Program Manager");
        if (progman == 0)
            progman = FindWindow("Progman", null);

        if (progman == 0)
            return false;

        SendMessageTimeout(progman, 0x052C, 0x0D, 0x01, SmtoNormal, 1000, out _);

        var targetParent = FindWallpaperHostWindow(progman);
        if (targetParent == 0)
            targetParent = progman;

        var style =
            IntPtr.Size == 8
                ? unchecked((uint)(long)NativeMethods.GetWindowLongPtr(_hwnd, GwlStyle))
                : unchecked((uint)NativeMethods.GetWindowLong32(_hwnd, GwlStyle));
        style &= ~unchecked((uint)WsPopup);
        style |= (uint)(WsChild | WsVisible | WsClipsiblings);

        if (IntPtr.Size == 8)
            NativeMethods.SetWindowLongPtr(_hwnd, GwlStyle, unchecked((nint)(long)style));
        else
            NativeMethods.SetWindowLong32(_hwnd, GwlStyle, unchecked((int)style));

        SetParent(_hwnd, targetParent);
        _parentHwnd = targetParent;

        ResizeToVirtualDesktop();
        return true;
    }

    private static nint FindWallpaperHostWindow(nint progman)
    {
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

        var childWorker = FindWindowEx(progman, 0, "WorkerW", null);
        return childWorker != 0 ? childWorker : progman;
    }

    private nint WindowProc(nint hWnd, uint msg, nint wParam, nint lParam)
    {
        if (msg == WmDisplayChange || msg == _taskbarCreatedMsg)
        {
            if (msg == _taskbarCreatedMsg)
            {
                if (_hwnd == 0 || !IsWindow(_hwnd))
                    CreateHostWindow();
                AttachToDesktopWorkerW();
            }
            else
            {
                ResizeToVirtualDesktop();
            }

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
