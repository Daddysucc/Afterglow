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
    double? PressureHpa
)
{
    private const double DegToRad = Math.PI / 180.0;

    public static string BuildBboxUrl(GeoLocation location)
    {
        var dLat = 0.45;
        var cosLat = Math.Max(0.20, Math.Cos(location.Latitude * DegToRad));
        var dLon = Math.Clamp(0.45 / cosLat, 0.45, 1.40);

        var minLat = Math.Clamp(location.Latitude - dLat, -89.9, 89.9);
        var maxLat = Math.Clamp(location.Latitude + dLat, -89.9, 89.9);
        var minLon = Math.Clamp(location.Longitude - dLon, -180.0, 180.0);
        var maxLon = Math.Clamp(location.Longitude + dLon, -180.0, 180.0);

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
            var visMeters = ParseVisibilityMeters(item);
            var wx = TryGetString(item, "wxString", out var wxRaw)
                ? wxRaw.ToUpperInvariant()
                : string.Empty;

            var (rain, snow, storm, fog, haze, smoke, dust) = DecodeWxString(wx, visMeters);

            double? tempC = TryGetDouble(item, "temp", out var tVal) ? tVal : null;
            double? dewC = TryGetDouble(item, "dewp", out var dVal) ? dVal : null;
            double? pressure = null;
            if (TryGetDouble(item, "altim", out var altimVal) && altimVal > 10.0)
                pressure = altimVal < 100.0 ? altimVal * 33.8639 : altimVal;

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
                    pressure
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
        var fog = Fog.HasValue ? Lerp(baseConditions.Fog, Fog.Value, weight) : baseConditions.Fog;
        var haze = Haze.HasValue
            ? Math.Max(baseConditions.Haze, Lerp(baseConditions.Haze, Haze.Value, weight))
            : baseConditions.Haze;
        var smoke = Smoke.HasValue
            ? Math.Max(baseConditions.Smoke, Lerp(baseConditions.Smoke, Smoke.Value, weight))
            : baseConditions.Smoke;
        var dust = Dust.HasValue
            ? Math.Max(baseConditions.Dust, Lerp(baseConditions.Dust, Dust.Value, weight))
            : baseConditions.Dust;

        var visKm = VisibilityMeters.HasValue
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
        var press = PressureHpa.HasValue
            ? Lerp(baseConditions.PressureHpa ?? PressureHpa.Value, PressureHpa.Value, weight * 0.7)
            : baseConditions.PressureHpa;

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
            PressureHpa = press,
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
        var sawExplicitClear = false;

        foreach (var layer in cloudsEl.EnumerateArray())
        {
            if (layer.ValueKind != JsonValueKind.Object)
                continue;

            var cover = TryGetString(layer, "cover", out var cov)
                ? cov.ToUpperInvariant()
                : string.Empty;
            if (cover is "CLR" or "SKC" or "NCD" or "CAVOK")
            {
                sawExplicitClear = true;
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

        if (sawExplicitClear && !low.HasValue && !mid.HasValue && !high.HasValue)
            return (0.0, 0.0, 0.0);

        if (low.HasValue || mid.HasValue || high.HasValue)
            return (low ?? 0.0, mid ?? 0.0, high ?? 0.0);

        return (null, null, null);
    }

    private static double? ParseVisibilityMeters(JsonElement item)
    {
        if (!item.TryGetProperty("visib", out var visEl))
            return null;

        if (visEl.ValueKind == JsonValueKind.Number && visEl.TryGetDouble(out var milesNum))
            return Math.Max(0.0, milesNum * 1609.34);

        if (visEl.ValueKind == JsonValueKind.String)
        {
            var raw = visEl.GetString()?.Trim();
            if (string.IsNullOrEmpty(raw))
                return null;

            var clean = raw.ToUpperInvariant().TrimStart('M', 'P').TrimEnd('+');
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

                    return null;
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
                    return null;
                }
            }

            if (parsedAny)
                return Math.Max(0.0, totalMiles * 1609.34);
        }

        return null;
    }

    private static (
        double? Rain,
        double? Snow,
        double? Storm,
        double? Fog,
        double? Haze,
        double? Smoke,
        double? Dust
    ) DecodeWxString(string wx, double? visMeters)
    {
        double? rain = null;
        double? snow = null;
        double? storm = null;
        double? fog = null;
        double? haze = null;
        double? smoke = null;
        double? dust = null;

        var isHeavy = wx.Contains('+', StringComparison.Ordinal);
        var isLight = wx.Contains('-', StringComparison.Ordinal);

        if (wx.Contains("TS", StringComparison.Ordinal))
        {
            storm = wx.Contains("GR", StringComparison.Ordinal) || isHeavy ? 0.95 : 0.78;
            rain ??= 0.65;
        }

        if (wx.Contains("RA", StringComparison.Ordinal))
            rain = isHeavy ? 0.90 : (isLight ? 0.28 : 0.60);
        else if (wx.Contains("DZ", StringComparison.Ordinal))
            rain = 0.25;
        else if (string.IsNullOrEmpty(wx))
            rain = 0.0;

        if (
            wx.Contains("SN", StringComparison.Ordinal)
            || wx.Contains("SG", StringComparison.Ordinal)
        )
            snow = isHeavy ? 0.85 : (isLight ? 0.30 : 0.60);
        else if (string.IsNullOrEmpty(wx))
            snow = 0.0;

        if (wx.Contains("FG", StringComparison.Ordinal))
            fog = 0.85;
        else if (wx.Contains("BR", StringComparison.Ordinal))
            fog = 0.42;

        if (visMeters.HasValue)
        {
            var fogVis = Math.Clamp((4000.0 - visMeters.Value) / 3800.0, 0.0, 1.0);
            fog = Math.Max(fog ?? 0.0, fogVis);
            if (
                visMeters.Value >= 4000.0
                && visMeters.Value < 12000.0
                && !wx.Contains("RA", StringComparison.Ordinal)
            )
                haze = Math.Clamp((12000.0 - visMeters.Value) / 12000.0, 0.0, 0.45);
        }

        if (wx.Contains("HZ", StringComparison.Ordinal))
            haze = Math.Max(haze ?? 0.0, 0.55);

        if (wx.Contains("FU", StringComparison.Ordinal))
            smoke = 0.75;

        if (
            wx.Contains("DU", StringComparison.Ordinal)
            || wx.Contains("SA", StringComparison.Ordinal)
        )
            dust = 0.78;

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
