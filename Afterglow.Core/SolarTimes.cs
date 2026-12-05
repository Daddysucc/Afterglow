using System;
using PowerKit.Extensions;

namespace Afterglow.Core;

public enum SolarDayKind
{
    Normal,
    MidnightSun,
    PolarNight,
}

// Times are presented in the current timezone, which is a flimsy convention
public readonly record struct SolarTimes(
    TimeOnly Sunrise,
    TimeOnly Sunset,
    SolarDayKind Kind = SolarDayKind.Normal
)
{
    /// <summary>
    /// Whether the sun is up at the given time of day (all day under the midnight sun, and not
    /// at all in the polar night).
    /// </summary>
    public bool IsSunUpAt(TimeOnly time) =>
        Kind switch
        {
            SolarDayKind.MidnightSun => true,
            SolarDayKind.PolarNight => false,
            // (sunset can come before sunrise on the clock, e.g. far to the west of a time zone)
            _ when Sunrise <= Sunset => time >= Sunrise && time < Sunset,
            _ => time >= Sunrise || time < Sunset,
        };

    private static double DegreesToRadians(double degree) => degree * (Math.PI / 180);

    private static double RadiansToDegrees(double radians) => radians * 180 / Math.PI;

    private static (TimeOnly Time, double RawCos) CalculateSolarTime(
        GeoLocation location,
        DateTimeOffset instant,
        double zenith,
        bool isSunrise
    )
    {
        // Based on https://edwilliams.org/sunrise_sunset_algorithm.htm

        // Convert longitude to hour value and calculate an approximate time
        var lngHours = location.Longitude / 15;
        var timeApproxHours = isSunrise ? 6 : 18;
        var timeApproxDays = instant.DayOfYear + (timeApproxHours - lngHours) / 24;

        // Calculate Sun's mean anomaly
        var sunMeanAnomaly = 0.9856 * timeApproxDays - 3.289;

        // Calculate Sun's true longitude
        var sunLng = (
            sunMeanAnomaly
            + 282.634
            + 1.916 * Math.Sin(DegreesToRadians(sunMeanAnomaly))
            + 0.020 * Math.Sin(2 * DegreesToRadians(sunMeanAnomaly))
        ).Wrap(0, 360);

        // Calculate Sun's right ascension
        var sunRightAsc = RadiansToDegrees(Math.Atan(0.91764 * Math.Tan(DegreesToRadians(sunLng))))
            .Wrap(0, 360);

        // Right ascension value needs to be in the same quadrant as true longitude
        var sunLngQuad = Math.Floor(sunLng / 90) * 90;
        var sunRightAscQuad = Math.Floor(sunRightAsc / 90) * 90;
        var sunRightAscHours = (sunRightAsc + (sunLngQuad - sunRightAscQuad)) / 15;

        // Calculate Sun's declination
        var sinDec = 0.39782 * Math.Sin(DegreesToRadians(sunLng));
        var cosDec = Math.Cos(Math.Asin(sinDec));

        // Calculate Sun's zenith local hour (guard cosLat near exact poles ±90°)
        var latRad = DegreesToRadians(location.Latitude);
        var denom = cosDec * Math.Cos(latRad);
        var numer = Math.Cos(DegreesToRadians(zenith)) - sinDec * Math.Sin(latRad);
        var rawCos = Math.Abs(denom) < 1e-9 ? (numer < 0 ? -2.0 : 2.0) : numer / denom;
        var sunLocalHoursCos = Math.Clamp(rawCos, -1, 1);

        // Calculate the local time of Sun's highest point
        var sunLocalHours =
            (
                isSunrise
                    ? 360 - RadiansToDegrees(Math.Acos(sunLocalHoursCos))
                    : RadiansToDegrees(Math.Acos(sunLocalHoursCos))
            ) / 15;

        // Calculate the mean time of the event
        var meanHours = sunLocalHours + sunRightAscHours - 0.06571 * timeApproxDays - 6.622;

        // Adjust mean time to UTC
        var utcHours = (meanHours - lngHours).Wrap(0, 24);

        // Adjust UTC time to local time
        // (we use the provided offset because it's impossible to calculate timezone from coordinates)
        var localHours = (utcHours + instant.Offset.TotalHours).Wrap(0, 24);

        return (TimeOnly.MinValue.Add(TimeSpan.FromHours(localHours)), rawCos);
    }

    public static SolarTimes Calculate(GeoLocation location, DateTimeOffset instant)
    {
        var (sunrise, sunriseCos) = CalculateSolarTime(location, instant, 90.83, true);
        var (sunset, sunsetCos) = CalculateSolarTime(location, instant, 90.83, false);

        var kind =
            sunriseCos < -1.0 || sunsetCos < -1.0 ? SolarDayKind.MidnightSun
            : sunriseCos > 1.0 && sunsetCos > 1.0 ? SolarDayKind.PolarNight
            : SolarDayKind.Normal;

        return new SolarTimes(sunrise, sunset, kind);
    }
}
