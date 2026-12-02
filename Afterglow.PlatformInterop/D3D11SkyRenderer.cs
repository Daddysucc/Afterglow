using System;
using System.IO;
using System.Numerics;
using System.Reflection;
using System.Runtime.CompilerServices;
using System.Runtime.InteropServices;
using System.Text;
using Vortice.D3DCompiler;
using Vortice.Direct3D;
using Vortice.Direct3D11;
using Vortice.DXGI;

namespace Afterglow.PlatformInterop;

public sealed record CompiledSkyShaders(byte[] VertexBytecode, byte[] PixelBytecode);

/// <summary>
/// Ultra-lightweight Direct3D 11 procedural sky wallpaper renderer targeting a Win32 WorkerW HWND.
/// Caps swap-chain dimensions (default <= 1280 px) with hardware DXGI scaling so VRAM footprint stays
/// minimal even on multi-4K displays, draws per-monitor viewports cleanly on asymmetric monitor layouts,
/// and only presents when uniforms actually change (0% GPU idle).
/// </summary>
public sealed class D3D11SkyRenderer : IDisposable
{
    public const int DefaultMaxBackBufferDimension = 1280;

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
    private bool _disposed;

    public bool IsReady => _device is not null && _swapChain is not null && _rtv is not null;

    public D3D11SkyRenderer(nint hwnd, int virtualWidth, int virtualHeight)
    {
        _hwnd = hwnd;
        (_width, _height) = ComputeBackBufferSize(virtualWidth, virtualHeight);
        InitializeDeviceResources();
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

    public static CompiledSkyShaders CompileShaders()
    {
        var source = LoadEmbeddedShaderSource();
        var vsResult = Compiler.Compile(source, "VSMain", "Sky.hlsl", "vs_5_0");
        var psResult = Compiler.Compile(source, "PSMain", "Sky.hlsl", "ps_5_0");
        return new CompiledSkyShaders(vsResult.ToArray(), psResult.ToArray());
    }

    public void RebindTarget(nint hwnd, int virtualWidth, int virtualHeight)
    {
        if (_disposed || hwnd == 0)
            return;

        if (hwnd == _hwnd)
        {
            Resize(virtualWidth, virtualHeight);
            return;
        }

        ReleaseDeviceResources();
        _hwnd = hwnd;
        (_width, _height) = ComputeBackBufferSize(virtualWidth, virtualHeight);
        InitializeDeviceResources();
    }

    public void Resize(int virtualWidth, int virtualHeight)
    {
        if (_disposed)
            return;

        var (newW, newH) = ComputeBackBufferSize(virtualWidth, virtualHeight);
        if (newW == _width && newH == _height && _rtv is not null)
            return;

        _width = newW;
        _height = newH;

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
            ReleaseDeviceResources();
        }
    }

    public bool Render(in SkyUniforms uniforms) => Render(in uniforms, [], (0, 0, _width, _height));

    public unsafe bool Render(
        in SkyUniforms uniforms,
        ReadOnlySpan<Rect> monitorBounds,
        (int X, int Y, int Width, int Height) virtualBounds
    )
    {
        if (_disposed)
            return false;

        try
        {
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

            if (monitorBounds.Length > 1)
            {
                _context.ClearRenderTargetView(_rtv, new Vortice.Mathematics.Color4(0, 0, 0, 1));
                var scaleX = (float)_width / Math.Max(1, virtualBounds.Width);
                var scaleY = (float)_height / Math.Max(1, virtualBounds.Height);

                foreach (var m in monitorBounds)
                {
                    var vpX = Math.Clamp((m.Left - virtualBounds.X) * scaleX, 0f, _width - 1f);
                    var vpY = Math.Clamp((m.Top - virtualBounds.Y) * scaleY, 0f, _height - 1f);
                    var vpW = MathF.Max(1f, Math.Min((m.Right - m.Left) * scaleX, _width - vpX));
                    var vpH = MathF.Max(1f, Math.Min((m.Bottom - m.Top) * scaleY, _height - vpY));

                    var physW = MathF.Max(1f, m.Right - m.Left);
                    var physH = MathF.Max(1f, m.Bottom - m.Top);

                    WriteConstantBuffer(uniforms, physW, physH);
                    _context.RSSetViewport(vpX, vpY, vpW, vpH);
                    _context.Draw(3, 0);
                }
            }
            else
            {
                WriteConstantBuffer(
                    uniforms,
                    Math.Max(1, virtualBounds.Width),
                    Math.Max(1, virtualBounds.Height)
                );
                _context.RSSetViewport(0, 0, _width, _height);
                _context.Draw(3, 0);
            }

            var presentResult = _swapChain.Present(1, PresentFlags.None);
            if (
                presentResult == Vortice.DXGI.ResultCode.DeviceRemoved
                || presentResult == Vortice.DXGI.ResultCode.DeviceReset
            )
            {
                ReleaseDeviceResources();
                InitializeDeviceResources();
                return false;
            }

            return presentResult.Success;
        }
        catch (Exception ex)
            when (ex
                    is SharpGen.Runtime.SharpGenException
                        or COMException
                        or InvalidOperationException
            )
        {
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

            if (hr.Failure || _device is null)
            {
                _context?.Dispose();
                _context = null;
                _device?.Dispose();
                _device = null;

                D3D11.D3D11CreateDevice(
                    null,
                    DriverType.Warp,
                    DeviceCreationFlags.BgraSupport,
                    featureLevels,
                    out _device,
                    out _context
                );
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

            _swapChain = factory.CreateSwapChainForHwnd(_device, _hwnd, swapDesc);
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
            ReleaseDeviceResources();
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
