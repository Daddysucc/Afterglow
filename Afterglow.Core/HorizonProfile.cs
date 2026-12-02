using System;
using System.Globalization;
using System.IO;
using System.Text;
using System.Text.Json;
using System.Text.Json.Serialization;

namespace Afterglow.Core;

/// <summary>
/// 8-bearing (every 45 deg) topographic horizon obstruction profile derived from Open-Meteo Elevation
/// DEM data with Earth curvature and standard atmospheric refraction correction.
/// </summary>
public sealed class HorizonProfile
{
    private const double DegToRad = Math.PI / 180.0;
    private const double EarthRadiusM = 6_371_000.0;
    private static readonly double[] DistancesKm = [15.0, 40.0, 80.0];

    public HorizonProfile(GeoLocation location, double observerElevationM, double[] ridgeAnglesDeg)
    {
        Location = location;
        ObserverElevationM = observerElevationM;
        RidgeAnglesDeg = ridgeAnglesDeg.Length == 8 ? [.. ridgeAnglesDeg] : new double[8];
    }

    public GeoLocation Location { get; }
    public double ObserverElevationM { get; }
    public double[] RidgeAnglesDeg { get; }

    public bool IsNear(GeoLocation other, double maxKm = 2.0)
    {
        var dLat = (other.Latitude - Location.Latitude) * DegToRad * 6371.0;
        var dLon =
            (other.Longitude - Location.Longitude)
            * DegToRad
            * 6371.0
            * Math.Cos(Location.Latitude * DegToRad);
        return Math.Sqrt(dLat * dLat + dLon * dLon) <= maxKm;
    }

    public double GetRidgeAngleAt(double azimuthDeg)
    {
        if (RidgeAnglesDeg.Length != 8)
            return 0.0;

        var az = (azimuthDeg % 360.0 + 360.0) % 360.0;
        var sector = az / 45.0;
        var i0 = (int)Math.Floor(sector) % 8;
        var i1 = (i0 + 1) % 8;
        var frac = sector - Math.Floor(sector);
        return RidgeAnglesDeg[i0] + (RidgeAnglesDeg[i1] - RidgeAnglesDeg[i0]) * frac;
    }

    /// <summary>
    /// Builds a single 25-point batch query (observer + 8 bearings x 15/40/80 km) to Open-Meteo Elevation API.
    /// </summary>
    public static string BuildElevationUrl(GeoLocation location)
    {
        var lats = new StringBuilder(256);
        var lons = new StringBuilder(256);
        lats.Append(location.Latitude.ToString("F3", CultureInfo.InvariantCulture));
        lons.Append(location.Longitude.ToString("F3", CultureInfo.InvariantCulture));

        for (var b = 0; b < 8; b++)
        {
            var bearing = b * 45.0;
            foreach (var distKm in DistancesKm)
            {
                var pt = Astronomy.ComputeHorizonOffsetLatLon(location, bearing, distKm);
                lats.Append(',').Append(pt.Latitude.ToString("F3", CultureInfo.InvariantCulture));
                lons.Append(',').Append(pt.Longitude.ToString("F3", CultureInfo.InvariantCulture));
            }
        }

        return $"https://api.open-meteo.com/v1/elevation?latitude={lats}&longitude={lons}";
    }

    public static HorizonProfile? Parse(GeoLocation location, JsonElement root)
    {
        if (
            root.ValueKind != JsonValueKind.Object
            || !root.TryGetProperty("elevation", out var elevEl)
            || elevEl.ValueKind != JsonValueKind.Array
        )
            return null;

        if (elevEl.GetArrayLength() < 25)
            return null;

        var values = new double[25];
        var idx = 0;
        foreach (var item in elevEl.EnumerateArray())
        {
            if (idx >= 25)
                break;

            values[idx++] =
                item.ValueKind == JsonValueKind.Number
                && item.TryGetDouble(out var v)
                && double.IsFinite(v)
                    ? v
                    : 0.0;
        }

        var obsElev = values[0];
        var angles = new double[8];
        for (var b = 0; b < 8; b++)
        {
            var maxAngle = 0.0;
            for (var d = 0; d < DistancesKm.Length; d++)
            {
                var sampleElev = values[1 + b * DistancesKm.Length + d];
                var dMeters = DistancesKm[d] * 1000.0;
                // Earth curvature minus standard 0.13 atmospheric refraction coefficient
                var curvatureDropM = dMeters * dMeters / (2.0 * EarthRadiusM) * 0.87;
                var angleDeg =
                    Math.Atan2(sampleElev - obsElev - curvatureDropM, dMeters) * (180.0 / Math.PI);
                if (angleDeg > maxAngle)
                    maxAngle = angleDeg;
            }

            angles[b] = Math.Clamp(maxAngle, 0.0, 20.0);
        }

        return new HorizonProfile(location, obsElev, angles);
    }

    public void TrySave(string path)
    {
        var tmp = $"{path}.{Guid.NewGuid():N}.tmp";
        try
        {
            var dir = Path.GetDirectoryName(path);
            if (!string.IsNullOrEmpty(dir))
                Directory.CreateDirectory(dir);

            var dto = new PersistedHorizonProfile(
                Location.Latitude,
                Location.Longitude,
                ObserverElevationM,
                RidgeAnglesDeg
            );
            var json = JsonSerializer.Serialize(
                dto,
                HorizonProfileJsonContext.Default.PersistedHorizonProfile
            );
            File.WriteAllText(tmp, json);
            File.Move(tmp, path, true);
        }
        catch
        {
            try
            {
                if (File.Exists(tmp))
                    File.Delete(tmp);
            }
            catch
            {
                // Ignore temp cleanup errors
            }
        }
    }

    public static HorizonProfile? TryLoad(string path)
    {
        try
        {
            if (!File.Exists(path))
                return null;

            var json = File.ReadAllText(path);
            var dto = JsonSerializer.Deserialize(
                json,
                HorizonProfileJsonContext.Default.PersistedHorizonProfile
            );
            if (dto is null || dto.RidgeAnglesDeg is not { Length: 8 })
                return null;

            return new HorizonProfile(
                new GeoLocation(dto.Latitude, dto.Longitude),
                dto.ObserverElevationM,
                dto.RidgeAnglesDeg
            );
        }
        catch
        {
            return null;
        }
    }

    internal sealed record PersistedHorizonProfile(
        double Latitude,
        double Longitude,
        double ObserverElevationM,
        double[] RidgeAnglesDeg
    );
}

[JsonSourceGenerationOptions(WriteIndented = true)]
[JsonSerializable(typeof(HorizonProfile.PersistedHorizonProfile))]
internal sealed partial class HorizonProfileJsonContext : JsonSerializerContext;
