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
    [InlineData(1920, 1080, 1920, 1080)]
    [InlineData(2560, 1440, 2560, 1440)]
    [InlineData(3840, 2160, 2560, 1440)]
    [InlineData(7680, 2160, 2560, 720)]
    [InlineData(1080, 1920, 1080, 1920)]
    [InlineData(2160, 3840, 1440, 2560)]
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

    [Fact]
    public void I_size_the_swap_chain_so_display_edges_fall_between_its_pixels()
    {
        // Arrange: 1080p at negative X, lower half, beside a primary 4K (5760x2160 in all)
        Rect[] monitors = [new(-1920, 1080, 0, 2160), new(0, 0, 3840, 2160)];
        var virtualBounds = D3D11SkyRenderer.ResolveVirtualBounds(monitors, (0, 0, 1, 1));

        // Act
        var (bw, bh) = D3D11SkyRenderer.ComputeAlignedBackBufferSize(
            virtualBounds.Width,
            virtualBounds.Height,
            monitors
        );

        // Assert: within the cap, and each edge (x = 1920 of 5760, y = 1080 of 2160) lands on a
        // whole pixel
        bw.Should().BeLessThanOrEqualTo(D3D11SkyRenderer.DefaultMaxBackBufferDimension);
        bw.Should().BeGreaterThan(2500);
        (bw * 1920 % 5760).Should().Be(0);
        (bh * 1080 % 2160).Should().Be(0);

        var viewports = D3D11SkyRenderer.ComputeMonitorViewports(monitors, virtualBounds, bw, bh);
        foreach (var vp in viewports)
        {
            vp.X.Should().Be(MathF.Round(vp.X));
            vp.Width.Should().BeApproximately(MathF.Round(vp.Width), 1e-3f);
        }

        // A single display (nothing to align) keeps the plain capped size
        D3D11SkyRenderer
            .ComputeAlignedBackBufferSize(3840, 2160, [new Rect(0, 0, 3840, 2160)])
            .Should()
            .Be((2560, 1440));
    }

    [Fact]
    public void I_map_asymmetric_1080p_left_and_4K_right_with_exact_touching_seam()
    {
        // Arrange: 1080p at negative X beside primary 4K at origin
        Rect[] monitors = [new(-1920, 0, 0, 1080), new(0, 0, 3840, 2160)];
        var virtualBounds = D3D11SkyRenderer.ResolveVirtualBounds(monitors, (0, 0, 1, 1));
        var (bw, bh) = D3D11SkyRenderer.ComputeBackBufferSize(
            virtualBounds.Width,
            virtualBounds.Height
        );

        // Act
        var vp = D3D11SkyRenderer.ComputeMonitorViewports(monitors, virtualBounds, bw, bh);

        // Assert
        virtualBounds.Should().Be((-1920, 0, 5760, 2160));
        vp.Should().HaveCount(2);
        vp[0].X.Should().Be(0f);
        (vp[0].X + vp[0].Width).Should().Be(vp[1].X);
        (vp[1].X + vp[1].Width).Should().Be(bw);
        vp[0].PhysicalWidth.Should().Be(1920f);
        vp[0].PhysicalHeight.Should().Be(1080f);
        vp[1].PhysicalWidth.Should().Be(3840f);
        vp[1].PhysicalHeight.Should().Be(2160f);
    }

    [Fact]
    public void I_map_mixed_portrait_superultrawide_underscreen_and_4K_monitors_accurately()
    {
        // Arrange: portrait left + 5120x1440 superultrawide + 1280x400 tiny underscreen + 4K right
        Rect[] monitors =
        [
            new(-2160, -840, 0, 3000),
            new(0, 0, 5120, 1440),
            new(1920, 1440, 3200, 1840),
            new(5120, 0, 8960, 2160),
        ];
        var virtualBounds = D3D11SkyRenderer.ResolveVirtualBounds(monitors, (0, 0, 1, 1));
        var (bw, bh) = D3D11SkyRenderer.ComputeBackBufferSize(
            virtualBounds.Width,
            virtualBounds.Height
        );

        // Act
        var vp = D3D11SkyRenderer.ComputeMonitorViewports(monitors, virtualBounds, bw, bh);

        // Assert
        virtualBounds.Should().Be((-2160, -840, 11120, 3840));
        vp.Should().HaveCount(4);
        foreach (var v in vp)
        {
            v.X.Should().BeGreaterThanOrEqualTo(0f);
            v.Y.Should().BeGreaterThanOrEqualTo(0f);
            (v.X + v.Width).Should().BeLessThanOrEqualTo(bw);
            (v.Y + v.Height).Should().BeLessThanOrEqualTo(bh);
            v.Width.Should().BeGreaterThanOrEqualTo(1f);
            v.Height.Should().BeGreaterThanOrEqualTo(1f);
        }

        // Shared horizontal seams: portrait | superultrawide | 4K, and vertical seam: superultrawide / underscreen
        (vp[0].X + vp[0].Width)
            .Should()
            .Be(vp[1].X);
        (vp[1].X + vp[1].Width).Should().Be(vp[3].X);
        (vp[1].Y + vp[1].Height).Should().Be(vp[2].Y);

        vp[0].PhysicalWidth.Should().Be(2160f);
        vp[0].PhysicalHeight.Should().Be(3840f);
        vp[1].PhysicalWidth.Should().Be(5120f);
        vp[1].PhysicalHeight.Should().Be(1440f);
        vp[2].PhysicalWidth.Should().Be(1280f);
        vp[2].PhysicalHeight.Should().Be(400f);
        vp[3].PhysicalWidth.Should().Be(3840f);
        vp[3].PhysicalHeight.Should().Be(2160f);
    }

    [Fact]
    public void I_map_vertically_stacked_monitors_including_tiny_underscreen_with_touching_seams()
    {
        // Arrange: 1080p above 4K above tiny 1920x480 underscreen
        Rect[] monitors = [new(0, -1080, 1920, 0), new(0, 0, 3840, 2160), new(0, 2160, 1920, 2640)];
        var virtualBounds = D3D11SkyRenderer.ResolveVirtualBounds(monitors, (0, 0, 1, 1));
        var (bw, bh) = D3D11SkyRenderer.ComputeBackBufferSize(
            virtualBounds.Width,
            virtualBounds.Height
        );

        // Act
        var vp = D3D11SkyRenderer.ComputeMonitorViewports(monitors, virtualBounds, bw, bh);

        // Assert
        virtualBounds.Should().Be((0, -1080, 3840, 3720));
        vp.Should().HaveCount(3);
        vp[0].Y.Should().Be(0f);
        (vp[0].Y + vp[0].Height).Should().Be(vp[1].Y);
        (vp[1].Y + vp[1].Height).Should().Be(vp[2].Y);
        (vp[2].Y + vp[2].Height).Should().Be(bh);
    }

    [Fact]
    public void I_deduplicate_clone_mode_monitor_rects_into_a_single_viewport()
    {
        // Arrange: Win+P Duplicate reports identical bounds
        Rect[] monitors = [new(0, 0, 1920, 1080), new(0, 0, 1920, 1080)];
        var virtualBounds = D3D11SkyRenderer.ResolveVirtualBounds(monitors, (0, 0, 1, 1));
        var (bw, bh) = D3D11SkyRenderer.ComputeBackBufferSize(
            virtualBounds.Width,
            virtualBounds.Height
        );

        // Act
        var vp = D3D11SkyRenderer.ComputeMonitorViewports(monitors, virtualBounds, bw, bh);

        // Assert
        virtualBounds.Should().Be((0, 0, 1920, 1080));
        vp.Should().HaveCount(1);
        vp[0].X.Should().Be(0f);
        vp[0].Y.Should().Be(0f);
        vp[0].Width.Should().Be(bw);
        vp[0].Height.Should().Be(bh);
    }

    [Fact]
    public void I_handle_Win_P_transitions_and_ignore_stale_out_of_bounds_rects()
    {
        // 1) Extend: 1080p left + 4K right
        Rect[] extend = [new(-1920, 0, 0, 1080), new(0, 0, 3840, 2160)];
        var vExtend = D3D11SkyRenderer.ResolveVirtualBounds(extend, (0, 0, 1, 1));
        vExtend.Should().Be((-1920, 0, 5760, 2160));

        // 2) Switch to 4K-only (PC screen only)
        Rect[] fourKOnly = [new(0, 0, 3840, 2160)];
        var vFourK = D3D11SkyRenderer.ResolveVirtualBounds(fourKOnly, vExtend);
        var (bw4K, bh4K) = D3D11SkyRenderer.ComputeBackBufferSize(vFourK.Width, vFourK.Height);
        var vpFourK = D3D11SkyRenderer.ComputeMonitorViewports(fourKOnly, vFourK, bw4K, bh4K);
        vFourK.Should().Be((0, 0, 3840, 2160));
        vpFourK.Should().HaveCount(1);
        vpFourK[0].Width.Should().Be(bw4K);

        // 3) Switch to 1080p-only (Second screen only): drawn at its own size, under the cap
        Rect[] hdOnly = [new(0, 0, 1920, 1080)];
        var vHd = D3D11SkyRenderer.ResolveVirtualBounds(hdOnly, vFourK);
        var (bwHd, bhHd) = D3D11SkyRenderer.ComputeBackBufferSize(vHd.Width, vHd.Height);
        var vpHd = D3D11SkyRenderer.ComputeMonitorViewports(hdOnly, vHd, bwHd, bhHd);
        bwHd.Should().Be(1920);
        bhHd.Should().Be(1080);
        vpHd.Should().HaveCount(1);
        vpHd[0].PhysicalWidth.Should().Be(1920f);
        vpHd[0].PhysicalHeight.Should().Be(1080f);

        // 4) Transient out-of-bounds stale monitor rect against settled virtual bounds is skipped safely
        Rect[] withStale = [new(-1920, 0, 0, 1080), new(0, 0, 3840, 2160)];
        var vpFiltered = D3D11SkyRenderer.ComputeMonitorViewports(withStale, vFourK, bw4K, bh4K);
        vpFiltered.Should().HaveCount(1);
        vpFiltered[0].X.Should().Be(0f);
        vpFiltered[0].Width.Should().Be(bw4K);
    }

    [Fact]
    public void I_span_one_contiguous_sky_across_all_wild_monitor_topologies_aligned_top_to_bottom()
    {
        static void AssertSpanCoverage(
            Rect[] monitors,
            (int X, int Y, int Width, int Height) expectedVirtual
        )
        {
            var vb = D3D11SkyRenderer.ResolveVirtualBounds(monitors, (0, 0, 1, 1));
            vb.Should().Be(expectedVirtual);

            var uvs = Array.ConvertAll(monitors, m => D3D11SkyRenderer.ComputeSpanUvBounds(m, vb));
            float minU = float.MaxValue,
                minV = float.MaxValue,
                maxU = float.MinValue,
                maxV = float.MinValue;
            foreach (var uv in uvs)
            {
                uv.UMin.Should().BeGreaterThanOrEqualTo(0f);
                uv.VMin.Should().BeGreaterThanOrEqualTo(0f);
                uv.UMax.Should().BeLessThanOrEqualTo(1f);
                uv.VMax.Should().BeLessThanOrEqualTo(1f);
                minU = MathF.Min(minU, uv.UMin);
                minV = MathF.Min(minV, uv.VMin);
                maxU = MathF.Max(maxU, uv.UMax);
                maxV = MathF.Max(maxV, uv.VMax);
            }

            minU.Should().BeApproximately(0f, 1e-6f);
            minV.Should().BeApproximately(0f, 1e-6f);
            maxU.Should().BeApproximately(1f, 1e-6f);
            maxV.Should().BeApproximately(1f, 1e-6f);
        }

        // 1) Portrait left extending lower than primary 4K
        Rect[] case1 = [new(0, 0, 3840, 2160), new(-1080, 600, 0, 2520)];
        AssertSpanCoverage(case1, (-1080, 0, 4920, 2520));
        var vb1 = D3D11SkyRenderer.ResolveVirtualBounds(case1, (0, 0, 1, 1));
        var c1M1 = D3D11SkyRenderer.ComputeSpanUvBounds(case1[0], vb1);
        var c1M2 = D3D11SkyRenderer.ComputeSpanUvBounds(case1[1], vb1);
        c1M1.VMin.Should().BeApproximately(0f, 1e-6f);
        c1M2.VMax.Should().BeApproximately(1f, 1e-6f);
        c1M2.UMax.Should().BeApproximately(c1M1.UMin, 1e-6f);

        // 2) T-shape stacked: landscape 4K above centered portrait
        Rect[] case2 = [new(0, 0, 3840, 2160), new(1380, 2160, 2460, 4080)];
        AssertSpanCoverage(case2, (0, 0, 3840, 4080));
        var vb2 = D3D11SkyRenderer.ResolveVirtualBounds(case2, (0, 0, 1, 1));
        var c2M1 = D3D11SkyRenderer.ComputeSpanUvBounds(case2[0], vb2);
        var c2M2 = D3D11SkyRenderer.ComputeSpanUvBounds(case2[1], vb2);
        c2M1.VMax.Should().BeApproximately(c2M2.VMin, 1e-6f);

        // 3) Diagonal / L-corner: lower-left 4K + upper-right portrait
        Rect[] case3 = [new(0, 0, 3840, 2160), new(3400, -1920, 4480, 0)];
        AssertSpanCoverage(case3, (0, -1920, 4480, 4080));
        var vb3 = D3D11SkyRenderer.ResolveVirtualBounds(case3, (0, 0, 1, 1));
        var c3M1 = D3D11SkyRenderer.ComputeSpanUvBounds(case3[0], vb3);
        var c3M2 = D3D11SkyRenderer.ComputeSpanUvBounds(case3[1], vb3);
        c3M2.VMax.Should().BeApproximately(c3M1.VMin, 1e-6f);

        // 4) Bottom-aligned asymmetric: smaller left monitor shares horizon edge at VMax = 1
        Rect[] case4 = [new(0, 0, 3840, 2160), new(-1920, 1080, 0, 2160)];
        AssertSpanCoverage(case4, (-1920, 0, 5760, 2160));
        var vb4 = D3D11SkyRenderer.ResolveVirtualBounds(case4, (0, 0, 1, 1));
        var c4M1 = D3D11SkyRenderer.ComputeSpanUvBounds(case4[0], vb4);
        var c4M2 = D3D11SkyRenderer.ComputeSpanUvBounds(case4[1], vb4);
        c4M1.VMax.Should().BeApproximately(1f, 1e-6f);
        c4M2.VMax.Should().BeApproximately(1f, 1e-6f);
        c4M2.UMax.Should().BeApproximately(c4M1.UMin, 1e-6f);

        // 5) Elevated upper-right monitor above main horizontal monitor
        Rect[] case5 = [new(0, 0, 3840, 2160), new(3840, -600, 5760, 480)];
        AssertSpanCoverage(case5, (0, -600, 5760, 2760));
        var vb5 = D3D11SkyRenderer.ResolveVirtualBounds(case5, (0, 0, 1, 1));
        var c5M1 = D3D11SkyRenderer.ComputeSpanUvBounds(case5[0], vb5);
        var c5M2 = D3D11SkyRenderer.ComputeSpanUvBounds(case5[1], vb5);
        c5M1.UMax.Should().BeApproximately(c5M2.UMin, 1e-6f);

        // 6) Top-aligned asymmetric: smaller left monitor shares zenith edge at VMin = 0
        Rect[] case6 = [new(0, 0, 3840, 2160), new(-1920, 0, 0, 1080)];
        AssertSpanCoverage(case6, (-1920, 0, 5760, 2160));
        var vb6 = D3D11SkyRenderer.ResolveVirtualBounds(case6, (0, 0, 1, 1));
        var c6M1 = D3D11SkyRenderer.ComputeSpanUvBounds(case6[0], vb6);
        var c6M2 = D3D11SkyRenderer.ComputeSpanUvBounds(case6[1], vb6);
        c6M1.VMin.Should().BeApproximately(0f, 1e-6f);
        c6M2.VMin.Should().BeApproximately(0f, 1e-6f);
        c6M2.UMax.Should().BeApproximately(c6M1.UMin, 1e-6f);

        // 7) 4-monitor extreme rig: portrait + super-ultrawide + tiny underscreen + 4K
        Rect[] extreme =
        [
            new(-2160, -840, 0, 3000),
            new(0, 0, 5120, 1440),
            new(1920, 1440, 3200, 1840),
            new(5120, 0, 8960, 2160),
        ];
        AssertSpanCoverage(extreme, (-2160, -840, 11120, 3840));
    }

    [Fact]
    public void I_keep_contiguous_spanning_wallpaper_mode_off_by_default()
    {
        // Arrange
        var settings = new SettingsService(Path.Combine(_directoryPath, "Settings.json"));

        // Act
        var defaults = settings.CreateDefaults();

        // Assert
        defaults.IsWallpaperSpanningMonitors.Should().BeFalse();
    }

    [Fact]
    public void I_glide_stark_weather_and_sky_changes_imperceptibly_in_linear_light_without_stalling()
    {
        // Arrange: midday clear sky -> dark overcast thunderstorm (large visual delta)
        var instant = new DateTimeOffset(2026, 6, 21, 19, 0, 0, TimeSpan.Zero);
        var location = new GeoLocation(47.6, -122.3);
        var clearSky = DynamicWallpaper.ComputeSkyGradient(
            45.0,
            180.0,
            instant,
            location,
            SkyConditions.Clear
        );
        var overcastStorm = DynamicWallpaper.ComputeSkyGradient(
            45.0,
            180.0,
            instant,
            location,
            new SkyConditions(
                LowClouds: 1.0,
                MidClouds: 0.9,
                Storm: 0.9,
                Rain: 0.8,
                CloudThickness: 0.9
            )
        );

        var starkDiff = SkyGradient.GetMaxChannelDifference(clearSky, overcastStorm);
        var duration = SkySceneState.ComputeTransitionDuration(clearSky, overcastStorm);

        starkDiff.Should().BeGreaterThan(40);
        duration.Should().BeGreaterThanOrEqualTo(20.0);
        duration.Should().BeLessThanOrEqualTo(60.0);

        var scene = new SkySceneState();
        scene.Snap(clearSky);

        // Act: simulate waking after a 600s idle gap, then ticking every 0.5s
        var maxSingleStepDelta = 0;
        var steps = 0;
        while (!scene.IsSettled(overcastStorm) && steps < 300)
        {
            var prev = scene.CurrentGradient;
            var dt = steps == 0 ? 600.0 : 0.5;
            scene.Step(dt, overcastStorm);
            maxSingleStepDelta = Math.Max(
                maxSingleStepDelta,
                SkyGradient.GetMaxChannelDifference(prev, scene.CurrentGradient)
            );
            steps++;
        }

        // Assert: every 0.5s frame moves gently without stalling or jumping abruptly
        maxSingleStepDelta.Should().BeLessThanOrEqualTo(3);
        scene.IsSettled(overcastStorm).Should().BeTrue();
        steps.Should().BeGreaterThan((int)(duration * 1.5));
    }

    [Fact]
    public void I_reanchor_smoothly_when_target_changes_mid_transition()
    {
        // Arrange
        var instant = new DateTimeOffset(2026, 6, 21, 19, 0, 0, TimeSpan.Zero);
        var location = new GeoLocation(47.6, -122.3);
        var clearSky = DynamicWallpaper.ComputeSkyGradient(
            45.0,
            180.0,
            instant,
            location,
            SkyConditions.Clear
        );
        var cloudySky = DynamicWallpaper.ComputeSkyGradient(
            45.0,
            180.0,
            instant,
            location,
            new SkyConditions(LowClouds: 0.85, MidClouds: 0.7, CloudThickness: 0.7)
        );
        var sunsetSky = DynamicWallpaper.ComputeSkyGradient(
            1.0,
            285.0,
            instant,
            location,
            SkyConditions.Clear
        );

        var scene = new SkySceneState();
        scene.Snap(clearSky);

        // Advance partway toward cloudySky
        for (var i = 0; i < 15; i++)
            scene.Step(0.5, cloudySky);

        var midGradient = scene.CurrentGradient;

        // Act: switch target mid-transition to sunsetSky and verify smooth continuation
        scene.Step(0.5, sunsetSky);
        var jumpAtRetarget = SkyGradient.GetMaxChannelDifference(
            midGradient,
            scene.CurrentGradient
        );

        var steps = 1;
        while (!scene.IsSettled(sunsetSky) && steps < 300)
        {
            scene.Step(0.5, sunsetSky);
            steps++;
        }

        // Assert
        jumpAtRetarget.Should().BeLessThanOrEqualTo(3);
        scene.IsSettled(sunsetSky).Should().BeTrue();
    }

    [Fact]
    public void I_keep_bright_day_to_deep_night_transitions_perceptually_even_near_black()
    {
        // Arrange: midday clear sky vs deep astronomical midnight
        var dayInstant = new DateTimeOffset(2026, 6, 21, 19, 0, 0, TimeSpan.Zero);
        var nightInstant = new DateTimeOffset(2026, 6, 22, 6, 30, 0, TimeSpan.Zero);
        var location = new GeoLocation(47.6, -122.3);
        var daySky = DynamicWallpaper.ComputeSkyGradient(
            45.0,
            180.0,
            dayInstant,
            location,
            SkyConditions.Clear
        );
        var nightSky = DynamicWallpaper.ComputeSkyGradient(
            -18.0,
            0.0,
            nightInstant,
            location,
            SkyConditions.Clear
        );

        static int MeasureMaxStepDelta(SkyGradient from, SkyGradient to)
        {
            var scene = new SkySceneState();
            scene.Snap(from);
            var maxDelta = 0;
            var steps = 0;
            while (!scene.IsSettled(to) && steps < 300)
            {
                var prev = scene.CurrentGradient;
                scene.Step(0.5, to);
                maxDelta = Math.Max(
                    maxDelta,
                    SkyGradient.GetMaxChannelDifference(prev, scene.CurrentGradient)
                );
                steps++;
            }

            scene.IsSettled(to).Should().BeTrue();
            return maxDelta;
        }

        // Act & Assert: neither fading into night nor brightening into day should pop near black
        MeasureMaxStepDelta(daySky, nightSky).Should().BeLessThanOrEqualTo(4);
        MeasureMaxStepDelta(nightSky, daySky).Should().BeLessThanOrEqualTo(4);
    }

    [Fact]
    public void I_compute_manual_sun_azimuth_smoothly_across_day_night_and_inverted_schedules()
    {
        // Normal daytime schedule: 07:00 -> 19:00
        var normal = new SolarTimes(new TimeOnly(7, 0), new TimeOnly(19, 0));
        static DateTimeOffset At(int hour, int minute = 0) =>
            new(2026, 6, 21, hour, minute, 0, TimeSpan.Zero);

        DynamicWallpaper.GetSunAzimuth(normal, At(7, 0)).Should().BeApproximately(90.0, 0.01);
        DynamicWallpaper.GetSunAzimuth(normal, At(13, 0)).Should().BeApproximately(180.0, 0.01);
        DynamicWallpaper.GetSunAzimuth(normal, At(19, 0)).Should().BeApproximately(270.0, 0.01);
        DynamicWallpaper.GetSunAzimuth(normal, At(21, 0)).Should().BeApproximately(270.0, 0.01);
        DynamicWallpaper.GetSunAzimuth(normal, At(5, 0)).Should().BeApproximately(90.0, 0.01);

        // Inverted night-shift schedule: 20:00 -> 08:00
        var inverted = new SolarTimes(new TimeOnly(20, 0), new TimeOnly(8, 0));
        DynamicWallpaper.GetSunAzimuth(inverted, At(20, 0)).Should().BeApproximately(90.0, 0.01);
        DynamicWallpaper.GetSunAzimuth(inverted, At(2, 0)).Should().BeApproximately(180.0, 0.01);
        DynamicWallpaper.GetSunAzimuth(inverted, At(8, 0)).Should().BeApproximately(270.0, 0.01);
        DynamicWallpaper.GetSunAzimuth(inverted, At(10, 0)).Should().BeApproximately(270.0, 0.01);
        DynamicWallpaper.GetSunAzimuth(inverted, At(18, 0)).Should().BeApproximately(90.0, 0.01);

        // Degenerate schedule: sunrise == sunset
        var degenerate = new SolarTimes(new TimeOnly(7, 0), new TimeOnly(7, 0));
        DynamicWallpaper.GetSunAzimuth(degenerate, At(12, 0)).Should().Be(180.0);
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
