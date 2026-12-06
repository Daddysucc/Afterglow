using System;

namespace Afterglow.Core;

/// <summary>
/// Embedded wind-independent baseline artificial skyglow model built from global
/// metropolitan centers (~160 cities), blended conservatively with live NO2 plumes.
/// </summary>
public static class LightPollutionCatalog
{
    private const double DegToRad = Math.PI / 180.0;
    private const double EarthRadiusKm = 6371.0;

    private readonly record struct CityLightSource(
        double Lat,
        double Lon,
        double RadiusKm,
        double Peak
    );

    private static readonly CityLightSource[] Cities =
    [
        // Pacific Northwest & Alaska
        new(47.6062, -122.3321, 42, 0.92), // Seattle
        new(47.2529, -122.4443, 24, 0.72), // Tacoma
        new(47.6101, -122.2015, 25, 0.78), // Bellevue / Eastside
        new(47.9790, -122.2021, 18, 0.60), // Everett
        new(47.5673, -122.6326, 12, 0.44), // Bremerton / Kitsap
        new(47.6588, -117.4260, 22, 0.70), // Spokane
        new(45.5152, -122.6784, 34, 0.86), // Portland
        new(44.0521, -123.0868, 16, 0.56), // Eugene
        new(49.2827, -123.1207, 36, 0.88), // Vancouver BC
        new(48.4284, -123.3656, 16, 0.60), // Victoria BC
        new(61.2181, -149.9003, 20, 0.66), // Anchorage
        new(64.8378, -147.7164, 14, 0.52), // Fairbanks
        new(21.3069, -157.8583, 24, 0.76), // Honolulu
        // US West & Mountain
        new(37.7749, -122.4194, 48, 0.94), // San Francisco
        new(37.3382, -121.8863, 38, 0.90), // San Jose
        new(38.5816, -121.4944, 30, 0.82), // Sacramento
        new(34.0522, -118.2437, 75, 0.98), // Los Angeles
        new(32.7157, -117.1611, 36, 0.88), // San Diego
        new(33.4484, -112.0740, 52, 0.92), // Phoenix
        new(32.2226, -110.9747, 26, 0.76), // Tucson
        new(36.1699, -115.1398, 36, 0.95), // Las Vegas
        new(40.7608, -111.8910, 32, 0.84), // Salt Lake City
        new(39.7392, -104.9903, 44, 0.90), // Denver
        new(38.8339, -104.8214, 22, 0.72), // Colorado Springs
        new(35.0844, -106.6504, 24, 0.74), // Albuquerque
        new(43.6150, -116.2023, 20, 0.68), // Boise
        // US Central & South
        new(32.7767, -96.7970, 58, 0.95), // Dallas-Fort Worth
        new(29.7604, -95.3698, 60, 0.96), // Houston
        new(30.2672, -97.7431, 34, 0.86), // Austin
        new(29.4241, -98.4936, 36, 0.86), // San Antonio
        new(35.4676, -97.5164, 28, 0.78), // Oklahoma City
        new(39.0997, -94.5786, 32, 0.82), // Kansas City
        new(38.6270, -90.1994, 34, 0.84), // St. Louis
        new(41.8781, -87.6298, 62, 0.96), // Chicago
        new(44.9778, -93.2650, 38, 0.88), // Minneapolis-St Paul
        new(43.0389, -87.9065, 28, 0.80), // Milwaukee
        new(42.3314, -83.0458, 44, 0.90), // Detroit
        new(39.7684, -86.1581, 32, 0.82), // Indianapolis
        new(39.9612, -82.9988, 32, 0.84), // Columbus
        new(39.1031, -84.5120, 28, 0.80), // Cincinnati
        new(41.4993, -81.6944, 32, 0.84), // Cleveland
        new(36.1627, -86.7816, 30, 0.82), // Nashville
        new(35.1495, -90.0490, 28, 0.80), // Memphis
        new(29.9511, -90.0715, 26, 0.78), // New Orleans
        // US East & Canada & Mexico
        new(25.7617, -80.1918, 44, 0.94), // Miami
        new(28.5383, -81.3792, 34, 0.86), // Orlando
        new(27.9506, -82.4572, 36, 0.88), // Tampa
        new(30.3322, -81.6557, 28, 0.78), // Jacksonville
        new(33.7490, -84.3880, 48, 0.92), // Atlanta
        new(35.2271, -80.8431, 30, 0.82), // Charlotte
        new(35.7796, -78.6382, 26, 0.78), // Raleigh
        new(38.9072, -77.0369, 48, 0.94), // Washington DC
        new(39.2904, -76.6122, 34, 0.88), // Baltimore
        new(39.9526, -75.1652, 46, 0.93), // Philadelphia
        new(40.7128, -74.0060, 72, 0.98), // New York City
        new(42.3601, -71.0589, 44, 0.92), // Boston
        new(40.4406, -79.9959, 30, 0.82), // Pittsburgh
        new(43.6532, -79.3832, 50, 0.94), // Toronto
        new(45.5017, -73.5673, 40, 0.90), // Montreal
        new(45.4215, -75.6972, 24, 0.76), // Ottawa
        new(51.0447, -114.0719, 28, 0.80), // Calgary
        new(53.5461, -113.4938, 26, 0.78), // Edmonton
        new(19.4326, -99.1332, 68, 0.98), // Mexico City
        new(20.6597, -103.3496, 36, 0.88), // Guadalajara
        new(25.6866, -100.3161, 36, 0.88), // Monterrey
        // South America
        new(-23.5505, -46.6333, 68, 0.98), // Sao Paulo
        new(-22.9068, -43.1729, 46, 0.92), // Rio de Janeiro
        new(-19.9167, -43.9345, 34, 0.86), // Belo Horizonte
        new(-15.7975, -47.8919, 30, 0.82), // Brasilia
        new(-34.6037, -58.3816, 56, 0.96), // Buenos Aires
        new(-33.4489, -70.6693, 38, 0.90), // Santiago
        new(4.7110, -74.0721, 38, 0.90), // Bogota
        new(-12.0464, -77.0428, 40, 0.90), // Lima
        new(10.4806, -66.9036, 28, 0.80), // Caracas
        // Europe
        new(51.5074, -0.1278, 62, 0.96), // London
        new(53.4808, -2.2426, 38, 0.90), // Manchester
        new(52.4862, -1.8904, 34, 0.88), // Birmingham
        new(55.8642, -4.2518, 26, 0.80), // Glasgow
        new(53.3498, -6.2603, 24, 0.80), // Dublin
        new(48.8566, 2.3522, 58, 0.96), // Paris
        new(45.7640, 4.8357, 28, 0.82), // Lyon
        new(43.2965, 5.3698, 26, 0.80), // Marseille
        new(50.8503, 4.3517, 36, 0.90), // Brussels
        new(52.3676, 4.9041, 38, 0.92), // Amsterdam
        new(51.9244, 4.4777, 30, 0.88), // Rotterdam
        new(52.5200, 13.4050, 44, 0.90), // Berlin
        new(53.5511, 9.9937, 30, 0.84), // Hamburg
        new(50.1109, 8.6821, 32, 0.86), // Frankfurt
        new(51.2277, 6.7735, 36, 0.90), // Dusseldorf / Ruhr
        new(48.1351, 11.5820, 32, 0.86), // Munich
        new(47.3769, 8.5417, 24, 0.78), // Zurich
        new(48.2082, 16.3738, 32, 0.86), // Vienna
        new(50.0755, 14.4378, 26, 0.80), // Prague
        new(52.2297, 21.0122, 32, 0.86), // Warsaw
        new(47.4979, 19.0402, 28, 0.82), // Budapest
        new(44.4268, 26.1025, 28, 0.84), // Bucharest
        new(40.4168, -3.7038, 42, 0.92), // Madrid
        new(41.3874, 2.1686, 34, 0.90), // Barcelona
        new(38.7223, -9.1393, 28, 0.84), // Lisbon
        new(45.4642, 9.1900, 42, 0.92), // Milan
        new(41.9028, 12.4964, 38, 0.90), // Rome
        new(40.8518, 14.2681, 30, 0.86), // Naples
        new(37.9838, 23.7275, 34, 0.88), // Athens
        new(55.6761, 12.5683, 26, 0.82), // Copenhagen
        new(59.3293, 18.0686, 28, 0.82), // Stockholm
        new(59.9139, 10.7522, 22, 0.76), // Oslo
        new(60.1699, 24.9384, 24, 0.78), // Helsinki
        new(41.0082, 28.9784, 52, 0.95), // Istanbul
        new(39.9334, 32.8597, 34, 0.86), // Ankara
        new(55.7558, 37.6173, 66, 0.97), // Moscow
        new(59.9311, 30.3609, 40, 0.90), // St. Petersburg
        new(50.4501, 30.5234, 34, 0.86), // Kyiv
        // Middle East & Africa
        new(30.0444, 31.2357, 56, 0.96), // Cairo
        new(32.0853, 34.7818, 30, 0.88), // Tel Aviv
        new(24.7136, 46.6753, 44, 0.94), // Riyadh
        new(25.2048, 55.2708, 42, 0.95), // Dubai
        new(25.2854, 51.5310, 28, 0.88), // Doha
        new(35.6892, 51.3890, 48, 0.94), // Tehran
        new(33.3152, 44.3661, 36, 0.88), // Baghdad
        new(33.5731, -7.5898, 32, 0.84), // Casablanca
        new(36.7538, 3.0588, 28, 0.82), // Algiers
        new(6.5244, 3.3792, 42, 0.88), // Lagos
        new(-1.2921, 36.8219, 28, 0.80), // Nairobi
        new(-26.2041, 28.0473, 44, 0.90), // Johannesburg
        new(-33.9249, 18.4241, 28, 0.84), // Cape Town
        new(9.0320, 38.7469, 24, 0.76), // Addis Ababa
        // Asia & Oceania
        new(28.6139, 77.2090, 62, 0.96), // Delhi
        new(19.0760, 72.8777, 54, 0.96), // Mumbai
        new(12.9716, 77.5946, 42, 0.92), // Bengaluru
        new(17.3850, 78.4867, 38, 0.90), // Hyderabad
        new(13.0827, 80.2707, 34, 0.88), // Chennai
        new(22.5726, 88.3639, 44, 0.92), // Kolkata
        new(24.8607, 67.0011, 44, 0.90), // Karachi
        new(31.5204, 74.3587, 36, 0.88), // Lahore
        new(23.8103, 90.4125, 38, 0.88), // Dhaka
        new(13.7563, 100.5018, 52, 0.95), // Bangkok
        new(10.8231, 106.6297, 38, 0.90), // Ho Chi Minh City
        new(21.0278, 105.8342, 34, 0.88), // Hanoi
        new(3.1390, 101.6869, 38, 0.92), // Kuala Lumpur
        new(1.3521, 103.8198, 36, 0.95), // Singapore
        new(-6.2088, 106.8456, 56, 0.95), // Jakarta
        new(14.5995, 120.9842, 46, 0.94), // Manila
        new(39.9042, 116.4074, 68, 0.97), // Beijing
        new(31.2304, 121.4737, 68, 0.98), // Shanghai
        new(23.1291, 113.2644, 60, 0.96), // Guangzhou
        new(22.5431, 114.0579, 52, 0.96), // Shenzhen
        new(22.3193, 114.1694, 40, 0.96), // Hong Kong
        new(30.5728, 104.0668, 46, 0.92), // Chengdu
        new(30.5928, 114.3055, 44, 0.92), // Wuhan
        new(25.0330, 121.5654, 34, 0.92), // Taipei
        new(37.5665, 126.9780, 56, 0.97), // Seoul
        new(35.1796, 129.0756, 30, 0.86), // Busan
        new(35.6762, 139.6503, 74, 0.98), // Tokyo
        new(34.6937, 135.5023, 50, 0.95), // Osaka
        new(35.1815, 136.9066, 36, 0.88), // Nagoya
        new(43.0618, 141.3545, 24, 0.78), // Sapporo
        new(-33.8688, 151.2093, 44, 0.92), // Sydney
        new(-37.8136, 144.9631, 44, 0.92), // Melbourne
        new(-27.4705, 153.0260, 30, 0.84), // Brisbane
        new(-31.9523, 115.8613, 28, 0.82), // Perth
        new(-36.8485, 174.7633, 28, 0.82), // Auckland
    ];

    /// <summary>
    /// Returns a wind-independent geographic urban skyglow baseline [0.01..1.0].
    /// </summary>
    /// <param name="visibilityKm">How far one can see, if it's less than 10 km (in fog, mist
    /// or falling snow): each city's light then fades with its distance, as it would across the
    /// murk, so only nearby lights count. From 10 km up, no city is faded.</param>
    public static double EstimateBaseline(
        GeoLocation location,
        double elevationMeters = 0.0,
        double? visibilityKm = null
    )
    {
        if (!location.IsValid)
            return 0.15;

        var lat1 = location.Latitude * DegToRad;
        var cosLat = Math.Cos(lat1);
        var combined = 0.01;

        for (var i = 0; i < Cities.Length; i++)
        {
            var c = Cities[i];
            var dLatKm = (c.Lat - location.Latitude) * DegToRad * EarthRadiusKm;
            var dLonKm =
                WrapDeltaDeg(c.Lon - location.Longitude) * DegToRad * EarthRadiusKm * cosLat;
            var distSq = dLatKm * dLatKm + dLonKm * dLonKm;
            var maxRangeKm = c.RadiusKm * 3.5;
            if (distSq > maxRangeKm * maxRangeKm)
                continue;

            var distKm = Math.Sqrt(distSq);
            var contrib = c.Peak * Math.Exp(-Math.Pow(distKm / c.RadiusKm, 1.55));
            // (Koschmieder extinction past what clear air already dims, across the distance to the
            // city's lit edge, as the light within it is all around)
            if (visibilityKm is > 0.0 and var vis && vis < 10.0)
                contrib *= Math.Exp(
                    -3.912 * Math.Max(0.0, distKm - c.RadiusKm * 0.3) * (1.0 / vis - 1.0 / 10.0)
                );
            combined = 1.0 - (1.0 - combined) * (1.0 - contrib);
        }

        // High mountain observatories sit above much of the valley haze that scatters upward light
        var elevScale = Math.Exp(-Math.Max(0.0, elevationMeters - 1000.0) / 4800.0);
        return Math.Clamp(combined * elevScale, 0.01, 1.0);
    }

    /// <summary>
    /// Anchors light pollution to geographic urban skyglow so windy nights blowing NO2
    /// away never make major metropolitan areas look artificially rural.
    /// </summary>
    public static double CombineWithNo2(double geoBaseline, double no2UgM3, bool hasNo2)
    {
        var baseline = Math.Clamp(geoBaseline, 0.01, 1.0);
        if (!hasNo2)
            return baseline;

        var no2Proxy = Math.Clamp((no2UgM3 - 2.0) / 36.0, 0.0, 1.0);
        var blended = baseline * 0.78 + no2Proxy * 0.22;
        if (baseline < 0.15)
            blended = Math.Max(blended, no2Proxy * 0.72);
        return Math.Clamp(Math.Max(blended, baseline * 0.65), 0.01, 1.0);
    }

    private static double WrapDeltaDeg(double d)
    {
        while (d > 180.0)
            d -= 360.0;
        while (d < -180.0)
            d += 360.0;
        return d;
    }
}
