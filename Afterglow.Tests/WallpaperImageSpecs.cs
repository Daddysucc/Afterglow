using System;
using System.IO;
using System.Runtime.InteropServices;
using Afterglow.Core;
using Afterglow.PlatformInterop;
using Afterglow.Services;
using AwesomeAssertions;
using Xunit;

namespace Afterglow.Tests;

public class WallpaperImageSpecs : IDisposable
{
    private readonly string _directoryPath = Path.Combine(
        Path.GetTempPath(),
        "Afterglow.WallpaperSpecs." + Guid.NewGuid().ToString("N")
    );

    public WallpaperImageSpecs() => Directory.CreateDirectory(_directoryPath);

    [Fact]
    public void I_compile_the_D3D11_sky_shaders_cleanly()
    {
        // Act
        var compiled = D3D11SkyRenderer.CompileShaders();

        // Assert
        compiled.VertexBytecode.Should().NotBeEmpty();
        compiled.PixelBytecode.Should().NotBeEmpty();
    }

    [Theory]
    [InlineData(1280, 720, 1280, 720)]
    [InlineData(1920, 1080, 1280, 720)]
    [InlineData(2560, 1440, 1280, 720)]
    [InlineData(3840, 2160, 1280, 720)]
    [InlineData(7680, 2160, 1280, 360)]
    [InlineData(1080, 1920, 720, 1280)]
    [InlineData(2160, 3840, 720, 1280)]
    public void I_cap_the_swap_chain_size_proportionally_for_low_VRAM_usage(
        int virtualWidth,
        int virtualHeight,
        int expectedWidth,
        int expectedHeight
    )
    {
        // Act
        var (width, height) = D3D11SkyRenderer.ComputeBackBufferSize(virtualWidth, virtualHeight);

        // Assert
        width.Should().Be(expectedWidth);
        height.Should().Be(expectedHeight);
    }

    [Fact]
    public void I_pack_sky_uniforms_to_128_bytes_and_skip_identical_frames()
    {
        // Arrange
        var sunset = DynamicWallpaper.ComputeSkyGradient(
            0.0,
            255.0,
            new DateTimeOffset(2026, 6, 21, 20, 0, 0, TimeSpan.Zero),
            new GeoLocation(47.6, -122.3),
            SkyConditions.Clear
        );

        // Act
        var a = WallpaperService.BuildUniforms(sunset, 3840, 2160);
        var b = WallpaperService.BuildUniforms(sunset, 3840, 2160);
        var c = WallpaperService.BuildUniforms(sunset with { GlowStrength = 0.2 }, 3840, 2160);

        // Assert
        Marshal.SizeOf<SkyUniforms>().Should().Be(128);
        a.Should().Be(b);
        a.Should().NotBe(c);
    }

    [Fact]
    public void I_render_a_valid_dithered_PNG_snapshot_for_lock_screen_sync()
    {
        // Arrange
        var gradient = DynamicWallpaper.ComputeSkyGradient(
            -2.0,
            255.0,
            new DateTimeOffset(2026, 6, 21, 20, 0, 0, TimeSpan.Zero),
            new GeoLocation(47.6, -122.3),
            SkyConditions.Clear
        );
        var filePath = Path.Combine(_directoryPath, "LockScreen.png");

        // Act
        WallpaperService.RenderGradientToPng(gradient, 640, 360, filePath);

        // Assert
        File.Exists(filePath).Should().BeTrue();
        new FileInfo(filePath).Length.Should().BeGreaterThan(1024);
    }

    [Fact]
    public void I_only_change_the_Windows_accent_color_when_unnoticeable_or_step_debounced()
    {
        // Continuous 24h cycle preview never re-themes Explorer/taskbar
        WallpaperService
            .ShouldApplyAccentNow(
                isAccentRequested: true,
                isImmediate: true,
                isPreviewPlaying: true,
                isStepDebouncedReady: true,
                isUnseen: true,
                idleTime: TimeSpan.FromMinutes(10),
                isDisplayKeptOn: false,
                isFullScreen: false
            )
            .Should()
            .BeFalse();

        // Rapid manual 1.5h steps wait until debounce settles, then apply
        WallpaperService
            .ShouldApplyAccentNow(false, true, false, false, false, TimeSpan.Zero, false, false)
            .Should()
            .BeFalse();
        WallpaperService
            .ShouldApplyAccentNow(false, true, false, true, false, TimeSpan.Zero, false, false)
            .Should()
            .BeTrue();

        // Active user at PC is never interrupted
        WallpaperService
            .ShouldApplyAccentNow(
                false,
                false,
                false,
                false,
                false,
                TimeSpan.FromSeconds(10),
                false,
                false
            )
            .Should()
            .BeFalse();

        // Away >= 5 minutes allows unnoticeable change unless watching video or gaming fullscreen
        WallpaperService
            .ShouldApplyAccentNow(
                false,
                false,
                false,
                false,
                false,
                TimeSpan.FromMinutes(5),
                false,
                false
            )
            .Should()
            .BeTrue();
        WallpaperService
            .ShouldApplyAccentNow(
                false,
                false,
                false,
                false,
                false,
                TimeSpan.FromMinutes(15),
                true,
                false
            )
            .Should()
            .BeFalse();
        WallpaperService
            .ShouldApplyAccentNow(
                false,
                false,
                false,
                false,
                false,
                TimeSpan.FromMinutes(15),
                false,
                true
            )
            .Should()
            .BeFalse();

        // Locked / display off / initial enable always applies immediately
        WallpaperService
            .ShouldApplyAccentNow(false, false, false, false, true, TimeSpan.Zero, true, true)
            .Should()
            .BeTrue();
        WallpaperService
            .ShouldApplyAccentNow(true, false, false, false, false, TimeSpan.Zero, false, false)
            .Should()
            .BeTrue();
    }

    public void Dispose()
    {
        try
        {
            Directory.Delete(_directoryPath, true);
        }
        catch
        {
            // Ignore
        }
    }
}
