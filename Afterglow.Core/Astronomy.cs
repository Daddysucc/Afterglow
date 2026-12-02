using System;

namespace Afterglow.Core;

public readonly record struct SolarPosition(double Elevation, double Azimuth);

public readonly record struct LunarPosition(
    double Elevation,
    double Azimuth,
    double Illumination,
    double PhaseAngle
);

/// <summary>
/// Solar (NOAA) and lunar (Meeus simplified ephemeris) horizontal coordinate calculators,
/// geomagnetic latitude (IGRF-13 dipole), and topocentric solar eclipse estimation.
/// </summary>
public static class Astronomy
{
    private const double DegToRad = Math.PI / 180.0;
    private const double RadToDeg = 180.0 / Math.PI;

    /// <summary>
    /// Computes the sun's apparent elevation (degrees above horizon, refraction-corrected)
    /// and azimuth (degrees clockwise from North, 0..360) for a given location and instant.
    /// </summary>
    public static SolarPosition ComputeSolarPosition(GeoLocation location, DateTimeOffset instant)
    {
        var utc = instant.ToUniversalTime();
        var jd = ToJulianDay(utc);
        var jc = (jd - 2451545.0) / 36525.0;

        var geomMeanLongSun = NormalizeDegrees(280.46646 + jc * (36000.76983 + jc * 0.0003032));
        var geomMeanAnomSun = 357.52911 + jc * (35999.05029 - 0.0001537 * jc);
        var eccentEarthOrbit = 0.016708634 - jc * (0.000042037 + 0.0000001267 * jc);

        var sunEqOfCtr =
            Math.Sin(geomMeanAnomSun * DegToRad) * (1.914602 - jc * (0.004817 + 0.000014 * jc))
            + Math.Sin(2.0 * geomMeanAnomSun * DegToRad) * (0.019993 - 0.000101 * jc)
            + Math.Sin(3.0 * geomMeanAnomSun * DegToRad) * 0.000289;

        var sunTrueLong = geomMeanLongSun + sunEqOfCtr;
        var sunAppLong =
            sunTrueLong - 0.00569 - 0.00478 * Math.Sin((125.04 - 1934.136 * jc) * DegToRad);

        var meanObliqEcliptic =
            23.0 + (26.0 + (21.448 - jc * (46.815 + jc * (0.00059 - jc * 0.001813))) / 60.0) / 60.0;
        var obliqCorr = meanObliqEcliptic + 0.00256 * Math.Cos((125.04 - 1934.136 * jc) * DegToRad);

        var declRad = Math.Asin(Math.Sin(obliqCorr * DegToRad) * Math.Sin(sunAppLong * DegToRad));

        var y = Math.Tan(obliqCorr / 2.0 * DegToRad);
        y *= y;

        var eqOfTime =
            4.0
            * RadToDeg
            * (
                y * Math.Sin(2.0 * geomMeanLongSun * DegToRad)
                - 2.0 * eccentEarthOrbit * Math.Sin(geomMeanAnomSun * DegToRad)
                + 4.0
                    * eccentEarthOrbit
                    * y
                    * Math.Sin(geomMeanAnomSun * DegToRad)
                    * Math.Cos(2.0 * geomMeanLongSun * DegToRad)
                - 0.5 * y * y * Math.Sin(4.0 * geomMeanLongSun * DegToRad)
                - 1.25
                    * eccentEarthOrbit
                    * eccentEarthOrbit
                    * Math.Sin(2.0 * geomMeanAnomSun * DegToRad)
            );

        var timePastMidnightMinutes =
            utc.Hour * 60.0 + utc.Minute + utc.Second / 60.0 + utc.Millisecond / 60000.0;
        var trueSolarTime = NormalizeMinutes(
            timePastMidnightMinutes + eqOfTime + 4.0 * location.Longitude
        );
        var hourAngleDeg =
            trueSolarTime / 4.0 < 0 ? trueSolarTime / 4.0 + 180.0 : trueSolarTime / 4.0 - 180.0;

        var (elevation, azimuth) = EquatorialToHorizontal(
            declRad,
            hourAngleDeg * DegToRad,
            location.Latitude * DegToRad
        );

        return new SolarPosition(ApplyAtmosphericRefraction(elevation), azimuth);
    }

    /// <summary>
    /// Computes the moon's apparent elevation, azimuth, illuminated fraction [0..1],
    /// and elongation phase angle in degrees [0..360] using Meeus' simplified lunar ephemeris.
    /// </summary>
    public static LunarPosition ComputeLunarPosition(GeoLocation location, DateTimeOffset instant)
    {
        var utc = instant.ToUniversalTime();
        var jd = ToJulianDay(utc);
        var t = (jd - 2451545.0) / 36525.0;

        var lPrime = NormalizeDegrees(218.3164477 + 481267.88123421 * t - 0.0015786 * t * t);
        var d = NormalizeDegrees(297.8501921 + 445267.1114034 * t - 0.0018819 * t * t);
        var m = NormalizeDegrees(357.5291092 + 35999.0502909 * t - 0.0001536 * t * t);
        var mPrime = NormalizeDegrees(134.9633964 + 477198.8675055 * t + 0.0087414 * t * t);
        var f = NormalizeDegrees(93.2720950 + 483202.0175233 * t - 0.0036539 * t * t);

        var lambda =
            lPrime
            + 6.289 * Math.Sin(mPrime * DegToRad)
            + 1.274 * Math.Sin((2.0 * d - mPrime) * DegToRad)
            + 0.658 * Math.Sin(2.0 * d * DegToRad)
            + 0.214 * Math.Sin(2.0 * mPrime * DegToRad)
            - 0.186 * Math.Sin(m * DegToRad)
            - 0.114 * Math.Sin(2.0 * f * DegToRad);

        var beta =
            5.128 * Math.Sin(f * DegToRad)
            + 0.280 * Math.Sin((mPrime + f) * DegToRad)
            + 0.277 * Math.Sin((mPrime - f) * DegToRad)
            + 0.173 * Math.Sin((2.0 * d - f) * DegToRad);

        var obliq = (23.439291 - 0.0130042 * t) * DegToRad;
        var lambdaRad = NormalizeDegrees(lambda) * DegToRad;
        var betaRad = beta * DegToRad;

        var raRad = Math.Atan2(
            Math.Sin(lambdaRad) * Math.Cos(obliq) - Math.Tan(betaRad) * Math.Sin(obliq),
            Math.Cos(lambdaRad)
        );
        var declRad = Math.Asin(
            Math.Sin(betaRad) * Math.Cos(obliq)
                + Math.Cos(betaRad) * Math.Sin(obliq) * Math.Sin(lambdaRad)
        );

        var gmstDeg = NormalizeDegrees(
            280.46061837 + 360.98564736629 * (jd - 2451545.0) + 0.000387933 * t * t
        );
        var lstDeg = NormalizeDegrees(gmstDeg + location.Longitude);
        var raDeg = NormalizeDegrees(raRad * RadToDeg);
        var hourAngleRad = NormalizeDegrees(lstDeg - raDeg) * DegToRad;

        var (elevation, azimuth) = EquatorialToHorizontal(
            declRad,
            hourAngleRad,
            location.Latitude * DegToRad
        );

        var parallaxCorrection = 0.95 * Math.Cos(Math.Clamp(elevation, -90.0, 90.0) * DegToRad);
        var apparentElevation = ApplyAtmosphericRefraction(elevation - parallaxCorrection);

        var phaseAngle = NormalizeDegrees(
            180.0
                - d
                - 6.289 * Math.Sin(mPrime * DegToRad)
                + 2.100 * Math.Sin(m * DegToRad)
                - 1.274 * Math.Sin((2.0 * d - mPrime) * DegToRad)
                - 0.658 * Math.Sin(2.0 * d * DegToRad)
                - 0.214 * Math.Sin(2.0 * mPrime * DegToRad)
                - 0.110 * Math.Sin(d * DegToRad)
        );

        var illumination = Math.Clamp((1.0 + Math.Cos(phaseAngle * DegToRad)) * 0.5, 0.0, 1.0);
        return new LunarPosition(apparentElevation, azimuth, illumination, phaseAngle);
    }

    /// <summary>
    /// Computes centered-dipole geomagnetic latitude in degrees [-90, 90]
    /// using IGRF-13 north geomagnetic pole (80.7N, -72.7E).
    /// </summary>
    public static double ComputeGeomagneticLatitude(GeoLocation location)
    {
        const double poleLatRad = 80.7 * DegToRad;
        const double poleLonRad = -72.7 * DegToRad;

        var latRad = location.Latitude * DegToRad;
        var lonRad = location.Longitude * DegToRad;

        var sinGmlat =
            Math.Sin(latRad) * Math.Sin(poleLatRad)
            + Math.Cos(latRad) * Math.Cos(poleLatRad) * Math.Cos(lonRad - poleLonRad);
        return Math.Asin(Math.Clamp(sinGmlat, -1.0, 1.0)) * RadToDeg;
    }

    /// <summary>
    /// Computes approximate topocentric solar eclipse coverage [0..1] from Sun-Moon angular separation.
    /// </summary>
    public static double EstimateSolarEclipseCoverage(GeoLocation location, DateTimeOffset instant)
    {
        var sun = ComputeSolarPosition(location, instant);
        if (sun.Elevation < -1.0)
            return 0.0;

        var moon = ComputeLunarPosition(location, instant);
        if (moon.Elevation < -1.0 || moon.Illumination > 0.08)
            return 0.0;

        var alt1 = sun.Elevation * DegToRad;
        var alt2 = moon.Elevation * DegToRad;
        var azDiff = (sun.Azimuth - moon.Azimuth) * DegToRad;

        var cosSep =
            Math.Sin(alt1) * Math.Sin(alt2) + Math.Cos(alt1) * Math.Cos(alt2) * Math.Cos(azDiff);
        var sepDeg = Math.Acos(Math.Clamp(cosSep, -1.0, 1.0)) * RadToDeg;

        if (sepDeg >= 0.53)
            return 0.0;

        if (sepDeg <= 0.03)
            return 1.0;

        return Math.Clamp(1.0 - (sepDeg - 0.03) / 0.50, 0.0, 1.0);
    }

    /// <summary>
    /// Offsets a geographic location along a compass bearing (degrees clockwise from North)
    /// by the given spherical Earth surface distance in km.
    /// </summary>
    public static GeoLocation ComputeHorizonOffsetLatLon(
        GeoLocation origin,
        double bearingDeg,
        double distanceKm
    )
    {
        var angDist = distanceKm / 6371.0;
        var brng = bearingDeg * DegToRad;
        var lat1 = origin.Latitude * DegToRad;
        var lon1 = origin.Longitude * DegToRad;

        var sinLat2 =
            Math.Sin(lat1) * Math.Cos(angDist)
            + Math.Cos(lat1) * Math.Sin(angDist) * Math.Cos(brng);
        var lat2 = Math.Asin(Math.Clamp(sinLat2, -1.0, 1.0));
        var lon2 =
            lon1
            + Math.Atan2(
                Math.Sin(brng) * Math.Sin(angDist) * Math.Cos(lat1),
                Math.Cos(angDist) - Math.Sin(lat1) * Math.Sin(lat2)
            );

        var lonDeg = (lon2 / DegToRad + 540.0) % 360.0 - 180.0;
        return new GeoLocation(Math.Clamp(lat2 / DegToRad, -90.0, 90.0), lonDeg);
    }

    private static (double Elevation, double Azimuth) EquatorialToHorizontal(
        double declRad,
        double hourAngleRad,
        double latRad
    )
    {
        var sinAlt =
            Math.Sin(latRad) * Math.Sin(declRad)
            + Math.Cos(latRad) * Math.Cos(declRad) * Math.Cos(hourAngleRad);
        sinAlt = Math.Clamp(sinAlt, -1.0, 1.0);
        var altRad = Math.Asin(sinAlt);

        var y = -Math.Sin(hourAngleRad);
        var x = Math.Tan(declRad) * Math.Cos(latRad) - Math.Sin(latRad) * Math.Cos(hourAngleRad);
        var azimuth = NormalizeDegrees(Math.Atan2(y, x) * RadToDeg);

        return (altRad * RadToDeg, azimuth);
    }

    private static double ApplyAtmosphericRefraction(double elevationDeg)
    {
        if (elevationDeg > 85.0)
            return elevationDeg;

        double refractionArcSec;
        if (elevationDeg > 5.0)
        {
            var tanE = Math.Tan(elevationDeg * DegToRad);
            refractionArcSec =
                58.1 / tanE - 0.07 / (tanE * tanE * tanE) + 0.000086 / Math.Pow(tanE, 5);
        }
        else if (elevationDeg > -0.575)
        {
            refractionArcSec =
                1735.0
                + elevationDeg
                    * (
                        -518.2
                        + elevationDeg * (103.4 + elevationDeg * (-12.79 + elevationDeg * 0.711))
                    );
        }
        else
        {
            refractionArcSec = -20.774 / Math.Tan(elevationDeg * DegToRad);
        }

        return elevationDeg + refractionArcSec / 3600.0;
    }

    private static double ToJulianDay(DateTimeOffset utc)
    {
        var dayFraction =
            (utc.Hour + (utc.Minute + (utc.Second + utc.Millisecond / 1000.0) / 60.0) / 60.0)
            / 24.0;
        var y = utc.Year;
        var m = utc.Month;
        if (m <= 2)
        {
            y -= 1;
            m += 12;
        }

        var a = y / 100;
        var b = 2 - a + a / 4;
        return Math.Floor(365.25 * (y + 4716))
            + Math.Floor(30.6001 * (m + 1))
            + utc.Day
            + dayFraction
            + b
            - 1524.5;
    }

    private static double NormalizeDegrees(double angle)
    {
        var res = angle % 360.0;
        return res < 0.0 ? res + 360.0 : res;
    }

    private static double NormalizeMinutes(double minutes)
    {
        var res = minutes % 1440.0;
        return res < 0.0 ? res + 1440.0 : res;
    }
}
