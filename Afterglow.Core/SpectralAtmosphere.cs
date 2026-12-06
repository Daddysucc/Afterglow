using System;

namespace Afterglow.Core;

/// <summary>
/// 19-band physical spectral radiative transfer sky model (380-740 nm) using a 16-shell
/// curved-Earth spherical atmosphere integrator with a tasteful Hunt-effect perceptual finish
/// gated to preserve neutral overcast, rain, storm, fog, and snow accuracy.
/// </summary>
public static class SpectralAtmosphere
{
    private const double DegToRad = Math.PI / 180.0;
    private const double EarthRadiusKm = 6371.0;
    private const double AtmosphereTopKm = 80.0;
    private const double RayleighScaleKm = 8.4;
    private const double WaterVaporScaleKm = 2.2;
    private const double OzonePeakKm = 22.5;
    private const double OzoneWidthKm = 6.0;
    private const double OzoneNormFactor = 0.09403; // 1 / integral_0^80 exp(-((h-22.5)/6)^2) dh
    private const int ShellCount = 16;

    // 19 wavelength bands in nanometers: 380 .. 740 (20 nm spacing)
    private static readonly double[] WavelengthsNm =
    [
        380,
        400,
        420,
        440,
        460,
        480,
        500,
        520,
        540,
        560,
        580,
        600,
        620,
        640,
        660,
        680,
        700,
        720,
        740,
    ];

    // Normalized TOA extraterrestrial solar spectrum (ASTM G173)
    private static readonly double[] SolarSpectrum =
    [
        0.56,
        0.80,
        0.92,
        1.00,
        1.08,
        1.10,
        1.06,
        1.02,
        1.00,
        0.98,
        0.96,
        0.94,
        0.90,
        0.87,
        0.84,
        0.80,
        0.76,
        0.72,
        0.68,
    ];

    // Lunar regolith spectral reflectance (warmer red-sloped solar reflection)
    private static readonly double[] LunarReflectance =
    [
        0.74,
        0.78,
        0.82,
        0.86,
        0.90,
        0.94,
        0.97,
        1.00,
        1.02,
        1.04,
        1.06,
        1.08,
        1.10,
        1.12,
        1.14,
        1.15,
        1.16,
        1.17,
        1.18,
    ];

    // CIE 1931 2-deg color matching functions (380..740 nm step 20 nm)
    private static readonly double[] CieX =
    [
        0.0014,
        0.0143,
        0.1344,
        0.3483,
        0.2908,
        0.0956,
        0.0049,
        0.0633,
        0.2904,
        0.5945,
        0.9163,
        1.0622,
        0.8544,
        0.4479,
        0.1649,
        0.0468,
        0.0114,
        0.0029,
        0.0007,
    ];

    private static readonly double[] CieY =
    [
        0.0000,
        0.0004,
        0.0040,
        0.0230,
        0.0600,
        0.1390,
        0.3230,
        0.7100,
        0.9540,
        0.9950,
        0.8700,
        0.6310,
        0.3810,
        0.1750,
        0.0610,
        0.0170,
        0.0041,
        0.0010,
        0.0002,
    ];

    private static readonly double[] CieZ =
    [
        0.0065,
        0.0679,
        0.6456,
        1.7471,
        1.6692,
        0.8130,
        0.2720,
        0.0782,
        0.0203,
        0.0039,
        0.0017,
        0.0008,
        0.0002,
        0.0000,
        0.0000,
        0.0000,
        0.0000,
        0.0000,
        0.0000,
    ];

    // CIE 1951 Scotopic V'(lambda) peaking at 507 nm (Purkinje night-vision shift)
    private static readonly double[] ScotopicVPrime =
    [
        0.0006,
        0.0093,
        0.0966,
        0.3281,
        0.5670,
        0.7930,
        0.9820,
        0.9350,
        0.6500,
        0.3288,
        0.1212,
        0.0332,
        0.0074,
        0.0015,
        0.0003,
        0.0001,
        0.0000,
        0.0000,
        0.0000,
    ];

    // Stratospheric Ozone (O3) Chappuis absorption optical depth at 300 DU, 1 airmass
    private static readonly double[] OzoneTau300Du =
    [
        0.000,
        0.000,
        0.000,
        0.001,
        0.003,
        0.007,
        0.012,
        0.019,
        0.029,
        0.039,
        0.046,
        0.049,
        0.041,
        0.030,
        0.019,
        0.011,
        0.007,
        0.004,
        0.002,
    ];

    // O2-O2 dimer collision-induced bands (477, 577, 630 nm) at 1013 hPa, 1 airmass
    private static readonly double[] O2DimerTau =
    [
        0.000,
        0.000,
        0.000,
        0.001,
        0.002,
        0.006,
        0.002,
        0.000,
        0.001,
        0.003,
        0.007,
        0.002,
        0.004,
        0.003,
        0.001,
        0.000,
        0.000,
        0.000,
        0.000,
    ];

    // Water vapor weak visible absorption bands (590, 650, 720 nm)
    private static readonly double[] WaterVaporTau =
    [
        0.000,
        0.000,
        0.000,
        0.000,
        0.000,
        0.000,
        0.000,
        0.000,
        0.001,
        0.002,
        0.005,
        0.007,
        0.004,
        0.010,
        0.014,
        0.009,
        0.018,
        0.042,
        0.030,
    ];

    // Nitrogen dioxide (NO2) visible cross-section (blue-absorbing brown/rusty cast)
    private static readonly double[] No2TauPer50Ug =
    [
        0.055,
        0.062,
        0.058,
        0.048,
        0.036,
        0.025,
        0.016,
        0.009,
        0.005,
        0.002,
        0.001,
        0.000,
        0.000,
        0.000,
        0.000,
        0.000,
        0.000,
        0.000,
        0.000,
    ];

    // 6 vertical view elevation angles matching Shader stops [0.00, 0.22, 0.45, 0.68, 0.86, 1.00]
    private static readonly double[] StopViewElevationsDeg = [72.0, 42.0, 22.0, 10.0, 3.8, 0.6];

    private static readonly double[] RayleighTauBase = BuildRayleighTau();
    private static readonly (double XScale, double YScale, double ZScale) SolarD65Scale =
        ComputeSolarD65Scale();

    private static (double XScale, double YScale, double ZScale) ComputeSolarD65Scale()
    {
        double wx = 0,
            wy = 0,
            wz = 0;
        for (var b = 0; b < WavelengthsNm.Length; b++)
        {
            wx += SolarSpectrum[b] * CieX[b];
            wy += SolarSpectrum[b] * CieY[b];
            wz += SolarSpectrum[b] * CieZ[b];
        }

        // Adapt neutral solar irradiance to D65 white point while preserving Y magnitude
        return (0.95047 * wy / wx, 1.0, 1.08883 * wy / wz);
    }

    private static double[] BuildRayleighTau()
    {
        var tau = new double[WavelengthsNm.Length];
        for (var i = 0; i < WavelengthsNm.Length; i++)
        {
            var um = WavelengthsNm[i] / 1000.0;
            var u2 = 1.0 / (um * um);
            // Hansen & Travis (1974) sea-level Rayleigh optical depth
            tau[i] = 0.008569 * u2 * u2 * (1.0 + 0.0113 * u2 + 0.00013 * u2 * u2);
        }

        return tau;
    }

    public static SkyGradient ComputeGradient(
        SolarPosition solar,
        LunarPosition lunar,
        SkyConditions conditions,
        GeoLocation location,
        DateTimeOffset instant,
        bool includeMoonlight = true,
        bool alignHorizonWithSunAzimuth = true,
        bool includeLightPollution = false,
        bool simulateHumanNightVision = true,
        bool includeAurora = true,
        double? viewAzimuthDeg = null
    )
    {
        var sunElev = double.IsFinite(solar.Elevation) ? solar.Elevation : 15.0;
        var effectiveViewAz = viewAzimuthDeg ?? solar.Azimuth;
        var deltaAzRad = (effectiveViewAz - solar.Azimuth) * DegToRad;

        var lowClouds = Clamp01(conditions.LowClouds);
        var midClouds = Clamp01(conditions.MidClouds);
        var highClouds = Clamp01(conditions.HighClouds);
        var rain = Clamp01(conditions.Rain);
        var snow = Clamp01(conditions.Snow);
        var storm = Clamp01(conditions.Storm);
        var fog = Clamp01(conditions.Fog);
        var haze = Clamp01(conditions.Haze);
        var dust = Clamp01(conditions.Dust);
        var alt = Clamp01(conditions.Altitude);
        var cloudThickness = Clamp01(conditions.CloudThickness);
        var humidity = Clamp01(conditions.Humidity);
        var smoke = Clamp01(conditions.Smoke);

        var obsAltKm = alt * 4.0;
        var rObs = EarthRadiusKm + obsAltKm;
        var rTop = EarthRadiusKm + AtmosphereTopKm;

        var pressureHpa =
            conditions.PressureHpa is { } p && double.IsFinite(p)
                ? Math.Clamp(p, 400.0, 1080.0)
                : 1013.25 * Math.Exp(-obsAltKm / 8.4345);
        var pressureScale = pressureHpa / 1013.25;

        var ozoneDu =
            conditions.OzoneDobson is { } o3 && double.IsFinite(o3)
                ? Math.Clamp(o3, 100.0, 600.0)
                : EstimateOzoneDobson(
                    location.IsValid ? location.Latitude : 45.0,
                    instant.DayOfYear
                );
        var ozoneScale = ozoneDu / 300.0;

        var tempC =
            conditions.TemperatureC is { } tp && double.IsFinite(tp)
                ? Math.Clamp(tp, -80.0, 60.0)
                : 15.0;
        var h2oScale =
            conditions.ColumnWaterVaporKgM2 is { } tcwv && double.IsFinite(tcwv) && tcwv >= 0.0
                ? Math.Clamp(tcwv / 25.0, 0.05, 3.0)
                : Math.Clamp(
                    humidity * (0.65 + 0.35 * Math.Clamp((tempC + 10.0) / 35.0, 0.0, 1.4)),
                    0.0,
                    1.5
                );

        var no2Ug = double.IsFinite(conditions.No2UgM3)
            ? Math.Clamp(conditions.No2UgM3, 0.0, 250.0)
            : 0.0;
        var no2Scale = Math.Clamp(no2Ug / 50.0, 0.0, 3.0);
        var blhM =
            conditions.BoundaryLayerHeightM is { } blh && double.IsFinite(blh)
                ? Math.Clamp(blh, 100.0, 5000.0)
                : 1400.0;
        var aerosolScaleKm = Math.Clamp(blhM / 1000.0, 0.45, 3.2);

        // Biogenic terpene/isoprene forest blue haze when warm, low dust, clean NO2
        var biogenicFactor =
            Math.Clamp((tempC - 12.0) / 16.0, 0.0, 1.0)
            * Math.Clamp(1.0 - no2Scale * 0.4, 0.0, 1.0)
            * Math.Clamp(1.0 - dust * 1.5, 0.0, 1.0)
            * Math.Clamp(haze * 0.4 + 0.15, 0.0, 0.45);

        // Total tropospheric 550 nm aerosol optical depth (prefers direct CAMS AOD when present)
        var baseAod550 = 0.015 * Math.Exp(-alt * 1.3);
        var bioAod550 = biogenicFactor * 0.14;
        var so2Ug = double.IsFinite(conditions.So2UgM3)
            ? Math.Clamp(conditions.So2UgM3, 0.0, 300.0)
            : 0.0;
        var rawSo2Aod550 = Math.Clamp((so2Ug - 1.0) / 85.0, 0.0, 0.55);

        double directRatio;
        if (
            conditions.DirectRadiationWm2 is { } dirW
            && conditions.DiffuseRadiationWm2 is { } diffW
            && double.IsFinite(dirW)
            && double.IsFinite(diffW)
            && dirW + diffW > 15.0
        )
        {
            directRatio = Math.Clamp(dirW / (dirW + diffW), 0.02, 0.96);
        }
        else
        {
            var covEst = 1.0 - (1.0 - lowClouds) * (1.0 - midClouds) * (1.0 - highClouds);
            directRatio = Math.Clamp(1.0 - covEst * 0.75 - haze * 0.20, 0.05, 0.92);
        }

        double hazeAod550,
            dustAod550,
            smokeAod550,
            so2Aod550;
        if (
            conditions.AerosolOpticalDepth550 is { } rawAod
            && double.IsFinite(rawAod)
            && rawAod >= 0.0
        )
        {
            var measuredAod = Math.Clamp(rawAod, 0.015, 3.0);
            var wD = dust * 0.95;
            var wS = smoke * 1.25;
            var wSulfate = rawSo2Aod550;
            var wH = Math.Max(0.025, haze * 0.35 + bioAod550 + baseAod550);
            var sumRaw = wD + wS + wSulfate + wH;
            var aodScale = sumRaw > 1e-4 ? measuredAod / sumRaw : 1.0;

            dustAod550 = wD * aodScale;
            smokeAod550 = wS * aodScale;
            so2Aod550 = wSulfate * aodScale;
            hazeAod550 = wH * aodScale;
        }
        else
        {
            hazeAod550 =
                baseAod550
                + haze * 0.42
                + Math.Max(0.0, 0.72 - directRatio - lowClouds * 0.65) * 0.22;
            dustAod550 = dust * 0.95;
            smokeAod550 = smoke * 1.25;
            so2Aod550 = rawSo2Aod550;
        }

        var cloudTotal = Math.Clamp(
            Math.Max(
                lowClouds * 0.72 + midClouds * 0.48 + highClouds * 0.22,
                cloudThickness * 0.85
            ),
            0.0,
            1.0
        );
        var rawDeck = Math.Clamp(
            Math.Max(lowClouds * 0.80 + midClouds * 0.48, cloudThickness * 0.88),
            0.0,
            1.0
        );
        var overcastDeck = SmoothStep(0.10, 0.92, rawDeck);
        var rainAtten = Math.Clamp(1.0 - rain * 0.56 - storm * 0.46, 0.16, 1.0);
        var snowDepthM = double.IsFinite(conditions.SnowDepthM)
            ? Math.Clamp(conditions.SnowDepthM, 0.0, 10.0)
            : 0.0;
        var groundAlbedo = Math.Clamp(
            0.14 + Math.Clamp(snowDepthM * 3.5, 0.0, 0.68) + snow * 0.35,
            0.14,
            0.84
        );

        var daylight = Math.Clamp((sunElev + 8.0) / 20.0, 0.0, 1.0);
        var twilight = Math.Clamp(1.0 - Math.Abs(sunElev) / 9.5, 0.0, 1.0);

        var hasHorizonRing =
            conditions.HorizonSunClearness is { } hsc && double.IsFinite(hsc) && hsc >= 0.0;
        var horizClear =
            conditions.HorizonSunClearness is { } hscVal && double.IsFinite(hscVal) && hscVal >= 0.0
                ? Math.Clamp(hscVal, 0.0, 1.0)
                : 1.0;

        var eclipse = Clamp01(conditions.EclipseCoverage);
        var limbWarm = Math.Max(
            0.22 * Math.Exp(-Math.Pow((sunElev - 0.1) / 1.1, 2.0)),
            eclipse > 0.6 ? (eclipse - 0.6) * 0.6 : 0.0
        );

        var effectiveKp =
            double.IsFinite(conditions.GeomagneticKp) && conditions.GeomagneticKp > 0.0
                ? Math.Clamp(conditions.GeomagneticKp, 0.0, 9.0)
                : 1.5;
        var gmLatAbs = location.IsValid
            ? Math.Abs(Astronomy.ComputeGeomagneticLatitude(location))
            : 50.0;
        var ovalBoundary = 67.0 - 2.3 * effectiveKp;
        var auroraGeoWeight = includeAurora
            ? SmoothStep(ovalBoundary - 6.0, ovalBoundary + 4.0, gmLatAbs)
                * Math.Clamp((effectiveKp - 1.5) / 6.0, 0.0, 1.0)
                * SmoothStep(-6.0, -13.0, sunElev)
                * (1.0 - cloudTotal * 0.85)
            : 0.0;

        // City light bounced off clouds: how much reaches the cloud base and comes back down.
        // - Low stratus reflect strongly and close to the city; mid-level decks are thinner and
        //   higher, and cirrus are thin ice that reflects little. The lowest layer is the one lit.
        // - Fog or mist near the ground scatters the light on its way up and on its way back down,
        //   so it's dimmed twice across the fog layer (extinction 3.912 / visibility, per
        //   Koschmieder). Fog is taken from the reported visibility, or from how foggy it's said
        //   to be when no visibility is known; the layer is the forecast's boundary layer. Only what
        //   dims it past 10 km (where mist begins) counts, as clear air is part of the baseline.
        // - Falling snow lowers visibility but makes city skies glow brighter, so it doesn't count
        //   as fog here.
        var lowLit = lowClouds;
        var midLit = (1.0 - lowClouds) * midClouds;
        var highLit = (1.0 - lowClouds) * (1.0 - midClouds) * highClouds;
        var litClouds = lowLit + midLit + highLit;
        var urbanCloudHeightFactor =
            litClouds > 0.01 ? (lowLit + midLit * 0.6 + highLit * 0.25) / litClouds : 1.0;

        var fogVisibilityKm =
            fog > 0.02 ? 0.2 * Math.Pow(50.0, 1.0 - fog) : double.PositiveInfinity;
        var groundVisibilityKm = Math.Min(
            conditions.VisibilityKm is > 0.0 and var visibilityKm
                ? visibilityKm
                : double.PositiveInfinity,
            fogVisibilityKm
        );
        var fogLayerKm = Math.Clamp(conditions.BoundaryLayerHeightM ?? 200.0, 50.0, 500.0) / 1000.0;
        var fogTransmission = double.IsFinite(groundVisibilityKm)
            ? Math.Exp(
                -2.0 * 3.912 * fogLayerKm * Math.Max(0.0, 1.0 / groundVisibilityKm - 1.0 / 10.0)
            )
            : 1.0;
        fogTransmission += (1.0 - fogTransmission) * Clamp01(snow * 3.0);

        var urbanCloudFogDamping = urbanCloudHeightFactor * fogTransmission;

        var lightPollution =
            includeLightPollution && location.IsValid
                ? LightPollutionCatalog.CombineWithNo2(
                    LightPollutionCatalog.EstimateBaseline(location, alt * 4000.0),
                    no2Ug,
                    no2Ug > 0.0
                )
                : 0.0;

        // The city light one can see through fog or mist: distant cities fade, nearby lights stay.
        // It's what lights the fog itself; distant cities' glow higher up is dimmed through the
        // fog layer like the light bounced off clouds.
        var lightPollutionSeen =
            includeLightPollution && location.IsValid && double.IsFinite(groundVisibilityKm)
                ? Math.Min(
                    lightPollution,
                    LightPollutionCatalog.CombineWithNo2(
                        LightPollutionCatalog.EstimateBaseline(
                            location,
                            alt * 4000.0,
                            groundVisibilityKm,
                            fogLayerKm
                        ),
                        no2Ug,
                        no2Ug > 0.0
                    )
                )
                : lightPollution;

        var streetlightMask = SmoothStep(2.0, -4.0, sunElev);
        var sunDirectScale = 1.0 - eclipse * 0.994;
        var twilightDecay =
            sunElev >= 0.0 ? 1.0 : Math.Exp(-Math.Pow(Math.Max(0.0, -sunElev) / 4.7, 1.50));
        var cloudSolarIllum =
            sunElev >= 0.0 ? 0.22 + 0.78 * SmoothSolarCurve(sunElev) : 0.22 * twilightDecay;
        var shadowTwilightScale =
            sunElev >= 0.0 ? 1.0 : Math.Exp(-Math.Pow(Math.Max(0.0, -sunElev) / 5.4, 1.35));

        var mKastenZero = 1.0 / (0.50572 * Math.Pow(6.07995, -1.6364));
        var mSunHorizon = mKastenZero / (1.0 + mKastenZero / 34.0);
        var stratShift = SmoothStep(16.0, -2.0, sunElev);
        var ozoneSunWeight = 1.0 + 0.55 * SmoothStep(8.0, -2.0, sunElev);
        var no2SunWeight = 0.35 + 0.25 * stratShift;
        var lowSunWindow = Math.Exp(-Math.Pow((sunElev - 0.5) / 5.2, 2.0));
        var alpenglowEnv = SmoothStep(-8.5, -2.5, sunElev) * SmoothStep(10.0, 3.5, sunElev);
        var hailWeight = SmoothStep(0.35, 0.75, storm) * SmoothStep(0.55, 0.80, cloudThickness);
        var so2TwilightWeight = SmoothStep(0.04, 0.16, rawSo2Aod550) * twilight;

        var ridgeAngleDeg = double.IsFinite(conditions.HorizonRidgeAngleDeg)
            ? Math.Clamp(conditions.HorizonRidgeAngleDeg, 0.0, 20.0)
            : 0.0;
        var ridgeShadowKm =
            ridgeAngleDeg > 0.1 ? Math.Max(0.0, (ridgeAngleDeg + 0.4 - sunElev) * 1.45) : 0.0;
        var bulkRidgeScale =
            ridgeAngleDeg > 0.1
                ? 0.45 + 0.55 * SmoothStep(ridgeAngleDeg - 3.5, ridgeAngleDeg + 0.6, sunElev)
                : 1.0;

        var sunRad = sunElev * DegToRad;
        var sunX = Math.Cos(sunRad);
        var sunZ = Math.Sin(sunRad);

        Span<double> dViewR = stackalloc double[ShellCount];
        Span<double> dViewAer = stackalloc double[ShellCount];
        Span<double> dViewO3 = stackalloc double[ShellCount];
        Span<double> dViewH2o = stackalloc double[ShellCount];
        Span<double> dViewNo2 = stackalloc double[ShellCount];

        Span<double> cSunR = stackalloc double[ShellCount];
        Span<double> cSunAer = stackalloc double[ShellCount];
        Span<double> cSunO3 = stackalloc double[ShellCount];
        Span<double> cSunNo2 = stackalloc double[ShellCount];
        Span<double> shellShadow = stackalloc double[ShellCount];

        var no2ScaleKm = Math.Min(aerosolScaleKm, 1.2);
        var bands = WavelengthsNm.Length;
        Span<double> stopLin = stackalloc double[6 * 3];
        var avgSceneLum = 0.0;

        for (var s = 0; s < 6; s++)
        {
            var viewElev = StopViewElevationsDeg[s];
            var viewRad = viewElev * DegToRad;
            var horizonMix = s / 5.0;

            var cosV = Math.Cos(viewRad);
            var sinV = Math.Sin(viewRad);
            var vx = cosV * Math.Cos(deltaAzRad);
            var vy = cosV * Math.Sin(deltaAzRad);
            var vz = sinV;

            var cosTheta = Math.Clamp(vx * sunX + vz * sunZ, -1.0, 1.0);
            var phaseR = 0.75 * (1.0 + cosTheta * cosTheta);

            var mieG = 0.56 + 0.14 * humidity;
            var mieDenom = Math.Pow(Math.Max(0.05, 1.0 + mieG * mieG - 2.0 * mieG * cosTheta), 1.5);
            var phaseMieRaw = (1.0 - mieG * mieG) / mieDenom;
            var phaseMieSmooth = 0.28 + 0.24 * Math.Min(phaseMieRaw, 4.5);

            var distTop = RaySphereExitDist(rObs, vz, rTop);
            double accViewR = 0;

            for (var k = 0; k < ShellCount; k++)
            {
                var s0 = distTop * Math.Pow(k / (double)ShellCount, 1.85);
                var s1 = distTop * Math.Pow((k + 1) / (double)ShellCount, 1.85);
                var ds = s1 - s0;
                var sMid = 0.5 * (s0 + s1);

                var px = vx * sMid;
                var py = vy * sMid;
                var pz = rObs + vz * sMid;
                var r = Math.Sqrt(px * px + py * py + pz * pz);
                var h = Math.Max(0.0, r - EarthRadiusKm);

                dViewR[k] = Math.Exp(-h / RayleighScaleKm) / RayleighScaleKm * ds;
                dViewAer[k] = Math.Exp(-h / aerosolScaleKm) / aerosolScaleKm * ds;
                dViewO3[k] =
                    OzoneNormFactor
                    * Math.Exp(-Math.Pow((h - OzonePeakKm) / OzoneWidthKm, 2.0))
                    * ds;
                dViewH2o[k] = Math.Exp(-h / WaterVaporScaleKm) / WaterVaporScaleKm * ds;
                dViewNo2[k] = Math.Exp(-h / no2ScaleKm) / no2ScaleKm * ds;
                accViewR += dViewR[k];

                var muSunLocal = Math.Clamp((px * sunX + pz * sunZ) / r, -1.0, 1.0);
                var hMin =
                    muSunLocal >= 0.0
                        ? h
                        : r * Math.Sqrt(Math.Max(0.0, 1.0 - muSunLocal * muSunLocal))
                            - EarthRadiusKm;

                var earthShadow = SmoothStep(-6.0, 2.5, hMin);
                var ridgeMask =
                    ridgeShadowKm > 0.05
                        ? 0.22
                            + 0.78
                                * SmoothStep(
                                    Math.Max(0.0, ridgeShadowKm - 0.8),
                                    ridgeShadowKm + 0.8,
                                    h
                                )
                        : 1.0;

                shellShadow[k] = earthShadow * ridgeMask;

                cSunR[k] = SphericalSunColumn(h, muSunLocal, RayleighScaleKm, 32.0);
                cSunAer[k] = SphericalSunColumn(h, muSunLocal, aerosolScaleKm, 28.0);
                cSunO3[k] = OzoneSunColumn(h, muSunLocal);
                cSunNo2[k] = SphericalSunColumn(h, muSunLocal, no2ScaleKm, 24.0);
            }

            double mSunBulk;
            if (sunElev >= 0.0)
            {
                var mKasten =
                    1.0
                    / (
                        Math.Sin(sunElev * DegToRad)
                        + 0.50572 * Math.Pow(sunElev + 6.07995, -1.6364)
                    );
                mSunBulk = mKasten / (1.0 + mKasten / 34.0);
            }
            else
            {
                mSunBulk = mSunHorizon + -sunElev * (2.2 + (1.0 - horizonMix) * 1.2);
            }

            double x = 0,
                y = 0,
                z = 0,
                scotopicY = 0;

            for (var b = 0; b < bands; b++)
            {
                var lambda = WavelengthsNm[b];
                var um = lambda / 1000.0;

                var tauR = RayleighTauBase[b] * pressureScale;
                var tauO3 = OzoneTau300Du[b] * ozoneScale;
                var tauO2 = O2DimerTau[b] * pressureScale * pressureScale;
                var tauH2o = WaterVaporTau[b] * h2oScale;
                var tauNo2 = No2TauPer50Ug[b] * no2Scale;

                var aodHaze = hazeAod550 * Math.Pow(um / 0.55, -1.2);
                var aodDust = dustAod550 * Math.Pow(um / 0.55, -0.15);
                var aodSmoke = smokeAod550 * Math.Pow(um / 0.55, -1.9);
                var aodSo2 = so2Aod550 * Math.Pow(um / 0.55, -1.75);
                var aodBio = bioAod550 * Math.Pow(um / 0.55, -2.1);

                var tauAerosolTotal = aodHaze + aodDust + aodSmoke + aodSo2 + aodBio;

                var wDust = 0.36 + 0.56 * Math.Clamp((lambda - 410.0) / 230.0, 0.0, 1.0);
                var wSmoke = 0.22 + 0.68 * Math.Clamp((lambda - 410.0) / 220.0, 0.0, 1.0);
                const double wHaze = 0.90;
                const double wSo2 = 0.95;
                const double wBio = 0.94;

                var aerosolScatterBase =
                    aodHaze * wHaze
                    + aodDust * wDust * 1.15
                    + aodSmoke * wSmoke
                    + aodSo2 * wSo2
                    + aodBio * wBio;

                var sunSpec = SolarSpectrum[b] * (1.0 + limbWarm * ((lambda - 550.0) / 190.0));

                var sphericalScatter = 0.0;
                double accStartR = 0,
                    accStartAer = 0,
                    accStartO3 = 0,
                    accStartH2o = 0,
                    accStartNo2 = 0;
                for (var k = 0; k < ShellCount; k++)
                {
                    var dTauViewK =
                        dViewR[k] * (tauR + tauO2 * 0.4)
                        + dViewAer[k] * tauAerosolTotal
                        + dViewO3[k] * tauO3
                        + dViewH2o[k] * tauH2o * (0.55 + 0.45 * horizonMix)
                        + dViewNo2[k] * tauNo2;

                    var tauViewStartK =
                        accStartR * (tauR + tauO2 * 0.4)
                        + accStartAer * tauAerosolTotal
                        + accStartO3 * tauO3
                        + accStartH2o * tauH2o * (0.55 + 0.45 * horizonMix)
                        + accStartNo2 * tauNo2;

                    accStartR += dViewR[k];
                    accStartAer += dViewAer[k];
                    accStartO3 += dViewO3[k];
                    accStartH2o += dViewH2o[k];
                    accStartNo2 += dViewNo2[k];

                    var binFactor =
                        dTauViewK > 1e-4
                            ? (1.0 - Math.Exp(-Math.Min(12.0, dTauViewK))) / dTauViewK
                            : 1.0 - 0.5 * dTauViewK;

                    var tauSunK =
                        cSunR[k] * tauR * 0.85
                        + cSunAer[k] * tauAerosolTotal * 0.65
                        + cSunO3[k] * tauO3 * ozoneSunWeight
                        + cSunNo2[k] * tauNo2 * no2SunWeight;

                    var directSunK = Math.Exp(-Math.Min(12.0, tauSunK)) * shellShadow[k];
                    var shadowAmbientK =
                        (1.0 - shellShadow[k])
                        * (0.16 + 0.05 * (1.0 - horizonMix))
                        * shadowTwilightScale
                        * Math.Exp(-tauO3 * (12.0 + 6.0 * (1.0 - horizonMix)) - tauR * 0.55);
                    var transViewK = Math.Exp(-Math.Min(12.0, tauViewStartK)) * binFactor;

                    var shellScatterCoeff =
                        dViewR[k] * tauR * phaseR
                        + dViewAer[k] * aerosolScatterBase * phaseMieSmooth;

                    sphericalScatter +=
                        sunSpec * (directSunK + shadowAmbientK) * transViewK * shellScatterCoeff;
                }

                var sunAzWeight = 0.42 + 0.58 * Math.Clamp(cosTheta * 0.5 + 0.5, 0.0, 1.0);
                var antiSunWeight = Math.Clamp((-cosTheta - 0.25) / 0.75, 0.0, 1.0);

                var lowSunTrans = Math.Exp(
                    -Math.Min(
                        8.0,
                        tauR * 0.46 * mSunBulk
                            + tauO3 * 0.75 * mSunBulk
                            + tauAerosolTotal * 0.35 * mSunBulk
                            + tauNo2 * 0.55 * mSunBulk
                    )
                );
                var lowSunForward =
                    lowSunWindow
                    * Math.Pow(horizonMix, 1.75)
                    * 0.90
                    * lowSunTrans
                    * sunSpec
                    * sunAzWeight
                    * (0.28 + 0.72 * horizClear)
                    * bulkRidgeScale;

                var beltBand = Math.Exp(-Math.Pow((horizonMix - 0.72) / 0.14, 2.0));
                var beltOfVenus =
                    antiSunWeight
                    * twilight
                    * beltBand
                    * Math.Exp(-Math.Min(7.0, tauR * 0.30 * mSunBulk + tauO3 * 1.15 * mSunBulk))
                    * sunSpec
                    * 0.42
                    * (0.35 + 0.65 * horizClear);

                var sulfateTwilight =
                    so2TwilightWeight > 1e-4
                        ? so2TwilightWeight
                            * Math.Pow(horizonMix, 1.35)
                            * (0.30 + 0.70 * Math.Clamp((lambda - 540.0) / 140.0, 0.0, 1.0))
                            * 0.28
                            * sunSpec
                        : 0.0;

                var aerosolAbsorb = Math.Exp(
                    -(aodDust * (1.0 - wDust) + aodSmoke * (1.0 - wSmoke)) * 2.2
                );
                var earthShadowHorizonCut =
                    1.0 - antiSunWeight * twilight * SmoothStep(0.75, 1.0, horizonMix) * 0.52;
                var multiScatter =
                    0.058
                    * sunSpec
                    * Math.Pow(horizonMix, 1.7)
                    * Math.Exp(-Math.Max(0.0, -sunElev) * 0.25)
                    * (1.0 - tauO3 * 1.4)
                    * aerosolAbsorb
                    * (0.68 + 0.32 * sunAzWeight)
                    * earthShadowHorizonCut;

                var dayRadiance =
                    (
                        sphericalScatter * 0.66 * bulkRidgeScale
                        + multiScatter
                        + lowSunForward
                        + beltOfVenus
                        + sulfateTwilight
                    )
                    * twilightDecay
                    * sunDirectScale;

                if (eclipse > 0.01)
                {
                    var eclipseRing =
                        Math.Pow(horizonMix, 2.2)
                        * (0.15 + 0.85 * Math.Clamp((lambda - 460.0) / 220.0, 0.0, 1.0));
                    dayRadiance +=
                        (
                            tauR * (1.0 - 0.15 * horizonMix) * 0.024 * SolarSpectrum[b]
                            + eclipseRing * 0.080
                        ) * eclipse;
                }

                var moonRadiance = 0.0;
                if (includeMoonlight && lunar.Elevation > 0.0)
                {
                    var moonSin = Math.Sin(Math.Clamp(lunar.Elevation, 0.0, 90.0) * DegToRad);
                    var moonWeight =
                        Math.Pow(Math.Clamp(lunar.Illumination, 0.0, 1.0), 1.6)
                        * moonSin
                        * (1.0 - cloudTotal * 0.70);
                    var moonOptical =
                        (1.0 - Math.Exp(-Math.Min(8.0, (tauR + tauAerosolTotal) * accViewR * 0.55)))
                        / Math.Max(0.02, tauR + tauAerosolTotal);
                    moonRadiance =
                        SolarSpectrum[b]
                        * LunarReflectance[b]
                        * (tauR * 0.85 + aerosolScatterBase * 0.4)
                        * moonOptical
                        * 0.0068
                        * moonWeight;
                }

                var vanRhijn = 0.55 + 0.58 * Math.Pow(horizonMix, 1.25);
                var nightBase =
                    0.00032 * SolarSpectrum[b] * (tauR * 3.8 + 0.14) * vanRhijn
                    + (lambda is >= 540 and <= 560 ? 0.00004 * vanRhijn : 0.0);

                var auroraRadiance = 0.0;
                if (auroraGeoWeight > 0.005)
                {
                    var upperCurtain = Math.Pow(Math.Max(0.0, 1.0 - horizonMix * 0.92), 1.35);
                    var greenLine = Math.Exp(-Math.Pow((lambda - 538.0) / 18.0, 2.0));
                    var violetLine = Math.Exp(-Math.Pow((lambda - 435.0) / 18.0, 2.0));
                    auroraRadiance =
                        (0.0052 * greenLine + 0.0020 * violetLine) * auroraGeoWeight * upperCurtain;
                }

                var urbanRadiance = 0.0;
                var urbanCloudReflect = 0.0;
                // (fog is lit by the city right below it, whatever the clouds above)
                var urbanFogGlow = 0.0;
                if (lightPollution > 0.01 && streetlightMask > 0.001)
                {
                    var lp = lightPollution * streetlightMask;
                    var domeMask = Math.Pow(horizonMix, 1.65) * 0.88 + 0.12;
                    var cloudDomeMask = 0.36 + 0.64 * Math.Pow(horizonMix, 1.15);
                    var hps = Math.Exp(-Math.Pow((lambda - 602.0) / 34.0, 2.0));
                    var led =
                        0.42 * Math.Exp(-Math.Pow((lambda - 455.0) / 26.0, 2.0))
                        + 0.72 * Math.Exp(-Math.Pow((lambda - 570.0) / 62.0, 2.0));
                    var citySpec = 0.46 * hps + 0.54 * led;
                    var lpSeen = lightPollutionSeen * streetlightMask;
                    var lpDomed = lpSeen + (lp - lpSeen) * fogTransmission;
                    urbanRadiance = lpDomed * citySpec * (0.0017 * domeMask);
                    urbanCloudReflect =
                        lp
                        * citySpec
                        * (0.0036 * cloudDomeMask)
                        * (0.55 + 0.45 * rainAtten)
                        * (1.0 + snow * 0.25);
                    urbanFogGlow = lp > 0.0 ? urbanCloudReflect * (lpSeen / lp) : 0.0;
                    urbanCloudReflect *= urbanCloudFogDamping;
                }

                var totalRad =
                    dayRadiance + moonRadiance + nightBase + auroraRadiance + urbanRadiance;

                var snowNightLift = snow * 0.00030 + Math.Clamp(snowDepthM, 0.0, 0.5) * 0.00035;

                if (overcastDeck > 0.01 || fog > 0.01)
                {
                    var overcastVertical = 0.34 + 0.66 * Math.Pow(horizonMix, 0.82);
                    var thicknessDarken = 1.0 - cloudThickness * 0.36;
                    var albedoLift = 0.60 + groundAlbedo * 0.82;
                    var cloudDayLevel =
                        0.48
                        * overcastVertical
                        * thicknessDarken
                        * albedoLift
                        * rainAtten
                        * cloudSolarIllum
                        * sunDirectScale
                        * (0.88 + 0.12 * bulkRidgeScale);

                    var skyDomeCool =
                        1.0
                        + (0.20 + 0.08 * rain)
                            * (1.0 - horizonMix * 0.50)
                            * Math.Clamp((560.0 - lambda) / 140.0, -0.35, 1.0);

                    var hailGreen =
                        hailWeight > 1e-4
                            ? (
                                1.0
                                - 0.22
                                    * storm
                                    * hailWeight
                                    * Math.Clamp((lambda - 570.0) / 150.0, 0.0, 1.0)
                            )
                                * (
                                    1.0
                                    + 0.42
                                        * storm
                                        * hailWeight
                                        * Math.Exp(-Math.Pow((lambda - 515.0) / 40.0, 2.0))
                                )
                            : 1.0;

                    var snowReflect = 1.0 + snow * 0.42;
                    var overcastSpec =
                        SolarSpectrum[b]
                        * skyDomeCool
                        * hailGreen
                        * snowReflect
                        * Math.Exp(-tauO3 * (0.25 + 1.6 * twilight));

                    var alpenglowLift = 0.0;
                    if (alpenglowEnv > 1e-4)
                    {
                        if (hasHorizonRing)
                        {
                            var midHighDeck = Math.Clamp(
                                highClouds * 0.70 + midClouds * 0.60,
                                0.0,
                                1.0
                            );
                            var lowFilter = 1.0 - lowClouds * 0.65;
                            var warmFactor =
                                alpenglowEnv
                                * horizClear
                                * lowFilter
                                * midHighDeck
                                * Math.Max(0.2, 1.0 - rain * 0.9);
                            alpenglowLift =
                                warmFactor
                                * 0.24
                                * Math.Clamp((lambda - 460.0) / 195.0, 0.0, 1.0)
                                * bulkRidgeScale;
                        }
                        else if (lowClouds < 0.7)
                        {
                            var warmFactor =
                                alpenglowEnv
                                * (1.0 - lowClouds)
                                * Math.Clamp(highClouds * 0.6 + midClouds * 0.5, 0.0, 1.0);
                            alpenglowLift =
                                warmFactor
                                * 0.16
                                * Math.Clamp((lambda - 460.0) / 200.0, 0.0, 1.0)
                                * bulkRidgeScale;
                        }
                    }

                    var overcastNightBase =
                        (0.00018 * rainAtten + snowNightLift)
                            * (0.65 + 0.40 * horizonMix)
                            * SolarSpectrum[b]
                        + urbanCloudReflect;
                    var cloudRad =
                        overcastSpec * (cloudDayLevel + alpenglowLift) + overcastNightBase;

                    var deckBlend = Math.Clamp(
                        Math.Max(overcastDeck * 0.95, rain * 0.96),
                        0.0,
                        0.98
                    );
                    totalRad = totalRad * (1.0 - deckBlend) + cloudRad * deckBlend;
                }

                if (fog > 0.01)
                {
                    var fogWeight = fog * (0.35 + 0.63 * Math.Pow(horizonMix, 0.72));
                    var fogVertical = 0.72 + 0.36 * horizonMix;
                    var fogCool =
                        1.0
                        + 0.08
                            * (1.0 - horizonMix * 0.6)
                            * Math.Clamp((560.0 - lambda) / 140.0, -0.25, 1.0);
                    var fogDay =
                        (0.42 + groundAlbedo * 0.24)
                        * fogVertical
                        * fogCool
                        * cloudSolarIllum
                        * sunDirectScale
                        * SolarSpectrum[b];
                    var fogNight =
                        (0.00024 + snowNightLift * 0.6)
                            * (0.65 + 0.50 * horizonMix)
                            * SolarSpectrum[b]
                        + urbanFogGlow * 0.90;
                    var fogRad = fogDay + fogNight;
                    totalRad = totalRad * (1.0 - fogWeight) + fogRad * fogWeight;
                }

                x += totalRad * CieX[b];
                y += totalRad * CieY[b];
                z += totalRad * CieZ[b];
                scotopicY += totalRad * ScotopicVPrime[b];
            }

            x *= SolarD65Scale.XScale;
            y *= SolarD65Scale.YScale;
            z *= SolarD65Scale.ZScale;

            var lumPhotopic = Math.Max(1e-7, y);
            avgSceneLum += lumPhotopic / 6.0;

            // Mesopic / Scotopic Purkinje shift with crisp dark-indigo balance at rural night
            if (simulateHumanNightVision && lumPhotopic < 0.016)
            {
                var scotopicBlend =
                    SmoothStep(0.016, 0.0014, lumPhotopic) * 0.48 * (1.0 - auroraGeoWeight * 0.75);
                var greyLum = 0.35 * y + 0.65 * Math.Max(1e-7, scotopicY);
                var scotopicX = greyLum * 0.82;
                var scotopicYOut = greyLum * 0.89;
                var scotopicZ = greyLum * 1.38;

                x = x * (1.0 - scotopicBlend) + scotopicX * scotopicBlend;
                y = y * (1.0 - scotopicBlend) + scotopicYOut * scotopicBlend;
                z = z * (1.0 - scotopicBlend) + scotopicZ * scotopicBlend;
            }

            stopLin[s * 3 + 0] = x;
            stopLin[s * 3 + 1] = y;
            stopLin[s * 3 + 2] = z;
        }

        // Smooth Stevens power-law exposure guarantees monotonic dawn/dusk transitions without any step dips
        var exposure = ComputeAdaptiveExposure(
            sunElev,
            Math.Max(1e-6, avgSceneLum),
            twilightDecay,
            rain,
            storm,
            ridgeAngleDeg,
            eclipse
        );

        var wetBlock = Math.Clamp(rain + storm + fog + snow * 0.85, 0.0, 1.0);
        var clearSkyWeight =
            (1.0 - overcastDeck)
            * (1.0 - wetBlock)
            * (1.0 - Math.Clamp(smoke * 0.65 + dust * 0.55, 0.0, 0.90));

        Span<SkyColor> colors = stackalloc SkyColor[6];
        for (var s = 0; s < 6; s++)
        {
            var x = stopLin[s * 3 + 0] * exposure;
            var y = stopLin[s * 3 + 1] * exposure;
            var z = stopLin[s * 3 + 2] * exposure;

            var (rLin, gLin, bLin) = XyzToLinearSrgb(x, y, z);
            var (rMapped, gMapped, bMapped) = ToneMapRgb(rLin, gLin, bLin);
            var (rFinished, gFinished, bFinished) = ApplyPerceptualVisualFinish(
                rMapped,
                gMapped,
                bMapped,
                s,
                sunElev,
                clearSkyWeight,
                lowClouds,
                wetBlock,
                eclipse
            );
            colors[s] = SkyColor.FromLinearRgb(rFinished, gFinished, bFinished);
        }

        var (glowColor, glowStrength, glowSpread, sunHorizPos) = ComputeHorizonGlow(
            solar,
            lunar,
            location,
            lowClouds,
            midClouds,
            highClouds,
            cloudThickness,
            rain,
            snow,
            storm,
            fog,
            haze,
            smoke,
            dust,
            alt,
            hazeAod550,
            conditions.AerosolOpticalDepth550,
            ridgeAngleDeg,
            eclipse,
            colors[5],
            twilight,
            horizClear,
            includeMoonlight,
            alignHorizonWithSunAzimuth,
            viewAzimuthDeg
        );

        return new SkyGradient(
            Zenith: colors[0],
            Upper: colors[1],
            Mid: colors[2],
            Lower: colors[3],
            NearHorizon: colors[4],
            Horizon: colors[5],
            Glow: glowColor,
            GlowStrength: glowStrength,
            SunHorizontalPosition: sunHorizPos,
            GlowSpread: glowSpread
        );
    }

    /// <summary>
    /// Tasteful Hunt-effect perceptual grade calibrated for desktop display contrast while
    /// strictly preserving neutral grey overcast, drizzle, rain, hail storms, fog, and snow.
    /// </summary>
    private static (double R, double G, double B) ApplyPerceptualVisualFinish(
        double r,
        double g,
        double b,
        int stopIndex,
        double sunElev,
        double clearSkyWeight,
        double lowClouds,
        double wetBlock,
        double eclipse
    )
    {
        var lum = 0.2126 * r + 0.7152 * g + 0.0722 * b;
        if (lum <= 1e-8)
            return (r, g, b);

        // Allow subtle twilight color richness even with mid/high clouds (alpenglow), but never
        // when overcast/wet
        var sunsetBeautyWeight =
            SmoothStep(-9.0, -1.0, sunElev)
            * SmoothStep(12.0, 2.0, sunElev)
            * (1.0 - lowClouds * 0.85)
            * (1.0 - wetBlock);
        var gradeWeight = Math.Max(clearSkyWeight, sunsetBeautyWeight * 0.82);
        if (gradeWeight <= 1e-4)
            return (r, g, b);

        // Subtle Zenith-only depth curve well above golden hour (+14..+30 deg) so dawn/morning
        // transitions stay strictly monotonic at every stop
        var clearDayWeight =
            clearSkyWeight * SmoothStep(14.0, 30.0, sunElev) * (1.0 - eclipse * 0.7);
        if (clearDayWeight > 1e-4 && stopIndex <= 1)
        {
            var upperWeight = stopIndex == 0 ? 1.0 : 0.45;
            var depthScale = 1.0 - 0.14 * upperWeight * clearDayWeight;
            r *= depthScale;
            g *= depthScale;
            b *= depthScale;
            lum *= depthScale;
        }

        // Luminance-preserving Hunt-effect chroma lift gated by existing linear chroma so near-grey
        // cloud/mist stops receive zero color amplification
        var maxCh = Math.Max(r, Math.Max(g, b));
        var minCh = Math.Min(r, Math.Min(g, b));
        var chroma = (maxCh - minCh) / Math.Max(1e-4, maxCh);
        var chromaGate = SmoothStep(0.18, 0.45, chroma);
        if (chromaGate > 1e-4)
        {
            var twilightBoost =
                1.0 + 0.18 * SmoothStep(-12.0, -2.0, sunElev) * SmoothStep(8.0, -2.0, sunElev);
            var zenithBoost = stopIndex <= 1 ? 1.12 : 1.0;
            var gain =
                1.0
                + 0.28
                    * gradeWeight
                    * chromaGate
                    * twilightBoost
                    * zenithBoost
                    * (1.0 - 0.45 * chroma);
            r = lum + (r - lum) * gain;
            g = lum + (g - lum) * gain;
            b = lum + (b - lum) * gain;
        }

        // Preserve non-negative values and soft highlight gamut compression
        r = Math.Max(0.0, r);
        g = Math.Max(0.0, g);
        b = Math.Max(0.0, b);

        var outMax = Math.Max(r, Math.Max(g, b));
        if (outMax > 0.992)
        {
            var outLum = Math.Clamp(0.2126 * r + 0.7152 * g + 0.0722 * b, 0.0, 0.992);
            var desat = Math.Clamp((outMax - 0.992) / Math.Max(1e-5, outMax - outLum), 0.0, 1.0);
            r = r * (1.0 - desat) + outLum * desat;
            g = g * (1.0 - desat) + outLum * desat;
            b = b * (1.0 - desat) + outLum * desat;
        }

        return (Math.Clamp(r, 0.0, 0.998), Math.Clamp(g, 0.0, 0.998), Math.Clamp(b, 0.0, 0.998));
    }

    private static double EstimateOzoneDobson(double latitude, int dayOfYear)
    {
        var absLat = Math.Abs(latitude);
        var baseDu = 260.0 + 75.0 * Math.Pow(Math.Sin(absLat * Math.PI / 180.0), 1.3);
        var springPeakDay = latitude >= 0 ? 85.0 : 270.0;
        var seasonal =
            32.0 * Math.Cos((dayOfYear - springPeakDay) * 2.0 * Math.PI / 365.25) * (absLat / 90.0);
        return Math.Clamp(baseDu + seasonal, 180.0, 500.0);
    }

    private static double SphericalSunColumn(
        double hKm,
        double mu,
        double scaleKm,
        double maxAirmass
    )
    {
        if (mu >= 0.0)
            return Math.Min(
                maxAirmass,
                Math.Exp(-hKm / scaleKm) * ChapmanSlantPos(hKm, mu, scaleKm)
            );

        var r = EarthRadiusKm + hKm;
        var hTan = r * Math.Sqrt(Math.Max(0.0, 1.0 - mu * mu)) - EarthRadiusKm;
        var shadowBlend = SmoothStep(-11.0, -5.0, hTan);
        if (shadowBlend <= 0.0)
            return maxAirmass;

        var hEff = Math.Max(0.0, hTan);
        var colTan =
            2.0
            * Math.Exp(-hEff / scaleKm)
            * Math.Sqrt(0.5 * Math.PI * (EarthRadiusKm + hEff) / scaleKm);
        var colBack = Math.Exp(-hKm / scaleKm) * ChapmanSlantPos(hKm, -mu, scaleKm);
        var tangentCol = Math.Clamp(colTan - colBack, 0.02, maxAirmass);
        return maxAirmass + (tangentCol - maxAirmass) * shadowBlend;
    }

    private static double OzoneSunColumn(double hKm, double mu)
    {
        var effHeight = Math.Max(0.0, OzonePeakKm - hKm);
        var scaleEff = 10.0 + effHeight * 0.25;
        var remainingFraction = 0.5 * (1.0 + Math.Tanh((OzonePeakKm - hKm) / OzoneWidthKm));
        var colAtZero = Math.Min(38.0, remainingFraction * ChapmanSlantPos(hKm, 0.0, scaleEff));
        if (mu >= 0.0)
            return Math.Min(38.0, remainingFraction * ChapmanSlantPos(hKm, mu, scaleEff));

        var r = EarthRadiusKm + hKm;
        var hTan = r * Math.Sqrt(Math.Max(0.0, 1.0 - mu * mu)) - EarthRadiusKm;
        var shadowBlend = SmoothStep(-11.0, -5.0, hTan);
        if (shadowBlend <= 0.0)
            return 38.0;

        var tangentRing =
            Math.Exp(-Math.Pow((Math.Max(0.0, hTan) - OzonePeakKm) / (OzoneWidthKm * 1.45), 2.0))
                * 28.0
            + 4.0;
        var negWeight = 1.0 - Math.Exp(mu * 8.0);
        var col = Math.Clamp(colAtZero + (tangentRing - colAtZero) * negWeight, 1.0, 38.0);
        return 38.0 + (col - 38.0) * shadowBlend;
    }

    private static double ChapmanSlantPos(double hKm, double muPos, double scaleKm)
    {
        var mu = Math.Clamp(muPos, 0.0, 1.0);
        var r = EarthRadiusKm + hKm;
        var y = r * mu;
        // Continuous from exact sqrt(0.5*pi*r/H) grazing tangent at mu=0 to 1.0 at mu=1 zenith
        var geomCoeff = 0.5 * Math.PI + (2.0 - 0.5 * Math.PI) * mu;
        return (Math.Sqrt(y * y + geomCoeff * r * scaleKm + scaleKm * scaleKm) - y) / scaleKm;
    }

    private static double RaySphereExitDist(double rStart, double mu, double rTarget)
    {
        var disc = rStart * rStart * (mu * mu - 1.0) + rTarget * rTarget;
        if (disc <= 0.0)
            return Math.Max(1.0, Math.Sqrt(Math.Max(0.0, rTarget * rTarget - rStart * rStart)));

        return Math.Max(1.0, -rStart * mu + Math.Sqrt(disc));
    }

    private static double SmoothSolarCurve(double sunElevDeg)
    {
        // Shifted power curve removes the infinite d/d(elev) cusp of sin(x)^0.58 at 0 deg horizon
        var s = Math.Sin(Math.Clamp(sunElevDeg, 0.0, 90.0) * DegToRad);
        const double offsetPow = 0.17597;
        const double norm = 0.85271;
        return Math.Clamp((Math.Pow(s + 0.05, 0.58) - offsetPow) / norm, 0.0, 1.0);
    }

    private static double ComputeAdaptiveExposure(
        double sunElev,
        double avgLum,
        double twilightDecay,
        double rain,
        double storm,
        double ridgeAngleDeg,
        double eclipse
    )
    {
        var solarRefLum =
            sunElev >= 0.0
                ? 0.11 + 0.44 * SmoothSolarCurve(sunElev)
                : 0.0024 + 0.1076 * twilightDecay;

        // One-sided bright adaptation: brightens toward scene without inflating dark storms/alpine
        var adaptLum = solarRefLum + 0.75 * Math.Max(0.0, avgLum - solarRefLum);
        var baseExposure = 0.94 * Math.Pow(adaptLum + 0.0012, -0.30);

        var dayMask = SmoothStep(-9.0, 6.0, sunElev);
        var weatherDim = 1.0 - (storm * 0.22 + rain * 0.10) * dayMask;
        var ridgeDim =
            ridgeAngleDeg > 0.1
                ? 0.72 + 0.28 * SmoothStep(ridgeAngleDeg - 3.0, ridgeAngleDeg + 0.6, sunElev)
                : 1.0;
        var eclipseDim = eclipse > 0.5 ? 1.0 - SmoothStep(0.5, 1.0, eclipse) * 0.62 * dayMask : 1.0;

        return baseExposure * weatherDim * ridgeDim * eclipseDim;
    }

    private static (double R, double G, double B) XyzToLinearSrgb(double x, double y, double z)
    {
        var r = 3.2406 * x - 1.5372 * y - 0.4986 * z;
        var g = -0.9689 * x + 1.8758 * y + 0.0415 * z;
        var b = 0.0557 * x - 0.2040 * y + 1.0570 * z;
        return (Math.Max(0.0, r), Math.Max(0.0, g), Math.Max(0.0, b));
    }

    private static (double R, double G, double B) ToneMapRgb(double r, double g, double b)
    {
        r = Math.Max(0.0, r);
        g = Math.Max(0.0, g);
        b = Math.Max(0.0, b);

        var lum = 0.2126 * r + 0.7152 * g + 0.0722 * b;
        if (lum <= 1e-9)
            return (0.0, 0.0, 0.0);

        // Luminance-preserving tone compression avoids per-channel Rayleigh desaturation
        var mappedLum = lum / (1.0 + 0.85 * lum);
        var scale = mappedLum / lum;
        r *= scale;
        g *= scale;
        b *= scale;

        var maxCh = Math.Max(r, Math.Max(g, b));
        if (maxCh > 0.96)
        {
            var over = maxCh - 0.96;
            var softMax = 0.96 + 0.038 * (over / (0.038 + over));
            var desat = Math.Clamp((maxCh - softMax) / Math.Max(1e-6, maxCh - mappedLum), 0.0, 1.0);
            r = r * (1.0 - desat) + mappedLum * desat;
            g = g * (1.0 - desat) + mappedLum * desat;
            b = b * (1.0 - desat) + mappedLum * desat;
        }

        return (Math.Clamp(r, 0.0, 0.998), Math.Clamp(g, 0.0, 0.998), Math.Clamp(b, 0.0, 0.998));
    }

    private static (
        SkyColor Glow,
        double Strength,
        double Spread,
        double HorizPos
    ) ComputeHorizonGlow(
        SolarPosition solar,
        LunarPosition lunar,
        GeoLocation location,
        double lowClouds,
        double midClouds,
        double highClouds,
        double cloudThickness,
        double rain,
        double snow,
        double storm,
        double fog,
        double haze,
        double smoke,
        double dust,
        double altitude,
        double hazeAod550,
        double? rawAod550,
        double ridgeAngleDeg,
        double eclipse,
        SkyColor horizonColor,
        double twilight,
        double horizonClearness,
        bool includeMoonlight,
        bool alignHorizonWithSunAzimuth,
        double? viewAzimuthDeg
    )
    {
        double sunHorizPos;
        var viewFacingWeight = 1.0;

        if (viewAzimuthDeg.HasValue)
        {
            var relAz = ((solar.Azimuth - viewAzimuthDeg.Value + 540.0) % 360.0) - 180.0;
            sunHorizPos = Math.Clamp(0.5 + relAz / 110.0 * 0.44, 0.08, 0.92);
            viewFacingWeight = SmoothStep(135.0, 45.0, Math.Abs(relAz));
        }
        else
        {
            var hemiSign = location.IsValid && location.Latitude < 0.0 ? -1.0 : 1.0;
            sunHorizPos = alignHorizonWithSunAzimuth
                ? Math.Clamp(
                    0.5 + hemiSign * Math.Sin((solar.Azimuth - 180.0) * DegToRad) * 0.36,
                    0.12,
                    0.88
                )
                : 0.5;
        }

        var overcastBlock = Math.Clamp(
            Math.Max(lowClouds * 0.92 + midClouds * 0.35, cloudThickness * 0.95),
            0.0,
            1.0
        );
        var wetBlock = Math.Clamp(rain * 0.90 + storm * 0.95 + fog * 0.88 + snow * 0.80, 0.0, 1.0);
        var clearness =
            Math.Pow(1.0 - overcastBlock * 0.96, 2.2) * Math.Pow(1.0 - wetBlock * 0.92, 1.8);

        var distantScale =
            1.0 - SmoothStep(15.0, 5.0, solar.Elevation) * (1.0 - horizonClearness) * 0.75;
        var ridgeGlowScale =
            ridgeAngleDeg > 0.1
                ? 0.18
                    + 0.82 * SmoothStep(ridgeAngleDeg - 2.0, ridgeAngleDeg + 0.8, solar.Elevation)
                : 1.0;
        var lowSunArch =
            SmoothStep(-14.0, -1.0, solar.Elevation)
            * SmoothStep(16.0, 0.5, solar.Elevation)
            * 0.85;
        var dayScatterFloor = SmoothStep(-10.0, 10.0, solar.Elevation) * 0.14;
        var sunGlowBase = lowSunArch + dayScatterFloor;
        var glowStrength = Math.Clamp(
            sunGlowBase
                * clearness
                * distantScale
                * ridgeGlowScale
                * viewFacingWeight
                * (1.0 - eclipse * 0.4),
            0.0,
            1.0
        );

        var effectiveHaze =
            rawAod550 is { } aodVal && double.IsFinite(aodVal) && aodVal >= 0.0
                ? Math.Clamp(aodVal * 0.75, 0.0, 1.2)
                : Math.Max(haze, hazeAod550);
        var thinDeck =
            Math.Clamp(highClouds * 0.65 + midClouds * 0.45, 0.0, 1.0) * (1.0 - lowClouds * 0.7);
        var glowSpread = Math.Clamp(
            0.90 + thinDeck * 0.45 + effectiveHaze * 0.35 + smoke * 0.40 - altitude * 0.14,
            0.55,
            1.95
        );

        var warmLowSun = new SkyColor(255, 168, 82);
        var goldenSun = new SkyColor(255, 212, 142);
        var daytimeSun = new SkyColor(248, 244, 232);

        SkyColor glowColor;
        if (solar.Elevation <= 0.0)
            glowColor = SkyColor.LerpLinear(
                horizonColor,
                warmLowSun,
                SmoothStep(-12.0, 0.0, solar.Elevation)
            );
        else if (solar.Elevation <= 8.0)
            glowColor = SkyColor.LerpLinear(warmLowSun, goldenSun, solar.Elevation / 8.0);
        else
            glowColor = SkyColor.LerpLinear(
                goldenSun,
                daytimeSun,
                Math.Clamp((solar.Elevation - 8.0) / 17.0, 0.0, 1.0)
            );

        if (smoke > 0.1 || dust > 0.1 || haze > 0.1)
            glowColor = SkyColor.LerpLinear(
                glowColor,
                new SkyColor(238, 122, 62),
                Math.Clamp(smoke * 0.65 + dust * 0.35 + haze * 0.25, 0.0, 0.85)
            );

        glowColor = SkyColor.LerpLinear(
            horizonColor,
            glowColor,
            Math.Clamp(clearness * 1.4, 0.0, 1.0)
        );

        var moonNightFade = SmoothStep(-9.0, -14.0, solar.Elevation);
        if (includeMoonlight && moonNightFade > 0.01 && lunar.Elevation > 0.0)
        {
            var moonWeight =
                Math.Pow(Math.Clamp(lunar.Illumination, 0.0, 1.0), 1.6)
                * Math.Sin(lunar.Elevation * DegToRad)
                * moonNightFade
                * clearness;
            if (moonWeight > 0.02)
            {
                if (viewAzimuthDeg.HasValue)
                {
                    var relMoon = ((lunar.Azimuth - viewAzimuthDeg.Value + 540.0) % 360.0) - 180.0;
                    var moonViewWeight = SmoothStep(135.0, 45.0, Math.Abs(relMoon));
                    if (moonViewWeight > 0.05)
                    {
                        glowColor = SkyColor.LerpLinear(
                            horizonColor,
                            new SkyColor(138, 158, 194),
                            0.7
                        );
                        glowStrength = Math.Max(
                            glowStrength,
                            Math.Clamp(moonWeight * moonViewWeight * 0.20, 0.0, 0.25)
                        );
                        sunHorizPos = Math.Clamp(0.5 + relMoon / 110.0 * 0.44, 0.08, 0.92);
                    }
                }
                else
                {
                    glowColor = SkyColor.LerpLinear(horizonColor, new SkyColor(138, 158, 194), 0.7);
                    glowStrength = Math.Max(glowStrength, Math.Clamp(moonWeight * 0.20, 0.0, 0.25));
                    if (alignHorizonWithSunAzimuth)
                    {
                        var hemiSign = location.IsValid && location.Latitude < 0.0 ? -1.0 : 1.0;
                        sunHorizPos = Math.Clamp(
                            0.5 + hemiSign * Math.Sin((lunar.Azimuth - 180.0) * DegToRad) * 0.36,
                            0.12,
                            0.88
                        );
                    }
                }
            }
        }

        if (eclipse > 0.7)
        {
            glowColor = SkyColor.LerpLinear(
                glowColor,
                new SkyColor(236, 148, 76),
                Math.Clamp((eclipse - 0.7) / 0.3, 0.0, 1.0)
            );
            glowSpread = 1.85;
            if (twilight > 0.1)
                glowStrength = Math.Max(glowStrength, 0.25 * clearness);
        }

        return (glowColor, glowStrength, glowSpread, sunHorizPos);
    }

    private static double Clamp01(double value) =>
        double.IsFinite(value) ? Math.Clamp(value, 0.0, 1.0) : 0.0;

    private static double SmoothStep(double edge0, double edge1, double x)
    {
        if (Math.Abs(edge1 - edge0) < 1e-6)
            return x >= edge1 ? 1.0 : 0.0;

        var t = Math.Clamp((x - edge0) / (edge1 - edge0), 0.0, 1.0);
        return t * t * (3.0 - 2.0 * t);
    }
}
