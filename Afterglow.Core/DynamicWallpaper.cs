using System;
using System.Collections.Generic;

namespace Afterglow.Core;

/// <summary>
/// A color of the dynamic wallpaper (0 to 255 each).
/// </summary>
public readonly record struct WallpaperColor(byte Red, byte Green, byte Blue)
{
    internal static WallpaperColor From(double red, double green, double blue) =>
        new(ToByte(red), ToByte(green), ToByte(blue));

    private static byte ToByte(double value) => (byte)Math.Round(Math.Clamp(value, 0, 255));

    internal WallpaperColor Lerp(WallpaperColor other, double amount) =>
        From(
            Red + (other.Red - Red) * amount,
            Green + (other.Green - Green) * amount,
            Blue + (other.Blue - Blue) * amount
        );

    internal WallpaperColor Scale(double factor) =>
        From(Red * factor, Green * factor, Blue * factor);

    /// <summary>
    /// The largest difference in any channel (0 to 255).
    /// </summary>
    public static int GetDifference(WallpaperColor a, WallpaperColor b) =>
        Math.Max(
            Math.Abs(a.Red - b.Red),
            Math.Max(Math.Abs(a.Green - b.Green), Math.Abs(a.Blue - b.Blue))
        );
}

/// <summary>
/// What the dynamic wallpaper looks like: a sky that fades from its top down to the horizon, and
/// a glow rising from the horizon around where the sun is.
/// </summary>
public readonly record struct WallpaperPalette(
    WallpaperColor SkyTop,
    WallpaperColor SkyMiddle,
    WallpaperColor SkyHorizon,
    WallpaperColor Glow,
    double GlowStrength
);

/// <summary>
/// Evaluates the physical 6-stop sky gradient via <see cref="SpectralAtmosphere" />, along with
/// astronomical solar positions and matching Windows accent colors.
/// </summary>
public static class DynamicWallpaper
{
    private const double LowestStop = -18;
    private const double HighestStop = 30;
    private const double DefaultLatitude = 45;

    private static readonly GeoLocation FallbackGeoLocation = new(47.6062, -122.3321);
    private static readonly DateTimeOffset ReferenceDate = new(
        2026,
        6,
        21,
        12,
        0,
        0,
        TimeSpan.Zero
    );

    /// <summary>
    /// Gets the sky for the given elevation of the sun (in degrees, negative below the horizon).
    /// </summary>
    public static WallpaperPalette GetPalette(double sunElevation) =>
        GetPalette(sunElevation, SkyConditions.Clear);

    /// <summary>
    /// Gets the sky for the given elevation of the sun under the given weather using the physical
    /// 19-band radiative transfer model.
    /// </summary>
    public static WallpaperPalette GetPalette(double sunElevation, SkyConditions conditions) =>
        ComputeSkyGradient(
                sunElevation,
                180.0,
                ReferenceDate,
                location: null,
                conditions,
                includeMoonlight: false,
                alignHorizonWithSunAzimuth: false,
                includeLightPollution: false,
                includeAurora: false,
                viewAzimuthDeg: null
            )
            .ToPalette();

    /// <summary>
    /// Computes the full 6-stop linear-light sky gradient for real-time D3D11 or image rendering.
    /// </summary>
    public static SkyGradient ComputeSkyGradient(
        double sunElevation,
        double sunAzimuth,
        DateTimeOffset instant,
        GeoLocation? location,
        SkyConditions conditions,
        bool includeMoonlight = true,
        bool alignHorizonWithSunAzimuth = true,
        bool includeLightPollution = false,
        bool includeAurora = true,
        double? viewAzimuthDeg = null
    )
    {
        var effectiveLoc = location is { IsValid: true } loc ? loc : FallbackGeoLocation;
        var solar = new SolarPosition(sunElevation, sunAzimuth);
        var lunar =
            includeMoonlight && location is { IsValid: true }
                ? Astronomy.ComputeLunarPosition(effectiveLoc, instant)
                : new LunarPosition(-20.0, 180.0, 0.0, 180.0);

        return SpectralAtmosphere.ComputeGradient(
            solar,
            lunar,
            conditions,
            effectiveLoc,
            instant,
            includeMoonlight: includeMoonlight && location is { IsValid: true },
            alignHorizonWithSunAzimuth: alignHorizonWithSunAzimuth,
            includeLightPollution: includeLightPollution && location is { IsValid: true },
            simulateHumanNightVision: true,
            includeAurora: includeAurora && location is { IsValid: true },
            viewAzimuthDeg: viewAzimuthDeg
        );
    }

    /// <summary>
    /// The number of reference stops along the sun's elevation curve (see <see cref="GetStops" />).
    /// </summary>
    public const int StopCount = 48;

    // (worked out on first use only: it takes a few hundred evaluations of the sky)
    private static readonly Lazy<(double[] Stops, int Step)> ClearSkies = new(() =>
        CreateStops(StopCount)
    );

    private static double[] Stops => ClearSkies.Value.Stops;

    public static int StepSize => ClearSkies.Value.Step;

    public static IReadOnlyList<double> GetStops() => Stops;

    private static (double[] Stops, int Step) CreateStops(int count)
    {
        const double increment = 0.05;
        var elevations = new List<double>();
        var distances = new List<double>();
        var distance = 0.0;
        var previous = ToLevels(GetPalette(LowestStop));

        for (var elevation = LowestStop; elevation <= HighestStop + 1e-9; elevation += increment)
        {
            var levels = ToLevels(GetPalette(elevation));
            var change = 0.0;
            for (var i = 0; i < levels.Length; i++)
                change = Math.Max(change, Math.Abs(levels[i] - previous[i]));

            distance += change;
            previous = levels;

            elevations.Add(elevation);
            distances.Add(distance);
        }

        var stops = new double[count];
        var j = 0;
        for (var i = 0; i < count; i++)
        {
            var target = distance * i / (count - 1);
            while (j < distances.Count - 1 && distances[j] < target)
                j++;

            stops[i] = Math.Round(elevations[j], 2);
        }

        stops[0] = LowestStop;
        stops[^1] = HighestStop;

        return (stops, Math.Clamp((int)Math.Ceiling(distance / (count - 1)), 5, 20));
    }

    private static double[] ToLevels(WallpaperPalette p) =>
        [
            p.SkyTop.Red,
            p.SkyTop.Green,
            p.SkyTop.Blue,
            p.SkyMiddle.Red,
            p.SkyMiddle.Green,
            p.SkyMiddle.Blue,
            p.SkyHorizon.Red,
            p.SkyHorizon.Green,
            p.SkyHorizon.Blue,
            p.Glow.Red,
            p.Glow.Green,
            p.Glow.Blue,
            p.GlowStrength * 255.0,
        ];

    public static int GetStopIndex(double sunElevation)
    {
        var best = 0;
        for (var i = 1; i < Stops.Length; i++)
        {
            if (Math.Abs(Stops[i] - sunElevation) < Math.Abs(Stops[best] - sunElevation))
                best = i;
        }

        return best;
    }

    private const double GoldenHourElevation = 6;

    public static AccentTime GetAccentTime(CycleStage stage, double sunElevation) =>
        stage switch
        {
            CycleStage.Night => AccentTime.Night,
            CycleStage.Evening => AccentTime.GoldenHour,
            _ when sunElevation < GoldenHourElevation => AccentTime.GoldenHour,
            _ => AccentTime.Day,
        };

    // The accent colors are always the same, so they're only worked out once
    private static readonly Lazy<WallpaperColor> GoldenHourAccentColor = new(() =>
    {
        var g = GetPalette(0).Glow;
        return new WallpaperColor(
            (byte)(g.Red * 0.92),
            (byte)(g.Green * 0.88),
            (byte)(g.Blue * 0.85)
        );
    });

    private static readonly Lazy<WallpaperColor> DayAccentColor = new(() =>
        GetPalette(HighestStop).SkyTop
    );

    public static WallpaperColor GetAccentColor(AccentTime time) =>
        time switch
        {
            AccentTime.Night => new WallpaperColor(32, 48, 108),
            AccentTime.GoldenHour => GoldenHourAccentColor.Value,
            _ => DayAccentColor.Value,
        };

    public static double GetSunElevation(
        SolarTimes solarTimes,
        DateTimeOffset instant,
        double? latitude
    )
    {
        var dayLength = Wrap(
            (solarTimes.Sunset.ToTimeSpan() - solarTimes.Sunrise.ToTimeSpan()).TotalHours
        );

        if (dayLength < 0.1)
            return LowestStop - 1;
        if (dayLength > 23.9)
            return HighestStop;

        var nightLength = 24 - dayLength;

        var lat = latitude ?? DefaultLatitude;
        var declination = 23.44 * Math.Sin(2 * Math.PI * (284 + instant.DayOfYear) / 365);
        var highest = Math.Max(90 - Math.Abs(lat - declination), 1);
        var lowest = Math.Max(90 - Math.Abs(lat + declination), 1);

        var sinceSunrise = Wrap((instant.TimeOfDay - solarTimes.Sunrise.ToTimeSpan()).TotalHours);

        if (sinceSunrise < dayLength)
            return highest * Math.Sin(Math.PI * sinceSunrise / dayLength);

        var depth = Math.Min(highest * nightLength / dayLength, lowest);
        return -depth * Math.Sin(Math.PI * (sinceSunrise - dayLength) / nightLength);
    }

    public static double GetSunAzimuth(SolarTimes solarTimes, DateTimeOffset instant)
    {
        var dayLength = Wrap(
            (solarTimes.Sunset.ToTimeSpan() - solarTimes.Sunrise.ToTimeSpan()).TotalHours
        );

        if (dayLength < 0.1)
            return 180.0;

        var sinceSunrise = Wrap((instant.TimeOfDay - solarTimes.Sunrise.ToTimeSpan()).TotalHours);
        if (sinceSunrise <= dayLength)
            return 90.0 + 180.0 * Math.Clamp(sinceSunrise / dayLength, 0.0, 1.0);

        var nightLength = Math.Max(0.0, 24.0 - dayLength);
        return sinceSunrise - dayLength <= nightLength * 0.5 ? 270.0 : 90.0;
    }

    private static double Wrap(double hours) => ((hours % 24) + 24) % 24;

    public static double GetSunElevation(GeoLocation location, DateTimeOffset instant) =>
        Astronomy.ComputeSolarPosition(location, instant).Elevation;

    public static int GetDifference(WallpaperPalette a, WallpaperPalette b) =>
        Math.Max(
            Math.Max(
                WallpaperColor.GetDifference(a.SkyTop, b.SkyTop),
                WallpaperColor.GetDifference(a.SkyMiddle, b.SkyMiddle)
            ),
            Math.Max(
                Math.Max(
                    WallpaperColor.GetDifference(a.SkyHorizon, b.SkyHorizon),
                    (int)
                        Math.Round(
                            WallpaperColor.GetDifference(a.Glow, b.Glow)
                                * Math.Max(a.GlowStrength, b.GlowStrength)
                        )
                ),
                (int)Math.Round(Math.Abs(a.GlowStrength - b.GlowStrength) * 255)
            )
        );

    public static WallpaperPalette StepTowards(
        WallpaperPalette from,
        WallpaperPalette to,
        int maxStep
    )
    {
        var difference = GetDifference(from, to);
        if (difference <= maxStep)
            return to;

        var amount = (double)maxStep / difference;

        return new WallpaperPalette(
            from.SkyTop.Lerp(to.SkyTop, amount),
            from.SkyMiddle.Lerp(to.SkyMiddle, amount),
            from.SkyHorizon.Lerp(to.SkyHorizon, amount),
            from.Glow.Lerp(to.Glow, amount),
            from.GlowStrength + (to.GlowStrength - from.GlowStrength) * amount
        );
    }

    public static WallpaperColor StepTowards(WallpaperColor from, WallpaperColor to, int maxStep)
    {
        var difference = WallpaperColor.GetDifference(from, to);
        return difference <= maxStep ? to : from.Lerp(to, (double)maxStep / difference);
    }
}

public enum AccentTime
{
    Day,
    GoldenHour,
    Night,
}
