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

    public static SkyColor LerpPerceptual(SkyColor a, SkyColor b, double t)
    {
        if (t <= 0.0)
            return a;
        if (t >= 1.0)
            return b;
        if (a == b)
            return a;

        var k = Math.Clamp(t, 0.0, 1.0);
        var (aL, aA, aB) = ToOklab(a);
        var (bL, bA, bB) = ToOklab(b);
        return FromOklab(aL + (bL - aL) * k, aA + (bA - aA) * k, aB + (bB - aB) * k);
    }

    private static (double L, double A, double B) ToOklab(SkyColor c)
    {
        var (r, g, b) = c.ToLinearRgb();
        var l = 0.4122214708 * r + 0.5363325363 * g + 0.0514459929 * b;
        var m = 0.2119034982 * r + 0.6806995451 * g + 0.1073969566 * b;
        var s = 0.0883024619 * r + 0.2817188376 * g + 0.6299787005 * b;

        var lRoot = Math.Cbrt(Math.Max(0.0, l));
        var mRoot = Math.Cbrt(Math.Max(0.0, m));
        var sRoot = Math.Cbrt(Math.Max(0.0, s));

        return (
            0.2104542553 * lRoot + 0.7936177850 * mRoot - 0.0040720468 * sRoot,
            1.9779984951 * lRoot - 2.4285922050 * mRoot + 0.4505937099 * sRoot,
            0.0259040371 * lRoot + 0.7827717662 * mRoot - 0.8086757660 * sRoot
        );
    }

    private static SkyColor FromOklab(double okL, double okA, double okB)
    {
        var lRoot = okL + 0.3963377774 * okA + 0.2158037573 * okB;
        var mRoot = okL - 0.1055613458 * okA - 0.0638541728 * okB;
        var sRoot = okL - 0.0894841775 * okA - 1.2914855480 * okB;

        var l = lRoot * lRoot * lRoot;
        var m = mRoot * mRoot * mRoot;
        var s = sRoot * sRoot * sRoot;

        var r = +4.0767416621 * l - 3.3077115913 * m + 0.2309699292 * s;
        var g = -1.2684380046 * l + 2.6097574011 * m - 0.3413193965 * s;
        var b = -0.0041960863 * l - 0.7034186147 * m + 1.7076147010 * s;

        return FromLinearRgb(r, g, b);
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

    public static SkyGradient LerpPerceptual(SkyGradient a, SkyGradient b, double t)
    {
        var k = Math.Clamp(t, 0.0, 1.0);
        return new SkyGradient(
            SkyColor.LerpPerceptual(a.Zenith, b.Zenith, k),
            SkyColor.LerpPerceptual(a.Upper, b.Upper, k),
            SkyColor.LerpPerceptual(a.Mid, b.Mid, k),
            SkyColor.LerpPerceptual(a.Lower, b.Lower, k),
            SkyColor.LerpPerceptual(a.NearHorizon, b.NearHorizon, k),
            SkyColor.LerpPerceptual(a.Horizon, b.Horizon, k),
            SkyColor.LerpPerceptual(a.Glow, b.Glow, k),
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
/// Frame-rate-independent perceptually uniform (OKLab) smoother for real-time sky transitions so
/// sudden weather or sun shifts glide imperceptibly over proportional durations (~1.5 levels/sec,
/// up to 60 s) and settle to 0% GPU idle when converged.
/// </summary>
public sealed class SkySceneState
{
    private const double SecondsPerPerceptualStep = 0.65;
    private const double MinTransitionDurationSeconds = 0.65;
    private const double MaxTransitionDurationSeconds = 60.0;

    private bool _isInitialized;
    private bool _hasActiveTransition;
    private SkyGradient _fromGradient;
    private SkyGradient _targetGradient;
    private double _elapsedSeconds;
    private double _durationSeconds;

    public SkyGradient CurrentGradient { get; private set; }

    public static double ComputeTransitionDuration(SkyGradient from, SkyGradient to)
    {
        var maxColorDiff = SkyGradient.GetMaxChannelDifference(from, to);
        var glowDiff = Math.Abs(from.GlowStrength - to.GlowStrength);
        var sunDiff = Math.Abs(from.SunHorizontalPosition - to.SunHorizontalPosition);
        var spreadDiff = Math.Abs(from.GlowSpread - to.GlowSpread);

        var perceptualSteps = Math.Max(
            maxColorDiff,
            Math.Max(glowDiff / 0.006, Math.Max(sunDiff / 0.004, spreadDiff / 0.015))
        );
        if (perceptualSteps <= 0.0)
            return 0.0;

        return Math.Clamp(
            perceptualSteps * SecondsPerPerceptualStep,
            MinTransitionDurationSeconds,
            MaxTransitionDurationSeconds
        );
    }

    public bool IsSettled(SkyGradient target) =>
        _isInitialized
        && SkyGradient.GetMaxChannelDifference(CurrentGradient, target) == 0
        && Math.Abs(CurrentGradient.GlowStrength - target.GlowStrength) < 0.004
        && Math.Abs(CurrentGradient.SunHorizontalPosition - target.SunHorizontalPosition) < 0.002
        && Math.Abs(CurrentGradient.GlowSpread - target.GlowSpread) < 0.01;

    public void Snap(SkyGradient target)
    {
        CurrentGradient = target;
        _fromGradient = target;
        _targetGradient = target;
        _elapsedSeconds = 0.0;
        _durationSeconds = 0.0;
        _hasActiveTransition = false;
        _isInitialized = true;
    }

    public void Step(double deltaSeconds, SkyGradient target)
    {
        if (!_isInitialized || IsSettled(target))
        {
            Snap(target);
            return;
        }

        if (!_hasActiveTransition || _targetGradient != target)
        {
            _fromGradient = CurrentGradient;
            _targetGradient = target;
            _elapsedSeconds = 0.0;
            _durationSeconds = ComputeTransitionDuration(_fromGradient, _targetGradient);
            _hasActiveTransition = true;

            if (_durationSeconds <= 0.0)
            {
                Snap(target);
                return;
            }

            // Cap the very first frame step so waking from long idle never jumps forward abruptly
            _elapsedSeconds += Math.Clamp(deltaSeconds, 0.001, 0.5);
        }
        else
        {
            _elapsedSeconds += Math.Clamp(deltaSeconds, 0.001, 1.0);
        }

        var progress = Math.Clamp(_elapsedSeconds / _durationSeconds, 0.0, 1.0);
        if (progress >= 1.0)
            Snap(target);
        else
            CurrentGradient = SkyGradient.LerpPerceptual(_fromGradient, _targetGradient, progress);
    }

    public void Reset()
    {
        _isInitialized = false;
        _hasActiveTransition = false;
        _elapsedSeconds = 0.0;
        _durationSeconds = 0.0;
    }
}
