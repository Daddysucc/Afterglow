using System;
using System.IO;
using System.IO.Compression;
using System.Threading;

namespace Afterglow.Core;

/// <summary>
/// Artificial skyglow worked out from measured night lights: a built-in grid of the
/// Earth Observation Group's yearly VIIRS Nighttime Lights (VNL v2.2, 2025, average with fires,
/// aurora and unlit background masked out), downsampled to 0.025° (2-3 km) and log-encoded. Each lit cell within 150 km
/// adds to the sky above, fading with distance (Walker's law, d^-2.5) and, in fog or mist, with
/// the murk in between. Blended conservatively with live NO2 plumes.
/// </summary>
/// <remarks>
/// This product was made utilizing VIIRS Nighttime Lights (VNL) data produced by the Earth
/// Observation Group, Payne Institute for Public Policy, Colorado School of Mines (CC BY 4.0;
/// downsampled from 15 arc-seconds to 0.025° and log-encoded).
/// </remarks>
public static class LightPollutionCatalog
{
    private const double DegToRad = Math.PI / 180.0;
    private const double KmPerDegree = 111.195;
    private const double RangeKm = 150.0;

    // Distance (km) that keeps a lit cell's own light finite, about the size of a cell
    private const double NearKm = 3.0;

    // Sets how the summed light maps to the 0-1 glow the sky is drawn with: downtown in a
    // large city (e.g. Seattle) comes out near 0.9, as the sky was tuned for
    private const double GlowScale = 31.2;

    private static readonly Lock WindowLock = new();
    private static NightLightsWindow? _window;

    /// <summary>
    /// The light from nearby cities and towns, from 0.01 (none) to 1.
    /// </summary>
    /// <param name="visibilityKm">How far one can see, if it's less than 10 km (in fog, mist
    /// or falling snow): light then fades along its path through the murk, so distant lights
    /// count for less. From 10 km up, nothing is faded.</param>
    /// <param name="fogLayerKm">How deep the fog or mist is. Light from afar rises out of it, crosses
    /// above it and comes back down through it near the viewer, so the fading is capped at that
    /// path (up and down at a low angle, 15°): thin fog dims distant lights less than deep fog.</param>
    public static double EstimateBaseline(
        GeoLocation location,
        double elevationMeters = 0.0,
        double? visibilityKm = null,
        double fogLayerKm = 0.2
    )
    {
        if (!location.IsValid)
            return 0.15;

        var window = GetWindow(location);
        if (window is null)
            return 0.15;

        var fogExtinctionPerKm =
            visibilityKm is > 0.0 and var vis && vis < 10.0
                ? 3.912 * (1.0 / vis - 1.0 / 10.0)
                : 0.0;
        var fogPathCapKm = 2.0 * Math.Max(0.0, fogLayerKm) / Math.Sin(15.0 * DegToRad);

        var cosLat = Math.Cos(location.Latitude * DegToRad);
        var colSpan =
            (int)Math.Ceiling(RangeKm / (KmPerDegree * Math.Max(0.05, cosLat) * window.CellDegrees))
            + 1;
        var centerCol = (int)
            Math.Floor(
                WrapDeltaDeg(location.Longitude - window.LeftLongitude - 180.0) / window.CellDegrees
                    + window.Columns / 2.0
            );
        var sum = 0.0;
        for (var row = 0; row < window.Rows; row++)
        {
            var cellLat = window.TopLatitude - (row + 0.5) * window.CellDegrees;
            var dyKm = (cellLat - location.Latitude) * KmPerDegree;
            if (Math.Abs(dyKm) > RangeKm)
                continue;

            var cellAreaKm2 =
                Math.Pow(window.CellDegrees * KmPerDegree, 2.0) * Math.Cos(cellLat * DegToRad);
            // (a cell's light is spread across it: on average about 0.38 of its width away from a
            // point within it, so the cell one is in doesn't count as if it were all right there)
            var cellMeanDistanceKm = 0.38 * Math.Sqrt(cellAreaKm2);
            for (var offset = -colSpan; offset <= colSpan; offset++)
            {
                var col = ((centerCol + offset) % window.Columns + window.Columns) % window.Columns;
                var code = window.Codes[row * window.Columns + col];
                if (code == 0)
                    continue;

                var cellLon = window.LeftLongitude + (col + 0.5) * window.CellDegrees;
                var dxKm = WrapDeltaDeg(cellLon - location.Longitude) * KmPerDegree * cosLat;
                var distKm = Math.Max(Math.Sqrt(dxKm * dxKm + dyKm * dyKm), cellMeanDistanceKm);
                if (distKm > RangeKm)
                    continue;

                var radiance = Math.Pow(2.0, code / window.StepsPerDoubling) - 1.0;
                var light = radiance * cellAreaKm2 * Math.Pow(distKm + NearKm, -2.5);
                if (fogExtinctionPerKm > 0.0)
                    light *= Math.Exp(-fogExtinctionPerKm * Math.Min(distKm, fogPathCapKm));
                sum += light;
            }
        }

        var combined = Math.Max(0.01, 1.0 - Math.Exp(-sum / GlowScale));

        // High mountain observatories sit above much of the valley haze that scatters upward light
        var elevScale = Math.Exp(-Math.Max(0.0, elevationMeters - 1000.0) / 4800.0);
        return Math.Clamp(combined * elevScale, 0.01, 1.0);
    }

    // The cells within range of the location, read from the built-in grid when the location moves
    // away from the last ones (rather than keeping the whole world in memory)
    private static NightLightsWindow? GetWindow(GeoLocation location)
    {
        using (WindowLock.EnterScope())
        {
            if (_window is { } cached && cached.Covers(location))
                return cached;

            _window = NightLightsWindow.TryRead(location);
            return _window;
        }
    }

    private sealed class NightLightsWindow
    {
        public required double TopLatitude { get; init; }
        public required double LeftLongitude { get; init; }
        public required double CellDegrees { get; init; }
        public required double StepsPerDoubling { get; init; }
        public required int Rows { get; init; }
        public required int Columns { get; init; }
        public required byte[] Codes { get; init; }
        public required GeoLocation Center { get; init; }

        // Reused while the location stays within a few km of where it was read for
        public bool Covers(GeoLocation location) =>
            Math.Abs(location.Latitude - Center.Latitude) < 0.05
            && Math.Abs(WrapDeltaDeg(location.Longitude - Center.Longitude)) < 0.05;

        public static NightLightsWindow? TryRead(GeoLocation location)
        {
            try
            {
                using var resource =
                    typeof(LightPollutionCatalog).Assembly.GetManifestResourceStream(
                        "Afterglow.Core.Data.NightLights.bin.gz"
                    );
                if (resource is null)
                    return null;

                using var gzip = new GZipStream(resource, CompressionMode.Decompress);
                using var reader = new BinaryReader(gzip);
                if (reader.ReadUInt32() != 0x4C4E4741) // "AGNL"
                    return null;

                _ = reader.ReadUInt16(); // version
                var width = reader.ReadUInt16();
                var height = reader.ReadUInt16();
                var cellDegrees = reader.ReadInt32() / 10000.0;
                var top = reader.ReadInt32() / 10000.0;
                var left = reader.ReadInt32() / 10000.0;
                var steps = (double)reader.ReadUInt16();

                // The rows within range (the grid covers 75°N to 65°S, where nearly everyone lives)
                var spanRows = (int)Math.Ceiling(RangeKm / KmPerDegree / cellDegrees) + 3;
                var centerRow = (int)Math.Floor((top - location.Latitude) / cellDegrees);
                var firstRow = Math.Clamp(centerRow - spanRows, 0, height);
                var lastRow = Math.Clamp(centerRow + spanRows + 1, 0, height);
                if (lastRow <= firstRow)
                    return Empty(location, top, left, cellDegrees, steps);

                // All columns of those rows, so that the 180th meridian needs no special case
                var skip = (long)firstRow * width;
                var buffer = new byte[width];
                for (long done = 0; done < skip; done += width)
                    gzip.ReadExactly(buffer);

                var rows = lastRow - firstRow;
                var codes = new byte[rows * width];
                gzip.ReadExactly(codes);

                return new NightLightsWindow
                {
                    TopLatitude = top - firstRow * cellDegrees,
                    LeftLongitude = left,
                    CellDegrees = cellDegrees,
                    StepsPerDoubling = steps,
                    Rows = rows,
                    Columns = width,
                    Codes = codes,
                    Center = location,
                };
            }
            catch (Exception ex) when (ex is IOException or InvalidDataException)
            {
                return null;
            }
        }

        private static NightLightsWindow Empty(
            GeoLocation location,
            double top,
            double left,
            double cellDegrees,
            double steps
        ) =>
            new()
            {
                TopLatitude = top,
                LeftLongitude = left,
                CellDegrees = cellDegrees,
                StepsPerDoubling = steps,
                Rows = 0,
                Columns = 0,
                Codes = [],
                Center = location,
            };
    }

    /// <summary>
    /// Nudges the measured skyglow with live NO2 (a sign of traffic and haze over a city), never
    /// below most of what's measured, so windy nights blowing NO2 away don't make cities look rural.
    /// </summary>
    public static double CombineWithNo2(double geoBaseline, double no2UgM3, bool hasNo2)
    {
        var baseline = Math.Clamp(geoBaseline, 0.01, 1.0);
        if (!hasNo2)
            return baseline;

        var no2Proxy = Math.Clamp((no2UgM3 - 2.0) / 36.0, 0.0, 1.0);
        var blended = baseline * 0.78 + no2Proxy * 0.22;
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
