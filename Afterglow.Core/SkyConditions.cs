using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Text.Json;

namespace Afterglow.Core;

/// <summary>
/// The weather and atmospheric measurements that the dynamic wallpaper's sky shows, each
/// normalized condition from 0 (none) to 1 (full), plus optional physical measurements used
/// by <see cref="SpectralAtmosphere" />.
/// </summary>
public readonly record struct SkyConditions(
    double LowClouds = 0,
    double MidClouds = 0,
    double HighClouds = 0,
    double Rain = 0,
    double Snow = 0,
    double Storm = 0,
    double Fog = 0,
    double Haze = 0,
    double Dust = 0,
    double Altitude = 0,
    double CloudThickness = 0,
    double Humidity = 0,
    double Smoke = 0,
    double? VisibilityKm = null,
    double? PressureHpa = null,
    double? DewPointC = null,
    double? TemperatureC = null,
    double SnowDepthM = 0,
    double? AerosolOpticalDepth550 = null,
    double? DirectRadiationWm2 = null,
    double? DiffuseRadiationWm2 = null,
    double? ShortwaveRadiationWm2 = null,
    double? UvTransmittance = null,
    double? OzoneDobson = null,
    double No2UgM3 = 0,
    double So2UgM3 = 0,
    double? ColumnWaterVaporKgM2 = null,
    double? BoundaryLayerHeightM = null,
    double? HorizonSunClearness = null,
    double HorizonRidgeAngleDeg = 0,
    double GeomagneticKp = 0,
    double EclipseCoverage = 0
)
{
    /// <summary>
    /// A clear sky (the same as having no weather at all).
    /// </summary>
    public static SkyConditions Clear => default;

    internal double[] ToArray() =>
        [
            LowClouds,
            MidClouds,
            HighClouds,
            Rain,
            Snow,
            Storm,
            Fog,
            Haze,
            Dust,
            Altitude,
            CloudThickness,
            Humidity,
        ];

    internal static SkyConditions FromArray(double[] v) =>
        new(
            v[0],
            v[1],
            v[2],
            v[3],
            v[4],
            v[5],
            v[6],
            v[7],
            v[8],
            v[9],
            v.Length > 10 ? v[10] : 0,
            v.Length > 11 ? v[11] : 0
        );

    internal bool HasExtendedValues =>
        Smoke > 0
        || VisibilityKm is not null
        || PressureHpa is not null
        || DewPointC is not null
        || TemperatureC is not null
        || SnowDepthM > 0
        || AerosolOpticalDepth550 is not null
        || DirectRadiationWm2 is not null
        || DiffuseRadiationWm2 is not null
        || ShortwaveRadiationWm2 is not null
        || UvTransmittance is not null
        || OzoneDobson is not null
        || No2UgM3 > 0
        || So2UgM3 > 0
        || ColumnWaterVaporKgM2 is not null
        || BoundaryLayerHeightM is not null
        || HorizonSunClearness is not null
        || HorizonRidgeAngleDeg > 0
        || GeomagneticKp > 0
        || EclipseCoverage > 0;

    public bool IsClear =>
        ToArray().All(v => v <= 0) && Smoke <= 0 && SnowDepthM <= 0 && EclipseCoverage <= 0;

    /// <summary>
    /// What this weather looks like, in a word or two: whatever stands out the most (a storm,
    /// snow, rain, fog, dust, haze or smoke), or else how cloudy it is.
    /// </summary>
    public SkyKind Kind
    {
        get
        {
            if (Storm >= 0.3)
                return SkyKind.Thunderstorm;
            if (Snow >= 0.05)
                return Snow >= 0.6 ? SkyKind.HeavySnow : SkyKind.Snow;
            if (Rain >= 0.05)
                return Rain switch
                {
                    < 0.3 => SkyKind.LightRain,
                    < 0.7 => SkyKind.Rain,
                    _ => SkyKind.HeavyRain,
                };
            if (Fog >= 0.4)
                return SkyKind.Fog;
            if (Dust >= 0.3)
                return SkyKind.Dust;
            if (Haze >= 0.3 || Smoke >= 0.3)
                return SkyKind.Haze;

            var cover = 1 - (1 - LowClouds) * (1 - MidClouds) * (1 - HighClouds);
            return cover switch
            {
                < 0.15 => SkyKind.Clear,
                < 0.8 when HighClouds >= LowClouds + MidClouds => SkyKind.HighClouds,
                < 0.45 => SkyKind.PartlyCloudy,
                < 0.8 => SkyKind.MostlyCloudy,
                _ => SkyKind.Overcast,
            };
        }
    }

    internal static SkyConditions Lerp(SkyConditions a, SkyConditions b, double amount)
    {
        var t = Math.Clamp(amount, 0, 1);
        static double Mix(double x, double y, double w) => x + (y - x) * w;
        static double? MixOpt(double? x, double? y, double w) =>
            (x, y) switch
            {
                ({ } vx, { } vy) => vx + (vy - vx) * w,
                _ => w < 0.5 ? x : y,
            };

        return new SkyConditions(
            LowClouds: Mix(a.LowClouds, b.LowClouds, t),
            MidClouds: Mix(a.MidClouds, b.MidClouds, t),
            HighClouds: Mix(a.HighClouds, b.HighClouds, t),
            Rain: Mix(a.Rain, b.Rain, t),
            Snow: Mix(a.Snow, b.Snow, t),
            Storm: Mix(a.Storm, b.Storm, t),
            Fog: Mix(a.Fog, b.Fog, t),
            Haze: Mix(a.Haze, b.Haze, t),
            Dust: Mix(a.Dust, b.Dust, t),
            Altitude: Mix(a.Altitude, b.Altitude, t),
            CloudThickness: Mix(a.CloudThickness, b.CloudThickness, t),
            Humidity: Mix(a.Humidity, b.Humidity, t),
            Smoke: Mix(a.Smoke, b.Smoke, t),
            VisibilityKm: MixOpt(a.VisibilityKm, b.VisibilityKm, t),
            PressureHpa: MixOpt(a.PressureHpa, b.PressureHpa, t),
            DewPointC: MixOpt(a.DewPointC, b.DewPointC, t),
            TemperatureC: MixOpt(a.TemperatureC, b.TemperatureC, t),
            SnowDepthM: Mix(a.SnowDepthM, b.SnowDepthM, t),
            AerosolOpticalDepth550: MixOpt(a.AerosolOpticalDepth550, b.AerosolOpticalDepth550, t),
            DirectRadiationWm2: MixOpt(a.DirectRadiationWm2, b.DirectRadiationWm2, t),
            DiffuseRadiationWm2: MixOpt(a.DiffuseRadiationWm2, b.DiffuseRadiationWm2, t),
            ShortwaveRadiationWm2: MixOpt(a.ShortwaveRadiationWm2, b.ShortwaveRadiationWm2, t),
            UvTransmittance: MixOpt(a.UvTransmittance, b.UvTransmittance, t),
            OzoneDobson: MixOpt(a.OzoneDobson, b.OzoneDobson, t),
            No2UgM3: Mix(a.No2UgM3, b.No2UgM3, t),
            So2UgM3: Mix(a.So2UgM3, b.So2UgM3, t),
            ColumnWaterVaporKgM2: MixOpt(a.ColumnWaterVaporKgM2, b.ColumnWaterVaporKgM2, t),
            BoundaryLayerHeightM: MixOpt(a.BoundaryLayerHeightM, b.BoundaryLayerHeightM, t),
            HorizonSunClearness: MixOpt(a.HorizonSunClearness, b.HorizonSunClearness, t),
            HorizonRidgeAngleDeg: Mix(a.HorizonRidgeAngleDeg, b.HorizonRidgeAngleDeg, t),
            GeomagneticKp: Mix(a.GeomagneticKp, b.GeomagneticKp, t),
            EclipseCoverage: Mix(a.EclipseCoverage, b.EclipseCoverage, t)
        );
    }

    internal static SkyConditions Average(IReadOnlyList<SkyConditions> all)
    {
        if (all.Count == 1)
            return all[0];

        var sum = new double[12];
        double smokeSum = 0,
            snowDepthSum = 0,
            no2Sum = 0,
            so2Sum = 0,
            ridgeSum = 0,
            kpSum = 0,
            eclipseSum = 0;

        static void Accumulate(double? v, ref double acc, ref int count)
        {
            if (v is { } val && double.IsFinite(val))
            {
                acc += val;
                count++;
            }
        }

        static double? MeanOpt(double acc, int count) => count > 0 ? acc / count : null;

        double visAcc = 0,
            pressAcc = 0,
            dewAcc = 0,
            tempAcc = 0,
            aodAcc = 0,
            dirAcc = 0,
            diffAcc = 0,
            swAcc = 0,
            uvAcc = 0,
            o3Acc = 0,
            tcwvAcc = 0,
            blhAcc = 0,
            hscAcc = 0;
        int visN = 0,
            pressN = 0,
            dewN = 0,
            tempN = 0,
            aodN = 0,
            dirN = 0,
            diffN = 0,
            swN = 0,
            uvN = 0,
            o3N = 0,
            tcwvN = 0,
            blhN = 0,
            hscN = 0;

        foreach (var c in all)
        {
            var values = c.ToArray();
            for (var i = 0; i < sum.Length; i++)
                sum[i] += values[i];

            smokeSum += c.Smoke;
            snowDepthSum += c.SnowDepthM;
            no2Sum += c.No2UgM3;
            so2Sum += c.So2UgM3;
            ridgeSum += c.HorizonRidgeAngleDeg;
            kpSum += c.GeomagneticKp;
            eclipseSum += c.EclipseCoverage;

            Accumulate(c.VisibilityKm, ref visAcc, ref visN);
            Accumulate(c.PressureHpa, ref pressAcc, ref pressN);
            Accumulate(c.DewPointC, ref dewAcc, ref dewN);
            Accumulate(c.TemperatureC, ref tempAcc, ref tempN);
            Accumulate(c.AerosolOpticalDepth550, ref aodAcc, ref aodN);
            Accumulate(c.DirectRadiationWm2, ref dirAcc, ref dirN);
            Accumulate(c.DiffuseRadiationWm2, ref diffAcc, ref diffN);
            Accumulate(c.ShortwaveRadiationWm2, ref swAcc, ref swN);
            Accumulate(c.UvTransmittance, ref uvAcc, ref uvN);
            Accumulate(c.OzoneDobson, ref o3Acc, ref o3N);
            Accumulate(c.ColumnWaterVaporKgM2, ref tcwvAcc, ref tcwvN);
            Accumulate(c.BoundaryLayerHeightM, ref blhAcc, ref blhN);
            Accumulate(c.HorizonSunClearness, ref hscAcc, ref hscN);
        }

        double n = all.Count;
        return new SkyConditions(
            LowClouds: sum[0] / n,
            MidClouds: sum[1] / n,
            HighClouds: sum[2] / n,
            Rain: sum[3] / n,
            Snow: sum[4] / n,
            Storm: sum[5] / n,
            Fog: sum[6] / n,
            Haze: sum[7] / n,
            Dust: sum[8] / n,
            Altitude: sum[9] / n,
            CloudThickness: sum[10] / n,
            Humidity: sum[11] / n,
            Smoke: smokeSum / n,
            VisibilityKm: MeanOpt(visAcc, visN),
            PressureHpa: MeanOpt(pressAcc, pressN),
            DewPointC: MeanOpt(dewAcc, dewN),
            TemperatureC: MeanOpt(tempAcc, tempN),
            SnowDepthM: snowDepthSum / n,
            AerosolOpticalDepth550: MeanOpt(aodAcc, aodN),
            DirectRadiationWm2: MeanOpt(dirAcc, dirN),
            DiffuseRadiationWm2: MeanOpt(diffAcc, diffN),
            ShortwaveRadiationWm2: MeanOpt(swAcc, swN),
            UvTransmittance: MeanOpt(uvAcc, uvN),
            OzoneDobson: MeanOpt(o3Acc, o3N),
            No2UgM3: no2Sum / n,
            So2UgM3: so2Sum / n,
            ColumnWaterVaporKgM2: MeanOpt(tcwvAcc, tcwvN),
            BoundaryLayerHeightM: MeanOpt(blhAcc, blhN),
            HorizonSunClearness: MeanOpt(hscAcc, hscN),
            HorizonRidgeAngleDeg: ridgeSum / n,
            GeomagneticKp: kpSum / n,
            EclipseCoverage: eclipseSum / n
        );
    }

    /// <summary>
    /// Gets how high up the user is (see <see cref="Altitude" />) from the elevation of the ground
    /// (in meters), or 0 if it's unknown.
    /// </summary>
    public static double GetAltitude(double? elevation) =>
        elevation is { } meters && double.IsFinite(meters) && meters is >= -500 and <= 9000
            ? Math.Clamp((meters - 500) / 3500, 0, 1)
            : 0;

    /// <summary>
    /// Gets the conditions from what the weather service reports for a time. Anything it doesn't
    /// report there is worked out from what it does report.
    /// </summary>
    public static SkyConditions FromReading(WeatherReading reading, double? sunElevation = null)
    {
        reading = reading.Sanitized();

        var code = reading.WeatherCode ?? -1;
        static double Clamp(double value) => Math.Clamp(value, 0, 1);

        var (codeClouds, codeRain, codeSnow, codeStorm, codeFog) = code switch
        {
            0 => (0.0, 0.0, 0.0, 0.0, 0.0),
            1 => (0.25, 0, 0, 0, 0),
            2 => (0.5, 0, 0, 0, 0),
            3 => (1, 0, 0, 0, 0),
            45 or 48 => (1, 0, 0, 0, 1),
            51 => (1, 0.1, 0, 0, 0),
            53 => (1, 0.2, 0, 0, 0),
            55 => (1, 0.3, 0, 0, 0),
            56 => (1, 0.15, 0, 0, 0),
            57 => (1, 0.3, 0, 0, 0),
            61 => (1, 0.3, 0, 0, 0),
            63 => (1, 0.6, 0, 0, 0),
            65 => (1, 1, 0, 0, 0),
            66 => (1, 0.4, 0, 0, 0),
            67 => (1, 0.9, 0, 0, 0),
            71 => (1, 0, 0.3, 0, 0),
            73 => (1, 0, 0.6, 0, 0),
            75 => (1, 0, 1, 0, 0),
            77 => (1, 0, 0.3, 0, 0),
            80 => (0.8, 0.3, 0, 0, 0),
            81 => (0.9, 0.6, 0, 0, 0),
            82 => (1, 1, 0, 0, 0),
            85 => (0.9, 0, 0.4, 0, 0),
            86 => (1, 0, 0.9, 0, 0),
            95 => (1, 0.6, 0, 0.7, 0),
            96 => (1, 0.8, 0, 1, 0),
            99 => (1, 0.8, 0, 1, 0),
            _ => (0, 0, 0, 0, 0),
        };

        var effectiveShortwave = reading.ShortwaveRadiationInstant ?? reading.ShortwaveRadiation;
        var effectiveDirect = reading.DirectRadiationInstant ?? reading.DirectRadiation;
        var effectiveDiffuse = reading.DiffuseRadiationInstant ?? reading.DiffuseRadiation;

        double low,
            mid,
            high;
        if (reading is { CloudCoverLow: { } l, CloudCoverMid: { } m, CloudCoverHigh: { } h })
            (low, mid, high) = (Clamp(l / 100), Clamp(m / 100), Clamp(h / 100));
        else if (reading.CloudCover is { } total)
            (low, mid, high) = (0, Clamp(total / 100), 0);
        else if (
            reading.CloudCoverLow is not null
            || reading.CloudCoverMid is not null
            || reading.CloudCoverHigh is not null
        )
            (low, mid, high) = (
                Clamp((reading.CloudCoverLow ?? 0) / 100),
                Clamp((reading.CloudCoverMid ?? 0) / 100),
                Clamp((reading.CloudCoverHigh ?? 0) / 100)
            );
        else if (
            effectiveShortwave is >= 50
            && effectiveDirect is { } direct
            && effectiveDiffuse is { } diffuse
            && direct + diffuse > 0
        )
            (low, mid, high) = (0, Clamp((diffuse / (direct + diffuse) - 0.25) / 0.65), 0);
        else
            (low, mid, high) = (0, codeClouds, 0);

        double rain;
        if (reading.RainPerHour is not null || reading.ShowersPerHour is not null)
        {
            var numericRain = Clamp(
                ((reading.RainPerHour ?? 0) + (reading.ShowersPerHour ?? 0)) / 4
            );
            rain = numericRain == 0 && codeRain > 0 ? Math.Min(codeRain, 0.15) : numericRain;
        }
        else
        {
            rain = codeRain;
        }

        double snow;
        if (reading.SnowfallPerHour is { } snowfall)
        {
            var numericSnow = Clamp(snowfall / 2);
            snow = numericSnow == 0 && codeSnow > 0 ? Math.Min(codeSnow, 0.15) : numericSnow;
        }
        else
        {
            snow = codeSnow;
        }

        var capeStorm =
            (rain > 0 || codeStorm > 0) && reading.Cape is { } cape
                ? Clamp((cape - 300) / 1700) * Math.Min(1, 0.4 + rain)
                : 0;
        var storm = Math.Max(
            codeStorm,
            Math.Max(Clamp((reading.LightningPotential ?? 0) / 5), capeStorm)
        );

        double fog;
        if (reading.Visibility is { } visibility)
        {
            var visFog = Clamp((5000 - visibility) / 4000);
            fog = visFog == 0 && codeFog > 0 ? 0.35 : visFog;
        }
        else
        {
            fog = codeFog;
        }

        var aodHaze = reading.AerosolOpticalDepth is { } depth ? Clamp((depth - 0.15) / 0.85) : 0;
        var pmHaze = reading.Pm25 is { } pm ? Clamp((pm - 20) / 130) : 0;
        var haze = Math.Max(aodHaze, pmHaze);

        var dust = reading.Dust is { } amount ? Clamp(amount / 500) : 0;
        var smoke =
            reading.Pm25 is { } pmSmoke && dust < 0.35
                ? Clamp((pmSmoke - 25) / 150) * (1 - dust)
                : 0;

        var humidity = reading.RelativeHumidity is { } rh ? Clamp((rh - 65) / 35) : 0;

        var precip = Math.Max(rain, snow);
        if (precip > 0)
            low = Math.Max(low, 0.85 * Math.Min(precip / 0.25, 1));
        if (storm > 0)
            low = Math.Max(low, storm);

        double? uvTransmittance = reading
            is { UvIndex: { } uv, UvIndexClearSky: { } uvClr and > 0.4 }
            ? Math.Clamp(uv / uvClr, 0.04, 1.0)
            : null;

        var deckCover = 1 - (1 - low) * (1 - mid);
        double cloudThickness;
        if (deckCover <= 0)
        {
            cloudThickness = 0;
        }
        else
        {
            var layerThickness = Clamp(0.55 * low + 0.35 * mid);
            if (sunElevation is { } elev and >= 6 && effectiveShortwave is { } sw)
            {
                var clearSky = 950 * Math.Pow(Math.Sin(elev * Math.PI / 180), 1.15);
                var attenuation = Clamp(1 - sw / Math.Max(clearSky, 50));
                var measured = Clamp((attenuation - 0.25) / 0.60) * deckCover;
                var weight = Clamp((elev - 6) / 8);
                cloudThickness = layerThickness + (measured - layerThickness) * weight;
            }
            else
            {
                cloudThickness = layerThickness;
            }

            if (uvTransmittance is { } uvRatio && sunElevation is >= 12)
            {
                var uvThick = Clamp((1.0 - uvRatio - 0.15) / 0.70) * deckCover;
                cloudThickness = Math.Max(cloudThickness, uvThick * 0.85);
            }
        }

        return new SkyConditions(
            LowClouds: low,
            MidClouds: mid,
            HighClouds: high,
            Rain: rain,
            Snow: snow,
            Storm: storm,
            Fog: fog,
            Haze: haze,
            Dust: dust,
            Altitude: 0,
            CloudThickness: cloudThickness,
            Humidity: humidity,
            Smoke: smoke,
            VisibilityKm: reading.Visibility / 1000.0,
            PressureHpa: reading.SurfacePressure,
            DewPointC: reading.DewPoint,
            TemperatureC: reading.Temperature,
            SnowDepthM: reading.SnowDepth ?? 0,
            AerosolOpticalDepth550: reading.AerosolOpticalDepth,
            DirectRadiationWm2: effectiveDirect,
            DiffuseRadiationWm2: effectiveDiffuse,
            ShortwaveRadiationWm2: effectiveShortwave,
            UvTransmittance: uvTransmittance,
            No2UgM3: reading.NitrogenDioxide ?? 0,
            So2UgM3: reading.SulphurDioxide ?? 0,
            ColumnWaterVaporKgM2: reading.TotalColumnWaterVapor,
            BoundaryLayerHeightM: reading.BoundaryLayerHeight
        );
    }
}

/// <summary>
/// What the weather looks like, in a word or two (e.g. to say what the sky shows).
/// </summary>
public enum SkyKind
{
    Clear,
    HighClouds,
    PartlyCloudy,
    MostlyCloudy,
    Overcast,
    Fog,
    Haze,
    Dust,
    LightRain,
    Rain,
    HeavyRain,
    Snow,
    HeavySnow,
    Thunderstorm,
}

/// <summary>
/// What the weather service reports for a time, each value null where it isn't available.
/// Rain, showers and snowfall are per hour.
/// </summary>
public readonly record struct WeatherReading(
    int? WeatherCode = null,
    double? CloudCover = null,
    double? CloudCoverLow = null,
    double? CloudCoverMid = null,
    double? CloudCoverHigh = null,
    double? RainPerHour = null,
    double? ShowersPerHour = null,
    double? SnowfallPerHour = null,
    double? Visibility = null,
    double? ShortwaveRadiation = null,
    double? DirectRadiation = null,
    double? DiffuseRadiation = null,
    double? LightningPotential = null,
    double? AerosolOpticalDepth = null,
    double? Dust = null,
    double? RelativeHumidity = null,
    double? Cape = null,
    double? Pm25 = null,
    double? SurfacePressure = null,
    double? DewPoint = null,
    double? Temperature = null,
    double? SnowDepth = null,
    double? TotalColumnWaterVapor = null,
    double? BoundaryLayerHeight = null,
    double? ShortwaveRadiationInstant = null,
    double? DirectRadiationInstant = null,
    double? DiffuseRadiationInstant = null,
    double? Ozone = null,
    double? NitrogenDioxide = null,
    double? SulphurDioxide = null,
    double? UvIndex = null,
    double? UvIndexClearSky = null
)
{
    public bool HasAny =>
        Sanitized() is var r
        && (
            r.WeatherCode is not null
            || r.CloudCover is not null
            || r.CloudCoverLow is not null
            || r.CloudCoverMid is not null
            || r.CloudCoverHigh is not null
            || r.RainPerHour is not null
            || r.ShowersPerHour is not null
            || r.SnowfallPerHour is not null
            || r.ShortwaveRadiation is not null
            || r.ShortwaveRadiationInstant is not null
            || r.Visibility is not null
            || r.AerosolOpticalDepth is not null
            || r.Dust is not null
            || r.Pm25 is not null
        );

    internal WeatherReading Sanitized()
    {
        static double? Range(double? value, double min, double max) =>
            value is { } v && double.IsFinite(v) && v >= min && v <= max ? v : null;

        return new WeatherReading(
            WeatherCode is >= 0 and <= 99 ? WeatherCode : null,
            Range(CloudCover, 0, 100),
            Range(CloudCoverLow, 0, 100),
            Range(CloudCoverMid, 0, 100),
            Range(CloudCoverHigh, 0, 100),
            Range(RainPerHour, 0, 500),
            Range(ShowersPerHour, 0, 500),
            Range(SnowfallPerHour, 0, 200),
            Range(Visibility, 0, 1_000_000),
            Range(ShortwaveRadiation, 0, 1500),
            Range(DirectRadiation, 0, 1500),
            Range(DiffuseRadiation, 0, 1500),
            Range(LightningPotential, 0, 10_000),
            Range(AerosolOpticalDepth, 0, 20),
            Range(Dust, 0, 100_000),
            Range(RelativeHumidity, 0, 100),
            Range(Cape, 0, 10_000),
            Range(Pm25, 0, 5_000),
            Range(SurfacePressure, 400, 1100),
            Range(DewPoint, -100, 60),
            Range(Temperature, -100, 70),
            Range(SnowDepth, 0, 20),
            Range(TotalColumnWaterVapor, 0, 150),
            Range(BoundaryLayerHeight, 20, 8000),
            Range(ShortwaveRadiationInstant, 0, 1500),
            Range(DirectRadiationInstant, 0, 1500),
            Range(DiffuseRadiationInstant, 0, 1500),
            Range(Ozone, 0, 2000),
            Range(NitrogenDioxide, 0, 2000),
            Range(SulphurDioxide, 0, 2000),
            Range(UvIndex, 0, 30),
            Range(UvIndexClearSky, 0, 30)
        );
    }
}

/// <summary>
/// A weather forecast from Open-Meteo for the next few hours, in 15-minute slots,
/// including instantaneous radiation, water vapor, boundary layer height, air quality,
/// and 110 km cardinal horizon clearness.
/// </summary>
public sealed class WeatherForecast
{
    public static readonly TimeSpan SlotDuration = TimeSpan.FromMinutes(15);

    private const int SlotCount = 24;
    private const int HourCount = 7;

    private static readonly TimeSpan SmoothingBefore = TimeSpan.FromMinutes(15);
    private static readonly TimeSpan SmoothingAfter = TimeSpan.FromMinutes(45);
    private static readonly TimeSpan SmoothingInterval = TimeSpan.FromMinutes(5);

    private const string WeatherVariables =
        "weather_code,cloud_cover,cloud_cover_low,cloud_cover_mid,cloud_cover_high,rain,showers,"
        + "snowfall,visibility,shortwave_radiation,direct_radiation,diffuse_radiation,"
        + "shortwave_radiation_instant,direct_radiation_instant,diffuse_radiation_instant,"
        + "lightning_potential,temperature_2m,relative_humidity_2m,dew_point_2m,surface_pressure,"
        + "snow_depth,cape,boundary_layer_height,total_column_integrated_water_vapour";

    private const string CurrentWeatherVariables =
        "weather_code,cloud_cover,cloud_cover_low,cloud_cover_mid,cloud_cover_high,"
        + "rain,showers,snowfall,temperature_2m,relative_humidity_2m,dew_point_2m,surface_pressure";

    private const string StandardHourlyWeatherVariables =
        "weather_code,cloud_cover,cloud_cover_low,cloud_cover_mid,cloud_cover_high,rain,showers,"
        + "snowfall,visibility,shortwave_radiation,direct_radiation,diffuse_radiation,"
        + "lightning_potential,temperature_2m,relative_humidity_2m,cape";

    private const string FallbackWeatherVariables =
        "weather_code,cloud_cover,rain,snowfall,temperature_2m";

    private const string AirVariables =
        "aerosol_optical_depth,dust,pm2_5,ozone,nitrogen_dioxide,sulphur_dioxide,uv_index,uv_index_clear_sky";

    private const string StandardAirVariables = "aerosol_optical_depth,dust,pm2_5,nitrogen_dioxide";

    private const string FallbackAirVariables = "aerosol_optical_depth,dust";

    public readonly record struct HorizonRingSlot(
        DateTimeOffset Start,
        double NorthBlock,
        double EastBlock,
        double SouthBlock,
        double WestBlock
    );

    public WeatherForecast(
        IReadOnlyList<(DateTimeOffset Start, SkyConditions Conditions)> slots,
        double altitude = 0,
        IReadOnlyList<(DateTimeOffset Start, double Temperature)>? temperatures = null,
        IReadOnlyList<HorizonRingSlot>? horizonRing = null
    )
    {
        Slots = slots.OrderBy(s => s.Start).ToArray();
        Altitude = altitude;
        Temperatures = (temperatures ?? []).OrderBy(t => t.Start).ToArray();
        HorizonRing = (horizonRing ?? []).OrderBy(h => h.Start).ToArray();
    }

    public double Altitude { get; }
    public IReadOnlyList<(DateTimeOffset Start, SkyConditions Conditions)> Slots { get; }
    public IReadOnlyList<(DateTimeOffset Start, double Temperature)> Temperatures { get; }
    public IReadOnlyList<HorizonRingSlot> HorizonRing { get; }

    public double? GetTemperatureAt(DateTimeOffset instant)
    {
        if (
            Temperatures.Count == 0
            || instant < Temperatures[0].Start
            || instant >= Temperatures[^1].Start + SlotDuration
        )
            return null;

        for (var i = Temperatures.Count - 1; i >= 0; i--)
        {
            var (start, temperature) = Temperatures[i];
            if (instant < start)
                continue;

            if (i == Temperatures.Count - 1)
                return temperature;

            var (nextStart, next) = Temperatures[i + 1];

            if (nextStart - start > SlotDuration)
                return instant < start + SlotDuration ? temperature : null;

            return temperature + (next - temperature) * ((instant - start) / (nextStart - start));
        }

        return null;
    }

    public double? GetHorizonClearnessAt(DateTimeOffset instant, double azimuthDeg)
    {
        if (HorizonRing.Count == 0)
            return null;

        HorizonRingSlot? before = null;
        HorizonRingSlot? after = null;
        for (var i = 0; i < HorizonRing.Count; i++)
        {
            var h = HorizonRing[i];
            if (h.Start <= instant)
                before = h;
            if (h.Start >= instant)
            {
                after = h;
                break;
            }
        }

        HorizonRingSlot resolved;
        if (before is { } b && after is { } a)
        {
            if ((a.Start - b.Start).Duration() > TimeSpan.FromHours(2))
            {
                resolved = (instant - b.Start).Duration() <= (a.Start - instant).Duration() ? b : a;
            }
            else if (a.Start == b.Start)
            {
                resolved = b;
            }
            else
            {
                var frac = Math.Clamp((instant - b.Start) / (a.Start - b.Start), 0, 1);
                resolved = new HorizonRingSlot(
                    instant,
                    b.NorthBlock + (a.NorthBlock - b.NorthBlock) * frac,
                    b.EastBlock + (a.EastBlock - b.EastBlock) * frac,
                    b.SouthBlock + (a.SouthBlock - b.SouthBlock) * frac,
                    b.WestBlock + (a.WestBlock - b.WestBlock) * frac
                );
            }
        }
        else if (before is { } bOnly && (instant - bOnly.Start).Duration() <= TimeSpan.FromHours(2))
        {
            resolved = bOnly;
        }
        else if (after is { } aOnly && (aOnly.Start - instant).Duration() <= TimeSpan.FromHours(2))
        {
            resolved = aOnly;
        }
        else
        {
            return null;
        }

        var az = (azimuthDeg % 360.0 + 360.0) % 360.0;
        var block = az switch
        {
            < 90.0 => resolved.NorthBlock
                + (resolved.EastBlock - resolved.NorthBlock) * (az / 90.0),
            < 180.0 => resolved.EastBlock
                + (resolved.SouthBlock - resolved.EastBlock) * ((az - 90.0) / 90.0),
            < 270.0 => resolved.SouthBlock
                + (resolved.WestBlock - resolved.SouthBlock) * ((az - 180.0) / 90.0),
            _ => resolved.WestBlock
                + (resolved.NorthBlock - resolved.WestBlock) * ((az - 270.0) / 90.0),
        };
        return Math.Clamp(1.0 - block, 0.0, 1.0);
    }

    private bool Covers(DateTimeOffset instant) =>
        Slots.Count > 0 && instant >= Slots[0].Start && instant < Slots[^1].Start + SlotDuration;

    private SkyConditions GetInterpolatedAt(DateTimeOffset instant)
    {
        for (var i = Slots.Count - 1; i >= 0; i--)
        {
            var (start, conditions) = Slots[i];
            if (instant < start)
                continue;

            if (i == Slots.Count - 1)
                return conditions;

            var (nextStart, next) = Slots[i + 1];
            var amount = (instant - start) / (nextStart - start);

            return SkyConditions.Lerp(conditions, next, Math.Clamp(amount, 0, 1));
        }

        return Slots[0].Conditions;
    }

    public SkyConditions? GetAt(DateTimeOffset instant)
    {
        if (!Covers(instant))
            return null;

        var samples = new List<SkyConditions>();
        for (
            var sample = instant - SmoothingBefore;
            sample <= instant + SmoothingAfter;
            sample += SmoothingInterval
        )
        {
            if (Covers(sample))
                samples.Add(GetInterpolatedAt(sample));
        }

        return SkyConditions.Average(samples);
    }

    public bool IsUnsettled(DateTimeOffset from) =>
        Slots.Any(s =>
            s.Start + SlotDuration > from
            && (s.Conditions.Rain > 0 || s.Conditions.Snow > 0 || s.Conditions.Storm > 0)
        );

    public SkyConditions? GetAt(DateTimeOffset instant, TimeSpan fadeAfterEnd)
    {
        if (GetAt(instant) is { } conditions)
            return conditions;

        if (Slots.Count == 0 || instant < Slots[0].Start)
            return null;

        var end = Slots[^1].Start + SlotDuration;
        var sinceEnd = instant - end;
        if (sinceEnd >= fadeAfterEnd || GetAt(end - TimeSpan.FromTicks(1)) is not { } last)
            return null;

        return SkyConditions.Lerp(last, SkyConditions.Clear, sinceEnd / fadeAfterEnd);
    }

    public string Write(string source, DateTimeOffset fetchedAt)
    {
        using var stream = new System.IO.MemoryStream();
        using (var writer = new Utf8JsonWriter(stream))
        {
            writer.WriteStartObject();
            writer.WriteNumber("version", 1);
            writer.WriteString("source", source);
            writer.WriteNumber("fetched", fetchedAt.ToUnixTimeSeconds());
            writer.WriteNumber("altitude", Altitude);
            writer.WriteStartArray("slots");
            foreach (var (start, conditions) in Slots)
            {
                writer.WriteStartArray();
                writer.WriteNumberValue(start.ToUnixTimeSeconds());
                foreach (var value in conditions.ToArray())
                    writer.WriteNumberValue(Math.Round(value, 4));
                writer.WriteEndArray();
            }
            writer.WriteEndArray();

            writer.WriteStartArray("temperatures");
            foreach (var (start, temperature) in Temperatures)
            {
                writer.WriteStartArray();
                writer.WriteNumberValue(start.ToUnixTimeSeconds());
                writer.WriteNumberValue(Math.Round(temperature, 2));
                writer.WriteEndArray();
            }
            writer.WriteEndArray();

            if (Slots.Any(s => s.Conditions.HasExtendedValues))
            {
                writer.WriteStartArray("extras");
                foreach (var (_, c) in Slots)
                {
                    if (!c.HasExtendedValues)
                    {
                        writer.WriteNullValue();
                        continue;
                    }

                    writer.WriteStartArray();
                    static void WriteOpt(Utf8JsonWriter w, double? v, int decimals = 3)
                    {
                        if (v is { } val && double.IsFinite(val))
                            w.WriteNumberValue(Math.Round(val, decimals));
                        else
                            w.WriteNullValue();
                    }

                    writer.WriteNumberValue(Math.Round(c.Smoke, 4));
                    WriteOpt(writer, c.VisibilityKm, 2);
                    WriteOpt(writer, c.PressureHpa, 1);
                    WriteOpt(writer, c.DewPointC, 1);
                    WriteOpt(writer, c.TemperatureC, 1);
                    writer.WriteNumberValue(Math.Round(c.SnowDepthM, 3));
                    WriteOpt(writer, c.AerosolOpticalDepth550, 3);
                    WriteOpt(writer, c.DirectRadiationWm2, 1);
                    WriteOpt(writer, c.DiffuseRadiationWm2, 1);
                    WriteOpt(writer, c.ShortwaveRadiationWm2, 1);
                    WriteOpt(writer, c.UvTransmittance, 3);
                    WriteOpt(writer, c.OzoneDobson, 1);
                    writer.WriteNumberValue(Math.Round(c.No2UgM3, 2));
                    writer.WriteNumberValue(Math.Round(c.So2UgM3, 2));
                    WriteOpt(writer, c.ColumnWaterVaporKgM2, 2);
                    WriteOpt(writer, c.BoundaryLayerHeightM, 0);
                    WriteOpt(writer, c.HorizonSunClearness, 3);
                    writer.WriteNumberValue(Math.Round(c.HorizonRidgeAngleDeg, 2));
                    writer.WriteNumberValue(Math.Round(c.GeomagneticKp, 2));
                    writer.WriteNumberValue(Math.Round(c.EclipseCoverage, 3));
                    writer.WriteEndArray();
                }
                writer.WriteEndArray();
            }

            if (HorizonRing.Count > 0)
            {
                writer.WriteStartArray("horizonRing");
                foreach (var r in HorizonRing)
                {
                    writer.WriteStartArray();
                    writer.WriteNumberValue(r.Start.ToUnixTimeSeconds());
                    writer.WriteNumberValue(Math.Round(r.NorthBlock, 3));
                    writer.WriteNumberValue(Math.Round(r.EastBlock, 3));
                    writer.WriteNumberValue(Math.Round(r.SouthBlock, 3));
                    writer.WriteNumberValue(Math.Round(r.WestBlock, 3));
                    writer.WriteEndArray();
                }
                writer.WriteEndArray();
            }

            writer.WriteEndObject();
        }

        return System.Text.Encoding.UTF8.GetString(stream.ToArray());
    }

    public static (WeatherForecast Forecast, string Source, DateTimeOffset FetchedAt)? TryRead(
        string json
    )
    {
        try
        {
            using var document = JsonDocument.Parse(json);
            var root = document.RootElement;
            if (
                root.ValueKind != JsonValueKind.Object
                || !root.TryGetProperty("version", out var version)
                || version.ValueKind != JsonValueKind.Number
                || version.GetInt32() != 1
                || root.GetProperty("source").GetString() is not { Length: > 0 } source
            )
                return null;

            var fetchedAt = DateTimeOffset.FromUnixTimeSeconds(
                root.GetProperty("fetched").GetInt64()
            );
            var altitude = root.GetProperty("altitude").GetDouble();

            var extrasList = new List<JsonElement[]?>();
            if (
                root.TryGetProperty("extras", out var extrasEl)
                && extrasEl.ValueKind == JsonValueKind.Array
            )
            {
                foreach (var item in extrasEl.EnumerateArray())
                {
                    extrasList.Add(
                        item.ValueKind == JsonValueKind.Array
                            ? item.EnumerateArray().ToArray()
                            : null
                    );
                }
            }

            static double? ReadOpt(JsonElement[] arr, int idx) =>
                idx < arr.Length
                && arr[idx].ValueKind == JsonValueKind.Number
                && arr[idx].TryGetDouble(out var v)
                && double.IsFinite(v)
                    ? v
                    : null;

            var slots = new List<(DateTimeOffset, SkyConditions)>();
            var slotIndex = 0;
            foreach (var slot in root.GetProperty("slots").EnumerateArray())
            {
                var values = slot.EnumerateArray().ToArray();
                if (values.Length is not (11 or 13))
                    return null;

                var parts = values.Skip(1).Select(v => v.GetDouble()).ToArray();
                if (parts.Any(v => !double.IsFinite(v) || v < 0 || v > 1))
                    return null;

                var conditions = SkyConditions.FromArray(parts);
                if (slotIndex < extrasList.Count && extrasList[slotIndex] is { Length: >= 20 } ex)
                {
                    conditions = conditions with
                    {
                        Smoke = ReadOpt(ex, 0) ?? 0,
                        VisibilityKm = ReadOpt(ex, 1),
                        PressureHpa = ReadOpt(ex, 2),
                        DewPointC = ReadOpt(ex, 3),
                        TemperatureC = ReadOpt(ex, 4),
                        SnowDepthM = ReadOpt(ex, 5) ?? 0,
                        AerosolOpticalDepth550 = ReadOpt(ex, 6),
                        DirectRadiationWm2 = ReadOpt(ex, 7),
                        DiffuseRadiationWm2 = ReadOpt(ex, 8),
                        ShortwaveRadiationWm2 = ReadOpt(ex, 9),
                        UvTransmittance = ReadOpt(ex, 10),
                        OzoneDobson = ReadOpt(ex, 11),
                        No2UgM3 = ReadOpt(ex, 12) ?? 0,
                        So2UgM3 = ReadOpt(ex, 13) ?? 0,
                        ColumnWaterVaporKgM2 = ReadOpt(ex, 14),
                        BoundaryLayerHeightM = ReadOpt(ex, 15),
                        HorizonSunClearness = ReadOpt(ex, 16),
                        HorizonRidgeAngleDeg = ReadOpt(ex, 17) ?? 0,
                        GeomagneticKp = ReadOpt(ex, 18) ?? 0,
                        EclipseCoverage = ReadOpt(ex, 19) ?? 0,
                    };
                }

                slots.Add((DateTimeOffset.FromUnixTimeSeconds(values[0].GetInt64()), conditions));
                slotIndex++;
            }

            var temperatures = new List<(DateTimeOffset, double)>();
            if (root.TryGetProperty("temperatures", out var temperatureSlots))
            {
                foreach (var slot in temperatureSlots.EnumerateArray())
                {
                    var values = slot.EnumerateArray().ToArray();
                    if (values.Length != 2 || !IsTemperature(values[1].GetDouble()))
                        return null;

                    temperatures.Add(
                        (
                            DateTimeOffset.FromUnixTimeSeconds(values[0].GetInt64()),
                            values[1].GetDouble()
                        )
                    );
                }
            }

            var ring = new List<HorizonRingSlot>();
            if (
                root.TryGetProperty("horizonRing", out var ringEl)
                && ringEl.ValueKind == JsonValueKind.Array
            )
            {
                foreach (var item in ringEl.EnumerateArray())
                {
                    var values = item.EnumerateArray().ToArray();
                    if (values.Length == 5)
                    {
                        ring.Add(
                            new HorizonRingSlot(
                                DateTimeOffset.FromUnixTimeSeconds(values[0].GetInt64()),
                                values[1].GetDouble(),
                                values[2].GetDouble(),
                                values[3].GetDouble(),
                                values[4].GetDouble()
                            )
                        );
                    }
                }
            }

            return double.IsFinite(altitude) && altitude is >= 0 and <= 1
                ? (new WeatherForecast(slots, altitude, temperatures, ring), source, fetchedAt)
                : null;
        }
        catch (Exception ex)
            when (ex
                    is JsonException
                        or InvalidOperationException
                        or KeyNotFoundException
                        or FormatException
                        or ArgumentException
            )
        {
            return null;
        }
    }

    private sealed class Series
    {
        private readonly long[] _times;
        private readonly JsonElement _data;

        private Series(long[] times, JsonElement data) => (_times, _data) = (times, data);

        public IReadOnlyList<long> Times => _times;

        public static Series? TryCreate(JsonElement? json, string name) =>
            json is { ValueKind: JsonValueKind.Object } root
            && root.TryGetProperty(name, out var data)
            && data.TryGetProperty("time", out var times)
            && times.ValueKind == JsonValueKind.Array
            && times
                .EnumerateArray()
                .All(t => t.ValueKind == JsonValueKind.Number && t.TryGetInt64(out _))
            && times.EnumerateArray().Select(t => t.GetInt64()).ToArray() is var values
            && values.Length > 0
            && values.Zip(values.Skip(1)).All(p => p.First < p.Second)
                ? new Series(values, data)
                : null;

        private double? GetAt(string name, int index) =>
            _data.TryGetProperty(name, out var values)
            && values.ValueKind == JsonValueKind.Array
            && index < values.GetArrayLength()
            && values[index].ValueKind == JsonValueKind.Number
            && values[index].TryGetDouble(out var value)
            && double.IsFinite(value)
                ? value
                : null;

        public double? Get(string name, long time, bool interpolate = true)
        {
            var next = Array.FindIndex(_times, t => t >= time);
            if (next < 0)
                return _times.Length > 0 && time - _times[^1] <= 3600
                    ? GetAt(name, _times.Length - 1)
                    : null;

            if (_times[next] == time || next == 0)
                return _times[next] - time <= 3600 ? GetAt(name, next) : null;

            var (before, after) = (GetAt(name, next - 1), GetAt(name, next));
            if (before is { } b && after is { } a)
            {
                if (!interpolate)
                    return time - _times[next - 1] <= _times[next] - time ? b : a;

                var amount = (double)(time - _times[next - 1]) / (_times[next] - _times[next - 1]);
                return b + (a - b) * amount;
            }

            return before ?? after;
        }
    }

    public static WeatherForecast Parse(
        JsonElement? weather,
        JsonElement? airQuality = null,
        JsonElement? horizonRing = null
    )
    {
        var quarterly = Series.TryCreate(weather, "minutely_15");
        var hourly = Series.TryCreate(weather, "hourly");
        var air = Series.TryCreate(airQuality, "hourly");

        static long[] Quarters(Series series) =>
            series
                .Times.SelectMany(t => Enumerable.Range(0, 4).Select(q => t + q * 900L))
                .ToArray();

        var times =
            quarterly is not null ? quarterly.Times.ToArray()
            : hourly is not null ? Quarters(hourly)
            : air is not null ? Quarters(air)
            : [];

        double? Get(string name, long time, bool isAmount = false, bool interpolate = true) =>
            quarterly?.Get(name, time, interpolate) is { } value
                ? (isAmount ? value * 4 : value)
                : hourly?.Get(name, time, interpolate);

        // Extract optional current= snapshot to ground the nearest 15-min slot in real-time obs
        long? currentTime = null;
        JsonElement? currentObj = null;
        if (
            weather is { ValueKind: JsonValueKind.Object } wCur
            && wCur.TryGetProperty("current", out var cur)
            && cur.ValueKind == JsonValueKind.Object
            && cur.TryGetProperty("time", out var curTimeEl)
        )
        {
            if (curTimeEl.ValueKind == JsonValueKind.Number && curTimeEl.TryGetInt64(out var ct))
            {
                currentTime = ct;
                currentObj = cur;
            }
            else if (
                curTimeEl.ValueKind == JsonValueKind.String
                && DateTimeOffset.TryParse(
                    curTimeEl.GetString(),
                    CultureInfo.InvariantCulture,
                    DateTimeStyles.AssumeUniversal | DateTimeStyles.AdjustToUniversal,
                    out var dto
                )
            )
            {
                currentTime = dto.ToUnixTimeSeconds();
                currentObj = cur;
            }
        }

        double? GetCurDouble(string prop) =>
            currentObj is { } curEl
            && curEl.TryGetProperty(prop, out var p)
            && p.ValueKind == JsonValueKind.Number
            && p.TryGetDouble(out var v)
            && double.IsFinite(v)
                ? v
                : null;

        int? GetCurInt(string prop) =>
            currentObj is { } curEl
            && curEl.TryGetProperty(prop, out var p)
            && p.ValueKind == JsonValueKind.Number
            && p.TryGetInt32(out var v)
                ? v
                : null;

        var altitude = SkyConditions.GetAltitude(
            weather is { ValueKind: JsonValueKind.Object } w
            && w.TryGetProperty("elevation", out var elevation)
            && elevation.ValueKind == JsonValueKind.Number
                ? elevation.GetDouble()
                : null
        );

        GeoLocation? location =
            weather is { ValueKind: JsonValueKind.Object } wLoc
            && wLoc.TryGetProperty("latitude", out var latEl)
            && latEl.ValueKind == JsonValueKind.Number
            && latEl.TryGetDouble(out var lat)
            && wLoc.TryGetProperty("longitude", out var lonEl)
            && lonEl.ValueKind == JsonValueKind.Number
            && lonEl.TryGetDouble(out var lon)
            && new GeoLocation(lat, lon) is { IsValid: true } validLocation
                ? validLocation
                : null;

        var ringSlots = ParseHorizonRingSlots(horizonRing);
        var slots = new List<(DateTimeOffset, SkyConditions)>();
        var temperatures = new List<(DateTimeOffset, double)>();

        foreach (var time in times)
        {
            // (the live reading goes to the 15-minute slot nearest to it only)
            var nearCurrent = currentTime is { } ct && Math.Abs(time - ct) <= 450;

            var temperature =
                (nearCurrent ? GetCurDouble("temperature_2m") : null)
                ?? Get("temperature_2m", time);
            if (temperature is { } tempVal && IsTemperature(tempVal))
                temperatures.Add((DateTimeOffset.FromUnixTimeSeconds(time), tempVal));

            var cloudTotal =
                (nearCurrent ? GetCurDouble("cloud_cover") : null) ?? Get("cloud_cover", time);
            var cloudLow =
                (nearCurrent ? GetCurDouble("cloud_cover_low") : null)
                ?? Get("cloud_cover_low", time);
            var cloudMid =
                (nearCurrent ? GetCurDouble("cloud_cover_mid") : null)
                ?? Get("cloud_cover_mid", time);
            var cloudHigh =
                (nearCurrent ? GetCurDouble("cloud_cover_high") : null)
                ?? Get("cloud_cover_high", time);

            if (
                quarterly?.Get("cloud_cover", time) is >= 0 and <= 100 and var qTotal
                && quarterly?.Get("cloud_cover_low", time) is null
                && cloudLow is >= 0 and <= 100 and var rawLow
                && cloudMid is >= 0 and <= 100 and var rawMid
                && cloudHigh is >= 0 and <= 100 and var rawHigh
            )
            {
                var total = Math.Clamp(qTotal / 100, 0, 1);
                var l = Math.Clamp(rawLow / 100, 0, 1);
                var m = Math.Clamp(rawMid / 100, 0, 1);
                var h = Math.Clamp(rawHigh / 100, 0, 1);
                var layerCover = 1 - (1 - l) * (1 - m) * (1 - h);

                if (Math.Abs(total - layerCover) > 0.15)
                {
                    if (total <= 0)
                    {
                        (cloudLow, cloudMid, cloudHigh) = (0, 0, 0);
                    }
                    else if (layerCover <= 0)
                    {
                        (cloudLow, cloudMid, cloudHigh) = (0, total * 100, 0);
                    }
                    else
                    {
                        var open =
                            Math.Max(1 - l, 1e-4) * Math.Max(1 - m, 1e-4) * Math.Max(1 - h, 1e-4);
                        var power = Math.Log(Math.Max(1 - total, 1e-4)) / Math.Log(open);
                        cloudLow = (1 - Math.Pow(Math.Max(1 - l, 1e-4), power)) * 100;
                        cloudMid = (1 - Math.Pow(Math.Max(1 - m, 1e-4), power)) * 100;
                        cloudHigh = (1 - Math.Pow(Math.Max(1 - h, 1e-4), power)) * 100;
                    }
                }
            }

            var weatherCode =
                (nearCurrent ? GetCurInt("weather_code") : null)
                ?? (
                    Get("weather_code", time, interpolate: false) is { } code
                        ? (int)Math.Round(code)
                        : null
                );

            var reading = new WeatherReading(
                WeatherCode: weatherCode,
                CloudCover: cloudTotal,
                CloudCoverLow: cloudLow,
                CloudCoverMid: cloudMid,
                CloudCoverHigh: cloudHigh,
                RainPerHour: (nearCurrent ? GetCurDouble("rain") * 4.0 : null)
                    ?? Get("rain", time, isAmount: true),
                ShowersPerHour: (nearCurrent ? GetCurDouble("showers") * 4.0 : null)
                    ?? Get("showers", time, isAmount: true),
                SnowfallPerHour: (nearCurrent ? GetCurDouble("snowfall") * 4.0 : null)
                    ?? Get("snowfall", time, isAmount: true),
                Visibility: Get("visibility", time),
                ShortwaveRadiation: Get("shortwave_radiation", time),
                DirectRadiation: Get("direct_radiation", time),
                DiffuseRadiation: Get("diffuse_radiation", time),
                LightningPotential: Get("lightning_potential", time),
                AerosolOpticalDepth: air?.Get("aerosol_optical_depth", time),
                Dust: air?.Get("dust", time),
                RelativeHumidity: (nearCurrent ? GetCurDouble("relative_humidity_2m") : null)
                    ?? Get("relative_humidity_2m", time),
                Cape: Get("cape", time),
                Pm25: air?.Get("pm2_5", time),
                SurfacePressure: (nearCurrent ? GetCurDouble("surface_pressure") : null)
                    ?? Get("surface_pressure", time),
                DewPoint: (nearCurrent ? GetCurDouble("dew_point_2m") : null)
                    ?? Get("dew_point_2m", time),
                Temperature: temperature,
                SnowDepth: Get("snow_depth", time),
                TotalColumnWaterVapor: Get("total_column_integrated_water_vapour", time),
                BoundaryLayerHeight: Get("boundary_layer_height", time),
                ShortwaveRadiationInstant: Get("shortwave_radiation_instant", time),
                DirectRadiationInstant: Get("direct_radiation_instant", time),
                DiffuseRadiationInstant: Get("diffuse_radiation_instant", time),
                Ozone: air?.Get("ozone", time),
                NitrogenDioxide: air?.Get("nitrogen_dioxide", time),
                SulphurDioxide: air?.Get("sulphur_dioxide", time),
                UvIndex: air?.Get("uv_index", time),
                UvIndexClearSky: air?.Get("uv_index_clear_sky", time)
            );

            if (!reading.HasAny)
                continue;

            var instant = DateTimeOffset.FromUnixTimeSeconds(time);
            double? sunElevation = location is { } loc
                ? DynamicWallpaper.GetSunElevation(loc, instant)
                : null;

            double? ozoneDobson =
                location is { } locOz && reading.Ozone is { } surfOz
                    ? EstimateOzoneDobson(locOz.Latitude, instant.DayOfYear, surfOz)
                    : null;

            var conditions = SkyConditions.FromReading(reading, sunElevation) with
            {
                Altitude = altitude,
                OzoneDobson = ozoneDobson,
            };

            slots.Add((instant, conditions));
        }

        return new WeatherForecast(slots, altitude, temperatures, ringSlots);
    }

    private static List<HorizonRingSlot> ParseHorizonRingSlots(JsonElement? doc)
    {
        var result = new List<HorizonRingSlot>();
        if (doc is not { ValueKind: JsonValueKind.Array } arr || arr.GetArrayLength() < 4)
            return result;

        var dirs = new List<Series?>(4);
        foreach (var item in arr.EnumerateArray())
        {
            if (dirs.Count >= 4)
                break;

            dirs.Add(Series.TryCreate(item, "hourly"));
        }

        if (dirs.Count < 4 || dirs[0] is not { } northSeries)
            return result;

        static double BlockAt(Series? series, long t, double fallback)
        {
            if (series is null)
                return fallback;

            var total = (series.Get("cloud_cover", t) ?? 0) / 100.0;
            var low = series.Get("cloud_cover_low", t) is { } l
                ? Math.Clamp(l / 100.0, 0, 1)
                : total * 0.7;
            var mid = series.Get("cloud_cover_mid", t) is { } m
                ? Math.Clamp(m / 100.0, 0, 1)
                : total * 0.4;
            return Math.Clamp(Math.Max(low * 0.90 + mid * 0.45, total * 0.65), 0.0, 1.0);
        }

        foreach (var t in northSeries.Times)
        {
            var n = BlockAt(northSeries, t, 0.0);
            result.Add(
                new HorizonRingSlot(
                    DateTimeOffset.FromUnixTimeSeconds(t),
                    n,
                    BlockAt(dirs[1], t, n),
                    BlockAt(dirs[2], t, n),
                    BlockAt(dirs[3], t, n)
                )
            );
        }

        return result;
    }

    private static double EstimateOzoneDobson(
        double latitude,
        int dayOfYear,
        double surfaceOzoneUgM3
    )
    {
        var absLat = Math.Abs(latitude);
        var baseDu = 260.0 + 75.0 * Math.Pow(Math.Sin(absLat * Math.PI / 180.0), 1.3);
        var springPeakDay = latitude >= 0 ? 85.0 : 270.0;
        var seasonal =
            32.0 * Math.Cos((dayOfYear - springPeakDay) * 2.0 * Math.PI / 365.25) * (absLat / 90.0);
        var aqAdjust =
            surfaceOzoneUgM3 > 0 ? Math.Clamp((surfaceOzoneUgM3 - 55.0) * 0.12, -8.0, 18.0) : 0.0;
        return Math.Clamp(baseDu + seasonal + aqAdjust, 180.0, 500.0);
    }

    private static bool IsTemperature(double value) =>
        double.IsFinite(value) && value is >= -100 and <= 70;

    private static string GetLocationQuery(GeoLocation location)
    {
        static string Format(double value)
        {
            var rounded = Math.Round(value, 1, MidpointRounding.AwayFromZero) + 0.0;
            return rounded.ToString("0.0", CultureInfo.InvariantCulture);
        }

        return $"latitude={Format(location.Latitude)}&longitude={Format(location.Longitude)}";
    }

    public static string GetUrl(GeoLocation location) =>
        "https://api.open-meteo.com/v1/forecast?"
        + GetLocationQuery(location)
        + $"&current={CurrentWeatherVariables}"
        + $"&minutely_15={WeatherVariables}&forecast_minutely_15={SlotCount}&past_minutely_15=1"
        + $"&hourly={WeatherVariables}&forecast_hours={HourCount}&past_hours=1"
        + "&timeformat=unixtime";

    public static string GetFallbackUrl(GeoLocation location) =>
        "https://api.open-meteo.com/v1/forecast?"
        + GetLocationQuery(location)
        + $"&hourly={FallbackWeatherVariables}&forecast_hours={HourCount}"
        + "&timeformat=unixtime";

    public static IReadOnlyList<string> GetWeatherUrls(GeoLocation location) =>
        [
            GetUrl(location),
            "https://api.open-meteo.com/v1/forecast?"
                + GetLocationQuery(location)
                + $"&hourly={WeatherVariables}&forecast_hours={HourCount}&past_hours=1&timeformat=unixtime",
            "https://api.open-meteo.com/v1/forecast?"
                + GetLocationQuery(location)
                + $"&hourly={StandardHourlyWeatherVariables}&forecast_hours={HourCount}&past_hours=1&timeformat=unixtime",
            GetFallbackUrl(location),
        ];

    public static string GetAirQualityUrl(GeoLocation location) =>
        "https://air-quality-api.open-meteo.com/v1/air-quality?"
        + GetLocationQuery(location)
        + $"&hourly={AirVariables}&forecast_hours={HourCount}&past_hours=1"
        + "&timeformat=unixtime";

    public static string GetAirQualityFallbackUrl(GeoLocation location) =>
        "https://air-quality-api.open-meteo.com/v1/air-quality?"
        + GetLocationQuery(location)
        + $"&hourly={FallbackAirVariables}&forecast_hours={HourCount}"
        + "&timeformat=unixtime";

    public static IReadOnlyList<string> GetAirQualityUrls(GeoLocation location) =>
        [
            GetAirQualityUrl(location),
            "https://air-quality-api.open-meteo.com/v1/air-quality?"
                + GetLocationQuery(location)
                + $"&hourly={StandardAirVariables}&forecast_hours={HourCount}&past_hours=1&timeformat=unixtime",
            GetAirQualityFallbackUrl(location),
        ];

    public static string GetHorizonRingUrl(GeoLocation location)
    {
        var roundedCenter = new GeoLocation(
            Math.Round(location.Latitude, 1, MidpointRounding.AwayFromZero),
            Math.Round(location.Longitude, 1, MidpointRounding.AwayFromZero)
        );
        var n = Astronomy.ComputeHorizonOffsetLatLon(roundedCenter, 0.0, 110.0);
        var e = Astronomy.ComputeHorizonOffsetLatLon(roundedCenter, 90.0, 110.0);
        var s = Astronomy.ComputeHorizonOffsetLatLon(roundedCenter, 180.0, 110.0);
        var w = Astronomy.ComputeHorizonOffsetLatLon(roundedCenter, 270.0, 110.0);

        return string.Create(
            CultureInfo.InvariantCulture,
            $"https://api.open-meteo.com/v1/forecast?latitude={n.Latitude:0.0},{e.Latitude:0.0},{s.Latitude:0.0},{w.Latitude:0.0}&longitude={n.Longitude:0.0},{e.Longitude:0.0},{s.Longitude:0.0},{w.Longitude:0.0}&hourly=cloud_cover,cloud_cover_low,cloud_cover_mid&forecast_hours={HourCount}&past_hours=1&timeformat=unixtime"
        );
    }
}
