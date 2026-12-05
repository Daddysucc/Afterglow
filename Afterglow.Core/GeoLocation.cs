using System;
using System.Globalization;
using System.Linq;
using System.Net.Http;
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

    public static async Task<GeoLocation> GetCurrentAsync() =>
        (await GetCurrentWithNameAsync()).Location;

    /// <summary>
    /// Finds roughly where this computer is from its IP address, along with the name of the town
    /// or city there (if the service knows it).
    /// </summary>
    public static async Task<(GeoLocation Location, string? Name)> GetCurrentWithNameAsync()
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
                return (candidate, GetString(httpsJson, "city"));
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

        return (fallback, GetString(json, "city"));
    }

    public static async Task<GeoLocation> SearchAsync(string query) =>
        (await SearchWithNameAsync(query)).Location;

    /// <summary>
    /// Finds a place by its name or address, along with a short name for it (e.g. "Seattle" for
    /// "Seattle, WA").
    /// </summary>
    /// <param name="query">The place's name or address.</param>
    /// <param name="language">
    /// The language to name the place in (an IETF tag, e.g. "fr"), or null for the user's own.
    /// Without one, places are named in their local language (e.g. "東京都" for Tokyo).
    /// </param>
    public static async Task<(GeoLocation Location, string? Name)> SearchWithNameAsync(
        string query,
        string? language = null
    )
    {
        var queryEncoded = Uri.EscapeDataString(query);

        using var cts = new CancellationTokenSource(TimeSpan.FromSeconds(12));
        var url =
            $"https://nominatim.openstreetmap.org/search?q={queryEncoded}&format=json&addressdetails=1&limit=1";

        using var request = new HttpRequestMessage(HttpMethod.Get, url);
        language ??= CultureInfo.CurrentUICulture.Name;
        if (!string.IsNullOrWhiteSpace(language))
            request.Headers.AcceptLanguage.TryParseAdd(language);
        // (English for places without a name in that language, rather than the local one)
        request.Headers.AcceptLanguage.TryParseAdd("en;q=0.5");

        using var response = await Http.Client.SendAsync(request, cts.Token);
        response.EnsureSuccessStatusCode();
        await using var stream = await response.Content.ReadAsStreamAsync(cts.Token);
        using var document = await System.Text.Json.JsonDocument.ParseAsync(
            stream,
            cancellationToken: cts.Token
        );
        var json = document.RootElement;

        var firstLocationJson = json.EnumerateArray().FirstOrDefault();
        if (firstLocationJson.ValueKind != System.Text.Json.JsonValueKind.Object)
            throw new InvalidOperationException("Location not found.");

        var latitude = firstLocationJson.GetProperty("lat").GetDoubleCoerced();
        var longitude = firstLocationJson.GetProperty("lon").GetDoubleCoerced();

        var result = new GeoLocation(latitude, longitude);
        if (!result.IsValid)
            throw new InvalidOperationException("Location not found.");

        return (result, GetPlaceName(firstLocationJson));
    }

    // The most specific of these that a place's address has is what it's called
    private static readonly string[] PlaceNameFields =
    [
        "city",
        "town",
        "village",
        "hamlet",
        "suburb",
        "municipality",
    ];

    // ...or, for a place that isn't in a town (e.g. Tokyo, which is a prefecture, or a whole
    // region), its own name, or failing that the widest of these that it's in
    private static readonly string[] RegionNameFields = ["county", "state", "province", "country"];

    /// <summary>
    /// A short name for a place found by searching (its town or city, rather than the whole
    /// address), or null if it has none.
    /// </summary>
    public static string? GetPlaceName(System.Text.Json.JsonElement place)
    {
        if (
            place.TryGetProperty("address", out var address)
            && address.ValueKind == System.Text.Json.JsonValueKind.Object
        )
        {
            foreach (var field in PlaceNameFields)
            {
                if (GetString(address, field) is { } name)
                    return name;
            }
        }

        if (GetString(place, "name") is { } placeName)
            return placeName;

        if (
            place.TryGetProperty("address", out var regionAddress)
            && regionAddress.ValueKind == System.Text.Json.JsonValueKind.Object
        )
        {
            foreach (var field in RegionNameFields)
            {
                if (GetString(regionAddress, field) is { } name)
                    return name;
            }
        }

        // (e.g. "Seattle, King County, Washington, United States")
        return GetString(place, "display_name")?.Split(',')[0].Trim() is { Length: > 0 } first
            ? first
            : null;
    }

    private static string? GetString(System.Text.Json.JsonElement json, string property) =>
        json.TryGetProperty(property, out var value)
        && value.ValueKind == System.Text.Json.JsonValueKind.String
        && value.GetString()?.Trim() is { Length: > 0 } text
            ? text
            : null;
}
