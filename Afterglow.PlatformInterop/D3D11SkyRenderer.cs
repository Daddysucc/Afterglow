using System;
using System.Collections.Generic;
using System.IO;
using System.Numerics;
using System.Reflection;
using System.Runtime.CompilerServices;
using System.Runtime.InteropServices;
using System.Text;
using System.Threading;
using Vortice.D3DCompiler;
using Vortice.Direct3D;
using Vortice.Direct3D11;
using Vortice.DXGI;

namespace Afterglow.PlatformInterop;

public sealed record CompiledSkyShaders(byte[] VertexBytecode, byte[] PixelBytecode);

public readonly record struct MonitorViewport(
    float X,
    float Y,
    float Width,
    float Height,
    float PhysicalWidth,
    float PhysicalHeight
);

/// <summary>
/// Ultra-lightweight Direct3D 11 procedural sky wallpaper renderer targeting a Win32 WorkerW HWND.
/// Caps swap-chain dimensions (default <= 2560 px) with hardware DXGI scaling so VRAM footprint stays
/// small even on multi-4K displays (about 20 MB at most), draws per-monitor viewports cleanly on asymmetric monitor layouts,
/// and only presents when uniforms actually change (0% GPU idle).
/// </summary>
public sealed class D3D11SkyRenderer : IDisposable
{
    public const int DefaultMaxBackBufferDimension = 2560;

    private static readonly Lazy<CompiledSkyShaders> CachedShaders = new(CompileShaders);

    private nint _hwnd;
    private ID3D11Device? _device;
    private ID3D11DeviceContext? _context;
    private IDXGISwapChain1? _swapChain;
    private ID3D11RenderTargetView? _rtv;
    private ID3D11VertexShader? _vertexShader;
    private ID3D11PixelShader? _pixelShader;
    private ID3D11Buffer? _constantBuffer;
    private int _width;
    private int _height;
    private int _virtualWidth;
    private int _virtualHeight;
    private Rect[] _monitorBounds = [];
    private bool _disposed;

    // How long to stay on the software (WARP) device before trying the hardware one again (e.g.
    // after a driver update made it unavailable for a moment)
    private static readonly TimeSpan WarpRetryInterval = TimeSpan.FromMinutes(5);

    // The same error is only reported again after a while, so a lasting one doesn't flood the log
    private static readonly TimeSpan RepeatedErrorInterval = TimeSpan.FromMinutes(10);

    private readonly Action<string, Exception>? _onError;
    private long _warpSinceTimestamp;
    private string? _lastErrorKey;
    private long _lastErrorTimestamp;

    public bool IsReady => _device is not null && _swapChain is not null && _rtv is not null;

    /// <summary>
    /// Whether it's drawing with the software (WARP) device, the hardware one being unavailable.
    /// </summary>
    public bool IsUsingWarp => _warpSinceTimestamp != 0;

    public D3D11SkyRenderer(
        nint hwnd,
        int virtualWidth,
        int virtualHeight,
        Action<string, Exception>? onError = null,
        Rect[]? monitorBounds = null
    )
    {
        _onError = onError;
        _hwnd = hwnd;
        _monitorBounds = monitorBounds ?? [];
        _virtualWidth = Math.Max(1, virtualWidth);
        _virtualHeight = Math.Max(1, virtualHeight);
        (_width, _height) = ComputeAlignedBackBufferSize(
            _virtualWidth,
            _virtualHeight,
            _monitorBounds
        );
        InitializeDeviceResources();
    }

    /// <summary>
    /// The swap chain size for the given virtual desktop, adjusted (by a few pixels at most) so
    /// that the edges between displays fall exactly between two of its pixels. The stretch onto
    /// the screen blends neighbouring pixels, so an edge that falls inside one would show a thin
    /// line of the neighbouring display's sky along it.
    /// </summary>
    public static (int Width, int Height) ComputeAlignedBackBufferSize(
        int virtualWidth,
        int virtualHeight,
        ReadOnlySpan<Rect> monitorBounds,
        int maxDimension = DefaultMaxBackBufferDimension
    )
    {
        var vw = Math.Max(1, virtualWidth);
        var vh = Math.Max(1, virtualHeight);
        var (width, height) = ComputeBackBufferSize(vw, vh, maxDimension);
        if (monitorBounds.IsEmpty || (width == vw && height == vh))
            return (width, height);

        var minLeft = int.MaxValue;
        var minTop = int.MaxValue;
        foreach (var m in monitorBounds)
        {
            if (m.Right <= m.Left || m.Bottom <= m.Top)
                continue;

            minLeft = Math.Min(minLeft, m.Left);
            minTop = Math.Min(minTop, m.Top);
        }

        if (minLeft == int.MaxValue)
            return (width, height);

        // Along each axis, every edge sits at a multiple of the greatest common divisor of the
        // edge offsets, so a size that's a multiple of (virtual size / that divisor) puts them
        // all on whole pixels

        static int Align(
            int size,
            int virtualSize,
            bool isHorizontal,
            ReadOnlySpan<Rect> monitorBounds,
            int minLeft,
            int minTop
        )
        {
            var divisor = virtualSize;
            foreach (var m in monitorBounds)
            {
                if (m.Right <= m.Left || m.Bottom <= m.Top)
                    continue;

                var start = (isHorizontal ? m.Left : m.Top) - (isHorizontal ? minLeft : minTop);
                var end = (isHorizontal ? m.Right : m.Bottom) - (isHorizontal ? minLeft : minTop);
                if (start >= 0 && start <= virtualSize)
                    divisor = Gcd(divisor, start);
                if (end >= 0 && end <= virtualSize)
                    divisor = Gcd(divisor, end);
            }

            var unit = virtualSize / Math.Max(1, divisor);
            var aligned = size / unit * unit;

            // (some layouts can't be aligned without shrinking the sky a lot: those keep the size)
            return aligned >= Math.Max(64, size * 3 / 4) ? aligned : size;
        }

        return (
            Align(width, vw, isHorizontal: true, monitorBounds, minLeft, minTop),
            Align(height, vh, isHorizontal: false, monitorBounds, minLeft, minTop)
        );
    }

    public static (int Width, int Height) ComputeBackBufferSize(
        int virtualWidth,
        int virtualHeight,
        int maxDimension = DefaultMaxBackBufferDimension
    )
    {
        var vw = Math.Max(1, virtualWidth);
        var vh = Math.Max(1, virtualHeight);
        var cap = Math.Max(64, maxDimension);
        var longest = Math.Max(vw, vh);
        if (longest <= cap)
            return (vw, vh);

        var scale = (double)cap / longest;
        return (
            Math.Max(64, (int)Math.Round(vw * scale)),
            Math.Max(64, (int)Math.Round(vh * scale))
        );
    }

    public static (int X, int Y, int Width, int Height) ResolveVirtualBounds(
        ReadOnlySpan<Rect> monitorBounds,
        (int X, int Y, int Width, int Height) fallbackBounds
    )
    {
        var hasValid = false;
        var minL = int.MaxValue;
        var minT = int.MaxValue;
        var maxR = int.MinValue;
        var maxB = int.MinValue;

        foreach (var m in monitorBounds)
        {
            if (m.Right <= m.Left || m.Bottom <= m.Top)
                continue;

            hasValid = true;
            if (m.Left < minL)
                minL = m.Left;
            if (m.Top < minT)
                minT = m.Top;
            if (m.Right > maxR)
                maxR = m.Right;
            if (m.Bottom > maxB)
                maxB = m.Bottom;
        }

        if (hasValid)
            return (minL, minT, Math.Max(1, maxR - minL), Math.Max(1, maxB - minT));

        return (
            fallbackBounds.X,
            fallbackBounds.Y,
            Math.Max(1, fallbackBounds.Width),
            Math.Max(1, fallbackBounds.Height)
        );
    }

    public static MonitorViewport[] ComputeMonitorViewports(
        ReadOnlySpan<Rect> monitorBounds,
        (int X, int Y, int Width, int Height) virtualBounds,
        int backBufferWidth,
        int backBufferHeight
    )
    {
        var bw = Math.Max(1, backBufferWidth);
        var bh = Math.Max(1, backBufferHeight);
        var vw = Math.Max(1, virtualBounds.Width);
        var vh = Math.Max(1, virtualBounds.Height);
        var vRight = virtualBounds.X + vw;
        var vBottom = virtualBounds.Y + vh;
        var scaleX = (float)bw / vw;
        var scaleY = (float)bh / vh;

        var seen = new HashSet<Rect>();
        var list = new List<MonitorViewport>(monitorBounds.Length);

        foreach (var m in monitorBounds)
        {
            if (m.Right <= m.Left || m.Bottom <= m.Top)
                continue;

            if (!seen.Add(m))
                continue;

            if (
                m.Right <= virtualBounds.X
                || m.Left >= vRight
                || m.Bottom <= virtualBounds.Y
                || m.Top >= vBottom
            )
                continue;

            var clampedLeft = Math.Max(m.Left, virtualBounds.X);
            var clampedTop = Math.Max(m.Top, virtualBounds.Y);
            var clampedRight = Math.Min(m.Right, vRight);
            var clampedBottom = Math.Min(m.Bottom, vBottom);

            var left = Math.Clamp(
                MathF.Round((clampedLeft - virtualBounds.X) * scaleX),
                0f,
                bw - 1f
            );
            var top = Math.Clamp(MathF.Round((clampedTop - virtualBounds.Y) * scaleY), 0f, bh - 1f);
            var right = Math.Clamp(
                MathF.Round((clampedRight - virtualBounds.X) * scaleX),
                left + 1f,
                bw
            );
            var bottom = Math.Clamp(
                MathF.Round((clampedBottom - virtualBounds.Y) * scaleY),
                top + 1f,
                bh
            );

            list.Add(
                new MonitorViewport(
                    left,
                    top,
                    right - left,
                    bottom - top,
                    m.Right - m.Left,
                    m.Bottom - m.Top
                )
            );
        }

        return list.ToArray();
    }

    public static (float UMin, float VMin, float UMax, float VMax) ComputeSpanUvBounds(
        Rect monitor,
        (int X, int Y, int Width, int Height) virtualBounds
    )
    {
        var vw = Math.Max(1, virtualBounds.Width);
        var vh = Math.Max(1, virtualBounds.Height);
        return (
            (monitor.Left - virtualBounds.X) / (float)vw,
            (monitor.Top - virtualBounds.Y) / (float)vh,
            (monitor.Right - virtualBounds.X) / (float)vw,
            (monitor.Bottom - virtualBounds.Y) / (float)vh
        );
    }

    public static CompiledSkyShaders CompileShaders()
    {
        var source = LoadEmbeddedShaderSource();
        var vsResult = Compiler.Compile(source, "VSMain", "Sky.hlsl", "vs_5_0");
        var psResult = Compiler.Compile(source, "PSMain", "Sky.hlsl", "ps_5_0");
        return new CompiledSkyShaders(vsResult.ToArray(), psResult.ToArray());
    }

    private bool IsFactoryCurrent()
    {
        if (_swapChain is null)
            return false;

        try
        {
            using var factory = _swapChain.GetParent<IDXGIFactory2>();
            return factory is not null && factory.IsCurrent;
        }
        catch (Exception ex) when (ex is SharpGen.Runtime.SharpGenException or COMException)
        {
            return false;
        }
    }

    private static int Gcd(int a, int b)
    {
        a = Math.Abs(a);
        b = Math.Abs(b);
        while (b != 0)
            (a, b) = (b, a % b);
        return a;
    }

    public void RebindTarget(
        nint hwnd,
        int virtualWidth,
        int virtualHeight,
        bool forceRecreate = false,
        bool forceResize = false,
        Rect[]? monitorBounds = null
    )
    {
        if (_disposed || hwnd == 0)
            return;

        if (monitorBounds is not null)
            _monitorBounds = monitorBounds;

        if (
            !forceRecreate
            && hwnd == _hwnd
            && _swapChain is not null
            && _device is not null
            && IsFactoryCurrent()
        )
        {
            Resize(virtualWidth, virtualHeight, force: forceResize);
            return;
        }

        ReleaseDeviceResources();
        _hwnd = hwnd;
        _virtualWidth = Math.Max(1, virtualWidth);
        _virtualHeight = Math.Max(1, virtualHeight);
        (_width, _height) = ComputeAlignedBackBufferSize(
            _virtualWidth,
            _virtualHeight,
            _monitorBounds
        );
        InitializeDeviceResources();
    }

    public void Resize(int virtualWidth, int virtualHeight, bool force = false)
    {
        if (_disposed)
            return;

        var vw = Math.Max(1, virtualWidth);
        var vh = Math.Max(1, virtualHeight);
        var (newW, newH) = ComputeAlignedBackBufferSize(vw, vh, _monitorBounds);
        if (
            !force
            && newW == _width
            && newH == _height
            && vw == _virtualWidth
            && vh == _virtualHeight
            && _rtv is not null
        )
            return;

        _width = newW;
        _height = newH;
        _virtualWidth = vw;
        _virtualHeight = vh;

        if (_swapChain is null || _device is null)
            return;

        try
        {
            _context?.ClearState();
            _rtv?.Dispose();
            _rtv = null;

            _swapChain.ResizeBuffers(
                2,
                (uint)_width,
                (uint)_height,
                Format.B8G8R8A8_UNorm,
                SwapChainFlags.None
            );
            CreateRenderTargetView();
        }
        catch (Exception ex) when (ex is SharpGen.Runtime.SharpGenException or COMException)
        {
            ReportError("Resizing the sky", ex);
            ReleaseDeviceResources();
        }
    }

    private void ReportError(string context, Exception ex)
    {
        if (_onError is null)
            return;

        var key = $"{context}|{ex.GetType().FullName}|{ex.HResult}";
        var now = System.Diagnostics.Stopwatch.GetTimestamp();
        if (
            key == _lastErrorKey
            && System.Diagnostics.Stopwatch.GetElapsedTime(_lastErrorTimestamp, now)
                < RepeatedErrorInterval
        )
            return;

        _lastErrorKey = key;
        _lastErrorTimestamp = now;

        try
        {
            _onError(context, ex);
        }
        catch
        {
            // (reporting must never break drawing)
        }
    }

    public bool Render(in SkyUniforms uniforms) => Render(in uniforms, [], (0, 0, _width, _height));

    public unsafe bool Render(
        in SkyUniforms uniforms,
        ReadOnlySpan<Rect> monitorBounds,
        (int X, int Y, int Width, int Height) virtualBounds,
        bool spanMonitors = false
    )
    {
        if (_disposed)
            return false;

        try
        {
            // (the hardware device is tried again once in a while, in case it's back)
            if (
                IsUsingWarp
                && System.Diagnostics.Stopwatch.GetElapsedTime(_warpSinceTimestamp)
                    >= WarpRetryInterval
            )
                ReleaseDeviceResources();

            if (
                _device is null
                || _context is null
                || _swapChain is null
                || _rtv is null
                || _constantBuffer is null
            )
                InitializeDeviceResources();

            if (
                _device is null
                || _context is null
                || _swapChain is null
                || _rtv is null
                || _constantBuffer is null
            )
                return false;

            _context.OMSetRenderTargets(_rtv);
            _context.IASetPrimitiveTopology(PrimitiveTopology.TriangleList);
            _context.IASetInputLayout(null);
            _context.VSSetShader(_vertexShader);
            _context.PSSetShader(_pixelShader);
            _context.PSSetConstantBuffer(0, _constantBuffer);

            if (spanMonitors)
            {
                WriteConstantBuffer(
                    uniforms,
                    Math.Max(1, virtualBounds.Width),
                    Math.Max(1, virtualBounds.Height)
                );
                _context.RSSetViewport(0, 0, _width, _height);
                _context.Draw(3, 0);
            }
            else
            {
                var viewports = ComputeMonitorViewports(
                    monitorBounds,
                    virtualBounds,
                    _width,
                    _height
                );
                if (viewports.Length == 0)
                {
                    WriteConstantBuffer(
                        uniforms,
                        Math.Max(1, virtualBounds.Width),
                        Math.Max(1, virtualBounds.Height)
                    );
                    _context.RSSetViewport(0, 0, _width, _height);
                    _context.Draw(3, 0);
                }
                else if (
                    viewports.Length == 1
                    && viewports[0].X <= 0f
                    && viewports[0].Y <= 0f
                    && viewports[0].Width >= _width
                    && viewports[0].Height >= _height
                )
                {
                    WriteConstantBuffer(
                        uniforms,
                        viewports[0].PhysicalWidth,
                        viewports[0].PhysicalHeight
                    );
                    _context.RSSetViewport(0, 0, _width, _height);
                    _context.Draw(3, 0);
                }
                else
                {
                    // Fill the full back buffer first with a virtual-desktop gradient so any
                    // dead space around asymmetric/tiny monitors never bleeds black through bilinear filtering.
                    WriteConstantBuffer(
                        uniforms,
                        Math.Max(1, virtualBounds.Width),
                        Math.Max(1, virtualBounds.Height)
                    );
                    _context.RSSetViewport(0, 0, _width, _height);
                    _context.Draw(3, 0);

                    foreach (var vp in viewports)
                    {
                        WriteConstantBuffer(uniforms, vp.PhysicalWidth, vp.PhysicalHeight);
                        _context.RSSetViewport(vp.X, vp.Y, vp.Width, vp.Height);
                        _context.Draw(3, 0);
                    }
                }
            }

            // DWM already composites FlipDiscard tear-free on VBlank; sync interval 0 avoids blocking on a VRR monitor's variable VBlank.
            var presentResult = _swapChain.Present(0, PresentFlags.None);
            if (
                presentResult == Vortice.DXGI.ResultCode.DeviceRemoved
                || presentResult == Vortice.DXGI.ResultCode.DeviceReset
            )
            {
                ReportError(
                    "Graphics device lost",
                    new COMException("The sky's graphics device was lost.", presentResult.Code)
                );
                ReleaseDeviceResources();
                InitializeDeviceResources();
                return false;
            }

            // Any other failure is fixed by starting over too, rather than presenting to a swap
            // chain that keeps refusing
            if (presentResult.Failure)
            {
                ReportError(
                    "Presenting the sky",
                    new COMException("The sky couldn't be presented.", presentResult.Code)
                );
                ReleaseDeviceResources();
                return false;
            }

            // Treat DXGI_STATUS_OCCLUDED (non-zero S_OK variant) as deferred so we retry once visible
            return presentResult.Code == 0;
        }
        catch (Exception ex)
            when (ex
                    is SharpGen.Runtime.SharpGenException
                        or COMException
                        or InvalidOperationException
            )
        {
            ReportError("Drawing the sky", ex);
            ReleaseDeviceResources();
            return false;
        }
    }

    private unsafe void WriteConstantBuffer(in SkyUniforms uniforms, float vpW, float vpH)
    {
        if (_context is null || _constantBuffer is null)
            return;

        var scaledUniforms = uniforms with
        {
            ViewportAndSun = new Vector4(
                vpW,
                vpH,
                uniforms.ViewportAndSun.Z,
                uniforms.ViewportAndSun.W
            ),
        };

        var mapped = _context.Map(
            _constantBuffer,
            0,
            MapMode.WriteDiscard,
            Vortice.Direct3D11.MapFlags.None
        );
        try
        {
            var size = Unsafe.SizeOf<SkyUniforms>();
            Buffer.MemoryCopy(&scaledUniforms, (void*)mapped.DataPointer, size, size);
        }
        finally
        {
            _context.Unmap(_constantBuffer, 0);
        }
    }

    private void InitializeDeviceResources()
    {
        ReleaseDeviceResources();
        if (_hwnd == 0)
            return;

        try
        {
            FeatureLevel[] featureLevels =
            [
                FeatureLevel.Level_11_1,
                FeatureLevel.Level_11_0,
                FeatureLevel.Level_10_1,
                FeatureLevel.Level_10_0,
            ];

            var hr = D3D11.D3D11CreateDevice(
                null,
                DriverType.Hardware,
                DeviceCreationFlags.BgraSupport,
                featureLevels,
                out _device,
                out _context
            );

            _warpSinceTimestamp = 0;
            if (hr.Failure || _device is null)
            {
                _context?.Dispose();
                _context = null;
                _device?.Dispose();
                _device = null;

                ReportError(
                    "No hardware graphics device, drawing the sky in software",
                    new COMException("D3D11CreateDevice (hardware) failed.", hr.Code)
                );

                D3D11.D3D11CreateDevice(
                    null,
                    DriverType.Warp,
                    DeviceCreationFlags.BgraSupport,
                    featureLevels,
                    out _device,
                    out _context
                );

                if (_device is not null)
                    _warpSinceTimestamp = System.Diagnostics.Stopwatch.GetTimestamp();
            }

            if (_device is null || _context is null)
                return;

            using var factory = DXGI.CreateDXGIFactory1<IDXGIFactory2>();
            var swapDesc = new SwapChainDescription1
            {
                Width = (uint)_width,
                Height = (uint)_height,
                Format = Format.B8G8R8A8_UNorm,
                Stereo = false,
                SampleDescription = new SampleDescription(1, 0),
                BufferUsage = Usage.RenderTargetOutput,
                BufferCount = 2,
                Scaling = Scaling.Stretch,
                SwapEffect = SwapEffect.FlipDiscard,
                AlphaMode = AlphaMode.Ignore,
            };

            _swapChain = CreateSwapChain(factory, swapDesc);
            factory.MakeWindowAssociation(_hwnd, WindowAssociationFlags.IgnoreAll);
            CreateRenderTargetView();

            var shaders = CachedShaders.Value;
            _vertexShader = _device.CreateVertexShader(shaders.VertexBytecode);
            _pixelShader = _device.CreatePixelShader(shaders.PixelBytecode);

            var cbSize = (uint)((Unsafe.SizeOf<SkyUniforms>() + 15) & ~15);
            _constantBuffer = _device.CreateBuffer(
                new BufferDescription
                {
                    ByteWidth = cbSize,
                    Usage = ResourceUsage.Dynamic,
                    BindFlags = BindFlags.ConstantBuffer,
                    CPUAccessFlags = CpuAccessFlags.Write,
                }
            );
        }
        catch (Exception ex)
            when (ex
                    is SharpGen.Runtime.SharpGenException
                        or COMException
                        or InvalidOperationException
                        or DllNotFoundException
            )
        {
            ReportError("Setting up the sky's graphics", ex);
            ReleaseDeviceResources();
        }
    }

    // E_ACCESSDENIED: the window still has a swap chain (one that's being destroyed)
    private const int AccessDeniedHResult = unchecked((int)0x80070005);

    // How long to wait before each further try, while the window's previous swap chain is still
    // being let go of (about 200 ms in all, short enough that the sky doesn't visibly drop away)
    private static readonly int[] SwapChainRetryDelaysMs = [16, 50, 120];

    // The window can still have the swap chain it had before for a moment after it's released
    // (Direct3D destroys it once it's done with it), so creating the new one is tried again a few
    // times when it's refused for that reason, rather than leaving the sky undrawn until the next
    // attempt to draw it
    private IDXGISwapChain1 CreateSwapChain(
        IDXGIFactory2 factory,
        SwapChainDescription1 description
    )
    {
        for (var attempt = 0; ; attempt++)
        {
            try
            {
                return factory.CreateSwapChainForHwnd(_device!, _hwnd, description);
            }
            catch (SharpGen.Runtime.SharpGenException ex)
                when (ex.HResult == AccessDeniedHResult && attempt < SwapChainRetryDelaysMs.Length)
            {
                _context?.ClearState();
                _context?.Flush();
                Thread.Sleep(SwapChainRetryDelaysMs[attempt]);
            }
        }
    }

    private void CreateRenderTargetView()
    {
        if (_device is null || _swapChain is null)
            return;

        using var backBuffer = _swapChain.GetBuffer<ID3D11Texture2D>(0);
        _rtv = _device.CreateRenderTargetView(backBuffer);
    }

    private void ReleaseDeviceResources()
    {
        // A flip-model swap chain is only destroyed once the context lets go of everything bound to
        // it, which Direct3D defers until the context is flushed. Until then the window still has
        // a swap chain, and creating the next one for it fails with access denied (the sky drops
        // away until a later attempt, once the old one is gone), so the context is cleared and
        // flushed first.
        try
        {
            _context?.ClearState();
            _context?.Flush();
        }
        catch (Exception ex) when (ex is SharpGen.Runtime.SharpGenException or COMException)
        {
            // (a lost device can't be flushed, and is released all the same)
        }

        _constantBuffer?.Dispose();
        _constantBuffer = null;
        _pixelShader?.Dispose();
        _pixelShader = null;
        _vertexShader?.Dispose();
        _vertexShader = null;
        _rtv?.Dispose();
        _rtv = null;
        _swapChain?.Dispose();
        _swapChain = null;
        _context?.Dispose();
        _context = null;
        _device?.Dispose();
        _device = null;
    }

    private static string LoadEmbeddedShaderSource()
    {
        var assembly = Assembly.GetExecutingAssembly();
        const string resourceName = "Afterglow.PlatformInterop.Shaders.Sky.hlsl";
        using var stream =
            assembly.GetManifestResourceStream(resourceName)
            ?? throw new InvalidOperationException(
                $"Embedded shader '{resourceName}' was not found."
            );
        using var reader = new StreamReader(stream, Encoding.UTF8);
        return reader.ReadToEnd();
    }

    public void Dispose()
    {
        if (_disposed)
            return;

        _disposed = true;
        ReleaseDeviceResources();
    }
}
