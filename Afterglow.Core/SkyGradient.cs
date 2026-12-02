using System;

namespace Afterglow.Core;

public readonly record struct SkyColor(byte Red, byte Green, byte Blue)
{
    public (float R, float G, float B) ToLinearRgb() =>
        (SrgbToLinear(Red / 255.0), SrgbToLinear(Green / 255.0), SrgbToLinear(Blue / 255.0));

    public WallpaperColor ToWallpaperColor() => new(Red, Green, Blue);

    public static SkyColor FromLinearRgb(double r, double g, double b) =>
        new(
            (byte)Math.Clamp(Math.Round(LinearToSrgb(r) * 255.0), 0, 255),
            (byte)Math.Clamp(Math.Round(LinearToSrgb(g) * 255.0), 0, 255),
            (byte)Math.Clamp(Math.Round(LinearToSrgb(b) * 255.0), 0, 255)
        );

    public static SkyColor LerpLinear(SkyColor a, SkyColor b, double t)
    {
        var k = Math.Clamp(t, 0.0, 1.0);
        var (ar, ag, ab) = a.ToLinearRgb();
        var (br, bg, bb) = b.ToLinearRgb();
        return FromLinearRgb(ar + (br - ar) * k, ag + (bg - ag) * k, ab + (bb - ab) * k);
    }

    public static int GetMaxChannelDifference(SkyColor a, SkyColor b) =>
        Math.Max(
            Math.Abs(a.Red - b.Red),
            Math.Max(Math.Abs(a.Green - b.Green), Math.Abs(a.Blue - b.Blue))
        );

    private static float SrgbToLinear(double c)
    {
        var clamped = Math.Clamp(c, 0.0, 1.0);
        var linear =
            clamped <= 0.04045 ? clamped / 12.92 : Math.Pow((clamped + 0.055) / 1.055, 2.4);
        return (float)linear;
    }

    private static double LinearToSrgb(double c)
    {
        var clamped = Math.Clamp(c, 0.0, 1.0);
        return clamped <= 0.0031308
            ? clamped * 12.92
            : 1.055 * Math.Pow(clamped, 1.0 / 2.4) - 0.055;
    }
}

/// <summary>
/// Six-stop linear-light vertical sky gradient from zenith (y = 0.00) to horizon (y = 1.00) plus
/// non-moving horizon solar/lunar scatter glow aligned with astronomical azimuth.
/// </summary>
public readonly record struct SkyGradient(
    SkyColor Zenith,
    SkyColor Upper,
    SkyColor Mid,
    SkyColor Lower,
    SkyColor NearHorizon,
    SkyColor Horizon,
    SkyColor Glow,
    double GlowStrength,
    double SunHorizontalPosition,
    double GlowSpread
)
{
    public static SkyGradient LerpLinear(SkyGradient a, SkyGradient b, double t)
    {
        var k = Math.Clamp(t, 0.0, 1.0);
        return new SkyGradient(
            SkyColor.LerpLinear(a.Zenith, b.Zenith, k),
            SkyColor.LerpLinear(a.Upper, b.Upper, k),
            SkyColor.LerpLinear(a.Mid, b.Mid, k),
            SkyColor.LerpLinear(a.Lower, b.Lower, k),
            SkyColor.LerpLinear(a.NearHorizon, b.NearHorizon, k),
            SkyColor.LerpLinear(a.Horizon, b.Horizon, k),
            SkyColor.LerpLinear(a.Glow, b.Glow, k),
            a.GlowStrength + (b.GlowStrength - a.GlowStrength) * k,
            a.SunHorizontalPosition + (b.SunHorizontalPosition - a.SunHorizontalPosition) * k,
            a.GlowSpread + (b.GlowSpread - a.GlowSpread) * k
        );
    }

    public static int GetMaxChannelDifference(SkyGradient a, SkyGradient b)
    {
        var d = SkyColor.GetMaxChannelDifference(a.Zenith, b.Zenith);
        d = Math.Max(d, SkyColor.GetMaxChannelDifference(a.Upper, b.Upper));
        d = Math.Max(d, SkyColor.GetMaxChannelDifference(a.Mid, b.Mid));
        d = Math.Max(d, SkyColor.GetMaxChannelDifference(a.Lower, b.Lower));
        d = Math.Max(d, SkyColor.GetMaxChannelDifference(a.NearHorizon, b.NearHorizon));
        d = Math.Max(d, SkyColor.GetMaxChannelDifference(a.Horizon, b.Horizon));
        d = Math.Max(d, SkyColor.GetMaxChannelDifference(a.Glow, b.Glow));
        return d;
    }

    public WallpaperPalette ToPalette() =>
        new(
            Zenith.ToWallpaperColor(),
            Mid.ToWallpaperColor(),
            Horizon.ToWallpaperColor(),
            Glow.ToWallpaperColor(),
            GlowStrength
        );
}

/// <summary>
/// Viewing compass orientation for the dynamic sky gradient.
/// </summary>
public enum SkyViewDirection
{
    Sun,
    North,
    Northeast,
    East,
    Southeast,
    South,
    Southwest,
    West,
    Northwest,
}

public static class SkyViewDirectionExtensions
{
    public static double? ToAzimuthDegrees(this SkyViewDirection direction) =>
        direction switch
        {
            SkyViewDirection.North => 0.0,
            SkyViewDirection.Northeast => 45.0,
            SkyViewDirection.East => 90.0,
            SkyViewDirection.Southeast => 135.0,
            SkyViewDirection.South => 180.0,
            SkyViewDirection.Southwest => 225.0,
            SkyViewDirection.West => 270.0,
            SkyViewDirection.Northwest => 315.0,
            _ => null,
        };
}

/// <summary>
/// Frame-rate-independent linear-light smoother for real-time sky transitions so GPU swaps run
/// smoothly when moving and settle to 0% GPU idle when converged.
/// </summary>
public sealed class SkySceneState
{
    private bool _isInitialized;

    public SkyGradient CurrentGradient { get; private set; }

    public bool IsSettled(SkyGradient target) =>
        _isInitialized
        && SkyGradient.GetMaxChannelDifference(CurrentGradient, target) == 0
        && Math.Abs(CurrentGradient.GlowStrength - target.GlowStrength) < 0.004
        && Math.Abs(CurrentGradient.SunHorizontalPosition - target.SunHorizontalPosition) < 0.002
        && Math.Abs(CurrentGradient.GlowSpread - target.GlowSpread) < 0.01;

    public void Snap(SkyGradient target)
    {
        CurrentGradient = target;
        _isInitialized = true;
    }

    public void Step(double deltaSeconds, SkyGradient target, double rate = 2.8)
    {
        if (!_isInitialized)
        {
            Snap(target);
            return;
        }

        var dt = Math.Clamp(deltaSeconds, 0.001, 0.25);
        var factor = 1.0 - Math.Exp(-dt * Math.Max(0.2, rate));
        CurrentGradient = SkyGradient.LerpLinear(CurrentGradient, target, factor);

        if (
            SkyGradient.GetMaxChannelDifference(CurrentGradient, target) <= 2
            && Math.Abs(CurrentGradient.GlowStrength - target.GlowStrength) < 0.01
            && Math.Abs(CurrentGradient.SunHorizontalPosition - target.SunHorizontalPosition)
                < 0.005
        )
        {
            CurrentGradient = target;
        }
    }

    public void Reset() => _isInitialized = false;
}
