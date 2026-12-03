using System;
using System.Globalization;
using System.Linq;
using System.Text.RegularExpressions;
using System.Threading;
using System.Threading.Tasks;
using Afterglow.Core.Utils;
using PowerKit.Json.Extensions;

namespace Afterglow.Core;

public readonly partial record struct GeoLocation(double Latitude, double Longitude)
{
    /// <summary>
    /// Whether the coordinates exist on Earth: latitude within ±90°, and longitude within ±180°.
    /// </summary>
    public bool IsValid =>
        double.IsFinite(Latitude)
        && double.IsFinite(Longitude)
        && Math.Abs(Latitude) <= 90
        && Math.Abs(Longitude) <= 180;

    public override string ToString() =>
        $"{Latitude.ToString(CultureInfo.InvariantCulture)}, {Longitude.ToString(CultureInfo.InvariantCulture)}";
}

public partial record struct GeoLocation
{
    private static GeoLocation? TryParseSigned(string value)
    {
        const NumberStyles numberStyles =
            NumberStyles.AllowDecimalPoint | NumberStyles.AllowLeadingSign;

        // 41.25, -120.9762
        var match = Regex.Match(
            value,
            @"^([\+\-]?\d+(?:\.\d+)?)\s*[,\s]\s*([\+\-]?\d+(?:\.\d+)?)$"
        );

        if (
            match.Success
            && double.TryParse(
                match.Groups[1].Value,
                numberStyles,
                CultureInfo.InvariantCulture,
                out var lat
            )
            && double.TryParse(
                match.Groups[2].Value,
                numberStyles,
                CultureInfo.InvariantCulture,
                out var lng
            )
        )
        {
            return new GeoLocation(lat, lng);
        }

        return null;
    }

    private static GeoLocation? TryParseSuffixed(string value)
    {
        const NumberStyles numberStyles =
            NumberStyles.AllowDecimalPoint | NumberStyles.AllowLeadingSign;

        // 41.25°N, 120.9762°W
        // 41.25N, 120.9762W
        // 41.25 N, 120.9762 W
        var match = Regex.Match(
            value,
            @"^(\d+(?:\.\d+)?)\s*°?\s*([NS])\s*[,\s]\s*(\d+(?:\.\d+)?)\s*°?\s*([EW])$",
            RegexOptions.IgnoreCase
        );

        if (
            match.Success
            && double.TryParse(
                match.Groups[1].Value,
                numberStyles,
                CultureInfo.InvariantCulture,
                out var lat
            )
            && double.TryParse(
                match.Groups[3].Value,
                numberStyles,
                CultureInfo.InvariantCulture,
                out var lng
            )
        )
        {
            var latSign = match.Groups[2].Value.Equals("N", StringComparison.OrdinalIgnoreCase)
                ? 1
                : -1;
            var lngSign = match.Groups[4].Value.Equals("E", StringComparison.OrdinalIgnoreCase)
                ? 1
                : -1;

            return new GeoLocation(lat * latSign, lng * lngSign);
        }

        return null;
    }

    public static GeoLocation? TryParse(string? value)
    {
        if (string.IsNullOrWhiteSpace(value))
            return null;

        value = value.Trim();

        // Coordinates out of range are rejected, so that the input is treated as a place to
        // search for instead (and never produces meaningless sunrise and sunset times)
        return (TryParseSigned(value) ?? TryParseSuffixed(value)) is { IsValid: true } location
            ? location
            : null;
    }

    public static async Task<GeoLocation> GetCurrentAsync()
    {
        try
        {
            using var cts = new CancellationTokenSource(TimeSpan.FromSeconds(10));
            const string httpsUrl = "https://get.geojs.io/v1/ip/geo.json";
            var httpsJson = await Http.Client.GetJsonAsync(httpsUrl, cts.Token);
            var lat = httpsJson.GetProperty("latitude").GetDoubleCoerced();
            var lon = httpsJson.GetProperty("longitude").GetDoubleCoerced();
            var candidate = new GeoLocation(lat, lon);
            if (candidate.IsValid)
                return candidate;
        }
        catch (Exception) { }

        // Fallback if the HTTPS provider is unreachable or rate-limited
        using var fallbackCts = new CancellationTokenSource(TimeSpan.FromSeconds(10));
        const string url = "http://ip-api.com/json";
        var json = await Http.Client.GetJsonAsync(url, fallbackCts.Token);

        var latitude = json.GetProperty("lat").GetDouble();
        var longitude = json.GetProperty("lon").GetDouble();

        var fallback = new GeoLocation(latitude, longitude);
        if (!fallback.IsValid)
            throw new InvalidOperationException("Location could not be determined.");

        return fallback;
    }

    public static async Task<GeoLocation> SearchAsync(string query)
    {
        var queryEncoded = Uri.EscapeDataString(query);

        using var cts = new CancellationTokenSource(TimeSpan.FromSeconds(12));
        var url = $"https://nominatim.openstreetmap.org/search?q={queryEncoded}&format=json";
        var json = await Http.Client.GetJsonAsync(url, cts.Token);

        var firstLocationJson = json.EnumerateArray().FirstOrDefault();
        if (firstLocationJson.ValueKind != System.Text.Json.JsonValueKind.Object)
            throw new InvalidOperationException("Location not found.");

        var latitude = firstLocationJson.GetProperty("lat").GetDoubleCoerced();
        var longitude = firstLocationJson.GetProperty("lon").GetDoubleCoerced();

        var result = new GeoLocation(latitude, longitude);
        if (!result.IsValid)
            throw new InvalidOperationException("Location not found.");

        return result;
    }
}
