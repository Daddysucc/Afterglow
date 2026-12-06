using System;
using System.Globalization;
using System.Text.Json;

namespace Afterglow.Core;

/// <summary>
/// Live ground-station METAR observation from NOAA Aviation Weather Center used to
/// ground forecast cloud cover, visibility, fog, and precipitation in real-time observations.
/// </summary>
public sealed record MetarObservation(
    string StationId,
    GeoLocation Location,
    DateTimeOffset ObservedAtUtc,
    double DistanceKm,
    double? LowClouds,
    double? MidClouds,
    double? HighClouds,
    double? VisibilityMeters,
    double? Rain,
    double? Snow,
    double? Storm,
    double? Fog,
    double? Haze,
    double? Smoke,
    double? Dust,
    double? TemperatureC,
    double? DewPointC,
    bool IsVisibilityLowerBound = false
)
{
    private const double DegToRad = Math.PI / 180.0;

    /// <summary>
    /// The request for the stations around a location: a box around it rounded to 0.1° (about
    /// 10 km), as the other weather requests are, so that the exact location isn't sent. The box
    /// is wide enough to take in every station within reach of the location itself, and the
    /// nearest one is picked from them here (see <see cref="ParseNearest" />).
    /// </summary>
    public static string BuildBboxUrl(GeoLocation location)
    {
        var latitude = Math.Round(location.Latitude, 1, MidpointRounding.AwayFromZero);
        var longitude = Math.Round(location.Longitude, 1, MidpointRounding.AwayFromZero);

        // (half a degree: the 0.45° around the location itself, plus what rounding may have
        // moved it by)
        var dLat = 0.5;
        var cosLat = Math.Max(0.20, Math.Cos(latitude * DegToRad));
        var dLon = Math.Clamp(0.5 / cosLat, 0.5, 1.45);

        var minLat = Math.Clamp(latitude - dLat, -89.9, 89.9);
        var maxLat = Math.Clamp(latitude + dLat, -89.9, 89.9);
        var minLon = Math.Clamp(longitude - dLon, -180.0, 180.0);
        var maxLon = Math.Clamp(longitude + dLon, -180.0, 180.0);

        return string.Create(
            CultureInfo.InvariantCulture,
            $"https://aviationweather.gov/api/data/metar?bbox={minLat:F2},{minLon:F2},{maxLat:F2},{maxLon:F2}&hours=2&format=json"
        );
    }

    public static MetarObservation? ParseNearest(
        GeoLocation observer,
        DateTimeOffset nowUtc,
        JsonElement root,
        double maxDistanceKm = 55.0,
        double maxAgeMinutes = 95.0
    )
    {
        if (root.ValueKind != JsonValueKind.Array)
            return null;

        MetarObservation? best = null;
        var bestScore = double.MaxValue;

        foreach (var item in root.EnumerateArray())
        {
            if (item.ValueKind != JsonValueKind.Object)
                continue;

            if (!TryGetDouble(item, "lat", out var lat) || !TryGetDouble(item, "lon", out var lon))
                continue;

            var stationLoc = new GeoLocation(lat, lon);
            if (!stationLoc.IsValid)
                continue;

            var distKm = DistanceKmBetween(observer, stationLoc);
            if (distKm > maxDistanceKm)
                continue;

            DateTimeOffset obsTime;
            if (
                item.TryGetProperty("obsTime", out var obsEl)
                && obsEl.ValueKind == JsonValueKind.Number
                && obsEl.TryGetInt64(out var unixSec)
            )
                obsTime = DateTimeOffset.FromUnixTimeSeconds(unixSec);
            else if (
                TryGetString(item, "reportTime", out var repStr)
                && DateTimeOffset.TryParse(
                    repStr,
                    CultureInfo.InvariantCulture,
                    DateTimeStyles.AssumeUniversal,
                    out var parsedRep
                )
            )
                obsTime = parsedRep.ToUniversalTime();
            else
                continue;

            var ageMinutes = Math.Abs((nowUtc - obsTime).TotalMinutes);
            if (ageMinutes > maxAgeMinutes)
                continue;

            var stationId = TryGetString(item, "icaoId", out var id) ? id : "METAR";
            var (low, mid, high) = ParseClouds(item);
            var (visMeters, isVisLowerBound) = ParseVisibilityMeters(item);
            var wx = TryGetString(item, "wxString", out var wxRaw)
                ? wxRaw.ToUpperInvariant()
                : string.Empty;

            var (rain, snow, storm, fog, haze, smoke, dust) = DecodeWxString(
                wx,
                visMeters,
                isVisLowerBound
            );

            double? tempC = TryGetDouble(item, "temp", out var tVal) ? tVal : null;
            double? dewC = TryGetDouble(item, "dewp", out var dVal) ? dVal : null;

            var score = distKm + ageMinutes * 0.25;
            if (score < bestScore)
            {
                bestScore = score;
                best = new MetarObservation(
                    stationId,
                    stationLoc,
                    obsTime,
                    distKm,
                    low,
                    mid,
                    high,
                    visMeters,
                    rain,
                    snow,
                    storm,
                    fog,
                    haze,
                    smoke,
                    dust,
                    tempC,
                    dewC,
                    isVisLowerBound
                );
            }
        }

        return best;
    }

    public SkyConditions BlendInto(
        SkyConditions baseConditions,
        DateTimeOffset instantUtc,
        double maxDistanceKm = 55.0,
        double maxAgeMinutes = 95.0
    )
    {
        var ageMinutes = Math.Abs((instantUtc - ObservedAtUtc).TotalMinutes);
        if (ageMinutes > maxAgeMinutes || DistanceKm > maxDistanceKm)
            return baseConditions;

        var distW = Math.Clamp(1.0 - DistanceKm / maxDistanceKm, 0.0, 1.0);
        var ageW = Math.Clamp(1.0 - ageMinutes / maxAgeMinutes, 0.0, 1.0);
        var weight = Math.Clamp(distW * ageW * 0.78, 0.0, 0.78);
        if (weight <= 0.02)
            return baseConditions;

        var low = LowClouds.HasValue
            ? Lerp(baseConditions.LowClouds, LowClouds.Value, weight)
            : baseConditions.LowClouds;
        var mid = MidClouds.HasValue
            ? Lerp(baseConditions.MidClouds, MidClouds.Value, weight)
            : baseConditions.MidClouds;
        var high = HighClouds.HasValue
            ? Lerp(baseConditions.HighClouds, HighClouds.Value, weight)
            : baseConditions.HighClouds;

        var rain = Rain.HasValue
            ? Lerp(baseConditions.Rain, Rain.Value, weight)
            : baseConditions.Rain;
        var snow = Snow.HasValue
            ? Lerp(baseConditions.Snow, Snow.Value, weight)
            : baseConditions.Snow;
        var storm = Storm.HasValue
            ? Lerp(baseConditions.Storm, Storm.Value, weight)
            : baseConditions.Storm;
        // Forecasts often miss fog, which forms locally: fog seen at the station counts for more
        // than the forecast's lack of it (but a station seeing less fog doesn't count for more)
        var fog = Fog.HasValue
            ? Lerp(
                baseConditions.Fog,
                Fog.Value,
                Fog.Value > baseConditions.Fog ? Math.Min(0.85, weight * 1.5) : weight
            )
            : baseConditions.Fog;
        var haze = Haze.HasValue
            ? Math.Max(baseConditions.Haze, Lerp(baseConditions.Haze, Haze.Value, weight))
            : baseConditions.Haze;
        var smoke = Smoke.HasValue
            ? Math.Max(baseConditions.Smoke, Lerp(baseConditions.Smoke, Smoke.Value, weight))
            : baseConditions.Smoke;
        var dust = Dust.HasValue
            ? Math.Max(baseConditions.Dust, Lerp(baseConditions.Dust, Dust.Value, weight))
            : baseConditions.Dust;

        // ("6+ miles" and the like only say it's at least that far: it can raise how far the
        // forecast says one can see, but not lower it)
        var visKm =
            VisibilityMeters.HasValue && IsVisibilityLowerBound
                ? (
                    baseConditions.VisibilityKm is { } baseVis
                    && baseVis < VisibilityMeters.Value / 1000.0
                        ? Lerp(baseVis, VisibilityMeters.Value / 1000.0, weight * 0.7)
                        : baseConditions.VisibilityKm
                )
            : VisibilityMeters.HasValue
                ? Lerp(
                    baseConditions.VisibilityKm ?? VisibilityMeters.Value / 1000.0,
                    VisibilityMeters.Value / 1000.0,
                    weight * 0.7
                )
            : baseConditions.VisibilityKm;
        var tempC = TemperatureC.HasValue
            ? Lerp(
                baseConditions.TemperatureC ?? TemperatureC.Value,
                TemperatureC.Value,
                weight * 0.7
            )
            : baseConditions.TemperatureC;
        var dewC = DewPointC.HasValue
            ? Lerp(baseConditions.DewPointC ?? DewPointC.Value, DewPointC.Value, weight * 0.7)
            : baseConditions.DewPointC;
        // (pressure isn't blended: the station reports it reduced to sea level, while the sky
        // needs it at the ground, which the forecast already gives or the altitude works out)

        var maxCld = Math.Max(low, Math.Max(mid * 0.75, high * 0.4));
        var obsThickness = Math.Clamp(
            Math.Max(low * 0.78 + mid * 0.30, Math.Max(rain * 0.65, storm * 0.80)),
            maxCld * 0.4,
            1.0
        );
        var thickness =
            LowClouds.HasValue || Rain.HasValue
                ? Lerp(baseConditions.CloudThickness, obsThickness, weight * 0.85)
                : baseConditions.CloudThickness;

        return baseConditions with
        {
            LowClouds = Math.Clamp(low, 0.0, 1.0),
            MidClouds = Math.Clamp(mid, 0.0, 1.0),
            HighClouds = Math.Clamp(high, 0.0, 1.0),
            Rain = Math.Clamp(rain, 0.0, 1.0),
            Snow = Math.Clamp(snow, 0.0, 1.0),
            Storm = Math.Clamp(storm, 0.0, 1.0),
            Fog = Math.Clamp(fog, 0.0, 1.0),
            Haze = Math.Clamp(haze, 0.0, 1.0),
            Smoke = Math.Clamp(smoke, 0.0, 1.0),
            Dust = Math.Clamp(dust, 0.0, 1.0),
            CloudThickness = Math.Clamp(thickness, 0.0, 1.0),
            VisibilityKm = visKm,
            TemperatureC = tempC,
            DewPointC = dewC,
        };
    }

    private static (double? Low, double? Mid, double? High) ParseClouds(JsonElement item)
    {
        if (
            !item.TryGetProperty("clouds", out var cloudsEl)
            || cloudsEl.ValueKind != JsonValueKind.Array
        )
            return (null, null, null);

        double? low = null;
        double? mid = null;
        double? high = null;
        var sawSkyClear = false;
        var sawLowClear = false;

        foreach (var layer in cloudsEl.EnumerateArray())
        {
            if (layer.ValueKind != JsonValueKind.Object)
                continue;

            var cover = TryGetString(layer, "cover", out var cov)
                ? cov.ToUpperInvariant()
                : string.Empty;

            // SKC: an observer saw the whole sky clear. CLR and NCD come from automated stations,
            // which only detect clouds below about 12,000 ft, and CAVOK only rules out clouds
            // below 5,000 ft: those say nothing about mid or high clouds.
            if (cover is "SKC")
            {
                sawSkyClear = true;
                continue;
            }

            if (cover is "CLR" or "NCD" or "CAVOK")
            {
                sawLowClear = true;
                continue;
            }

            var amount = cover switch
            {
                "FEW" => 0.18,
                "SCT" => 0.45,
                "BKN" => 0.78,
                "OVC" or "VV" => 1.00,
                _ => -1.0,
            };

            if (amount < 0.0)
                continue;

            var baseFt = TryGetDouble(layer, "base", out var b) ? b : 3000.0;
            if (baseFt < 6500.0)
                low = Math.Max(low ?? 0.0, amount);
            else if (baseFt < 20000.0)
                mid = Math.Max(mid ?? 0.0, amount);
            else
                high = Math.Max(high ?? 0.0, amount);
        }

        if (sawSkyClear && !low.HasValue && !mid.HasValue && !high.HasValue)
            return (0.0, 0.0, 0.0);

        // A layer that was seen means the station saw no cloud below it. Layers above the
        // highest one reported are left unknown (hidden behind it, or out of the sensor's
        // range), so the forecast decides them.
        if (high.HasValue)
            mid ??= 0.0;
        if (mid.HasValue || high.HasValue || sawLowClear)
            low ??= 0.0;

        return (low, mid, high);
    }

    // Visibility at or beyond what stations report as their limit (10 statute miles, or 9999 m,
    // given as about 6 miles) means "at least that far"
    private const double ReportedVisibilityLimitMeters = 9600.0;

    // The visibility in meters, and whether it's only a lower bound ("6+", "P6SM", "10", 9999 m):
    // the air could be clearer than that
    private static (double? Meters, bool IsLowerBound) ParseVisibilityMeters(JsonElement item)
    {
        if (!item.TryGetProperty("visib", out var visEl))
            return (null, false);

        if (visEl.ValueKind == JsonValueKind.Number && visEl.TryGetDouble(out var milesNum))
        {
            var meters = Math.Max(0.0, milesNum * 1609.34);
            return (meters, meters >= ReportedVisibilityLimitMeters);
        }

        if (visEl.ValueKind == JsonValueKind.String)
        {
            var raw = visEl.GetString()?.Trim();
            if (string.IsNullOrEmpty(raw))
                return (null, false);

            var upper = raw.ToUpperInvariant();
            var isMarkedLowerBound = upper.StartsWith('P') || upper.EndsWith('+');
            var clean = upper.TrimStart('M', 'P').TrimEnd('+');
            if (clean.EndsWith("SM", StringComparison.Ordinal))
                clean = clean[..^2].Trim();

            var parts = clean.Split(' ', StringSplitOptions.RemoveEmptyEntries);
            double totalMiles = 0;
            var parsedAny = false;

            foreach (var part in parts)
            {
                var slash = part.IndexOf('/');
                if (slash > 0 && slash < part.Length - 1)
                {
                    if (
                        double.TryParse(
                            part[..slash],
                            NumberStyles.Float,
                            CultureInfo.InvariantCulture,
                            out var num
                        )
                        && double.TryParse(
                            part[(slash + 1)..],
                            NumberStyles.Float,
                            CultureInfo.InvariantCulture,
                            out var den
                        )
                        && den > 0.0
                    )
                    {
                        totalMiles += num / den;
                        parsedAny = true;
                        continue;
                    }

                    return (null, false);
                }

                if (
                    double.TryParse(
                        part,
                        NumberStyles.Float,
                        CultureInfo.InvariantCulture,
                        out var val
                    )
                )
                {
                    totalMiles += val;
                    parsedAny = true;
                }
                else
                {
                    return (null, false);
                }
            }

            if (parsedAny)
            {
                var meters = Math.Max(0.0, totalMiles * 1609.34);
                return (meters, isMarkedLowerBound || meters >= ReportedVisibilityLimitMeters);
            }
        }

        return (null, false);
    }

    private static (
        double? Rain,
        double? Snow,
        double? Storm,
        double? Fog,
        double? Haze,
        double? Smoke,
        double? Dust
    ) DecodeWxString(string wx, double? visMeters, bool isVisLowerBound = false)
    {
        double? rain = null;
        double? snow = null;
        double? storm = null;
        double? fog = null;
        double? haze = null;
        double? smoke = null;
        double? dust = null;

        static double ByIntensity(
            bool isHeavy,
            bool isLight,
            double heavy,
            double light,
            double moderate
        ) =>
            isHeavy ? heavy
            : isLight ? light
            : moderate;

        static double? Max(double? a, double b) => a is { } v ? Math.Max(v, b) : b;

        var hasPrecipitation = false;
        var hasThunderstorm = false;
        var hasHail = false;
        var isThunderstormHeavy = false;

        // Each group is one weather report: an intensity ('-' light, '+' heavy), "VC" if it's in
        // the vicinity rather than at the station, descriptors (e.g. "SH" showers, "TS"
        // thunderstorm, "MI" shallow, "BL" blowing), and the phenomena themselves, two letters
        // each (e.g. "-SHRA", "+TSRAGR", "VCFG", "BCFG", "BLSN")
        foreach (var group in wx.Split(' ', StringSplitOptions.RemoveEmptyEntries))
        {
            var token = group;
            var isHeavy = token.StartsWith('+');
            var isLight = token.StartsWith('-');
            if (isHeavy || isLight)
                token = token[1..];

            var isVicinity = token.StartsWith("VC", StringComparison.Ordinal);
            if (isVicinity)
                token = token[2..];

            var isShallowOrPatchy = false;
            var isBlowingOrDrifting = false;
            var isThunderstorm = false;
            while (
                token.Length >= 2
                && token[..2] is "MI" or "BC" or "PR" or "DR" or "BL" or "SH" or "TS" or "FZ"
            )
            {
                switch (token[..2])
                {
                    case "MI" or "BC" or "PR":
                        isShallowOrPatchy = true;
                        break;
                    case "DR" or "BL":
                        isBlowingOrDrifting = true;
                        break;
                    case "TS":
                        isThunderstorm = true;
                        break;
                }

                token = token[2..];
            }

            // Nearby, not here: only a thunderstorm nearby leaves a mark (a darker sky that way),
            // too faint to call the sky stormy
            if (isVicinity)
            {
                if (isThunderstorm)
                    storm = Max(storm, 0.25);

                continue;
            }

            if (isThunderstorm)
            {
                hasThunderstorm = true;
                isThunderstormHeavy |= isHeavy;
            }

            for (var i = 0; i + 1 < token.Length; i += 2)
            {
                switch (token.Substring(i, 2))
                {
                    case "RA":
                        hasPrecipitation = true;
                        rain = Max(rain, ByIntensity(isHeavy, isLight, 0.90, 0.28, 0.60));
                        break;

                    case "DZ":
                        hasPrecipitation = true;
                        rain = Max(rain, 0.25);
                        break;

                    case "UP":
                        hasPrecipitation = true;
                        rain = Max(rain, 0.28);
                        break;

                    case "GR"
                    or "GS":
                        hasPrecipitation = true;
                        hasHail = true;
                        rain = Max(rain, ByIntensity(isHeavy, isLight, 0.90, 0.28, 0.60));
                        break;

                    // (snow blown or drifting along the ground isn't falling from the sky)
                    case "SN"
                    or "SG"
                    or "PL" when !isBlowingOrDrifting:
                        hasPrecipitation = true;
                        snow = Max(snow, ByIntensity(isHeavy, isLight, 0.85, 0.30, 0.60));
                        break;

                    case "IC":
                        hasPrecipitation = true;
                        snow = Max(snow, 0.30);
                        break;

                    case "FG":
                        // Shallow fog, or fog in patches or partly covering the station, leaves
                        // most of the sky clear
                        fog = Max(fog, isShallowOrPatchy ? 0.30 : 0.85);
                        break;

                    case "BR":
                        fog = Max(fog, 0.42);
                        break;

                    case "HZ":
                        haze = Max(haze, 0.55);
                        break;

                    case "FU"
                    or "VA":
                        smoke = Max(smoke, 0.75);
                        break;

                    case "DU"
                    or "SA":
                        dust = Max(dust, 0.78);
                        break;

                    case "SS"
                    or "DS":
                        dust = Max(dust, 0.90);
                        break;
                }
            }
        }

        if (hasThunderstorm)
        {
            storm = Max(storm, hasHail || isThunderstormHeavy ? 0.95 : 0.78);

            // (a thunderstorm reported without its precipitation still comes with heavy cloud)
            if (!hasPrecipitation)
                rain = Max(rain, 0.65);
        }

        // A report that names no precipitation means there's none falling at the station
        if (!hasPrecipitation && !hasThunderstorm)
        {
            rain = 0.0;
            snow = 0.0;
        }

        if (visMeters.HasValue)
        {
            var fogVis = Math.Clamp((4000.0 - visMeters.Value) / 3800.0, 0.0, 1.0);
            fog = Math.Max(fog ?? 0.0, fogVis);

            // (haze is only worked out from a measured visibility: "at least 6 miles" says
            // nothing about it)
            if (
                !isVisLowerBound
                && visMeters.Value >= 4000.0
                && visMeters.Value < 12000.0
                && !hasPrecipitation
            )
                haze = Math.Max(
                    haze ?? 0.0,
                    Math.Clamp((12000.0 - visMeters.Value) / 12000.0, 0.0, 0.45)
                );
        }

        return (rain, snow, storm, fog, haze, smoke, dust);
    }

    private static double DistanceKmBetween(GeoLocation a, GeoLocation b)
    {
        var dLat = (b.Latitude - a.Latitude) * DegToRad;
        var rawDLon = (b.Longitude - a.Longitude + 540.0) % 360.0 - 180.0;
        var dLon = rawDLon * DegToRad;
        var lat1 = a.Latitude * DegToRad;
        var lat2 = b.Latitude * DegToRad;
        var h =
            Math.Sin(dLat * 0.5) * Math.Sin(dLat * 0.5)
            + Math.Cos(lat1) * Math.Cos(lat2) * Math.Sin(dLon * 0.5) * Math.Sin(dLon * 0.5);
        return 6371.0 * 2.0 * Math.Atan2(Math.Sqrt(h), Math.Sqrt(Math.Max(0.0, 1.0 - h)));
    }

    private static bool TryGetDouble(JsonElement obj, string propName, out double value)
    {
        value = 0.0;
        return obj.TryGetProperty(propName, out var el)
            && el.ValueKind == JsonValueKind.Number
            && el.TryGetDouble(out value);
    }

    private static bool TryGetString(JsonElement obj, string propName, out string value)
    {
        value = string.Empty;
        if (!obj.TryGetProperty(propName, out var el) || el.ValueKind != JsonValueKind.String)
            return false;

        value = el.GetString() ?? string.Empty;
        return !string.IsNullOrEmpty(value);
    }

    private static double Lerp(double a, double b, double t) => a + (b - a) * t;
}
