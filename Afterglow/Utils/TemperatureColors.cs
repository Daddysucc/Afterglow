using System;
using Avalonia;
using Avalonia.Media;

namespace Afterglow.Utils;

/// <summary>
/// Colors that stand for color temperatures in the interface: the accent color, which follows what
/// the screen shows (amber at night, blue in the day, the same language as the 24-hour cycle), and
/// the colors along temperature and brightness sliders.
/// </summary>
public static class TemperatureColors
{
    // Default range of the temperature sliders, whose track runs through these colors
    public const double TrackMinimum = 2500;
    public const double TrackMaximum = 6600;

    private static readonly (double Kelvin, Color Color)[] AccentStops =
    [
        (1900, Color.Parse("#D9662A")),
        (3000, Color.Parse("#E8873F")),
        (4000, Color.Parse("#EE9F55")),
        (4800, Color.Parse("#ECA562")),
        (5600, Color.Parse("#DDB48E")),
        (6100, Color.Parse("#A9B6D6")),
        (6600, Color.Parse("#7EA6F0")),
    ];

    private static readonly (double Fraction, Color Color)[] TrackStops =
    [
        (0, Color.Parse("#D97A36")),
        (0.38, Color.Parse("#E8A662")),
        (0.70, Color.Parse("#A7BDD9")),
        (1, Color.Parse("#6C8CD5")),
    ];

    // Near black, which brightness tracks start from
    private static readonly Color Dark = Color.Parse("#131313");

    public static Color Mix(Color from, Color to, double amount)
    {
        amount = Math.Clamp(amount, 0, 1);
        return Color.FromArgb(
            (byte)Math.Round(from.A + (to.A - from.A) * amount),
            (byte)Math.Round(from.R + (to.R - from.R) * amount),
            (byte)Math.Round(from.G + (to.G - from.G) * amount),
            (byte)Math.Round(from.B + (to.B - from.B) * amount)
        );
    }

    /// <summary>
    /// The interface's accent color while the screen is at the given color temperature.
    /// </summary>
    public static Color GetAccent(double kelvin)
    {
        if (double.IsNaN(kelvin) || kelvin <= AccentStops[0].Kelvin)
            return AccentStops[0].Color;

        for (var i = 1; i < AccentStops.Length; i++)
        {
            var (k1, c1) = AccentStops[i];
            if (kelvin <= k1)
            {
                var (k0, c0) = AccentStops[i - 1];
                return Mix(c0, c1, (kelvin - k0) / (k1 - k0));
            }
        }

        return AccentStops[^1].Color;
    }

    /// <summary>
    /// An accent color made deeper for the light palette, so that it stands out on white (e.g.
    /// a switch that's on, or the 24-hour curve). It's darkened rather than mixed with black, so
    /// that it keeps its hue and stays as vivid (amber stays amber, rather than turning brown).
    /// </summary>
    public static Color ForLightBackground(Color accent) => WithLightness(accent, 0.82, 0.55);

    /// <summary>
    /// An accent color made deep enough for text in it to be read on the light palette.
    /// </summary>
    public static Color ForLightBackgroundText(Color accent) => WithLightness(accent, 0.62, 0.4);

    // The color with its lightness scaled (and kept at most the given one), and its hue and
    // saturation kept
    private static Color WithLightness(Color color, double factor, double maximum)
    {
        var (hue, saturation, lightness) = ToHsl(color);
        return FromHsl(hue, saturation, Math.Min(lightness * factor, maximum), color.A);
    }

    private static (double Hue, double Saturation, double Lightness) ToHsl(Color color)
    {
        var r = color.R / 255.0;
        var g = color.G / 255.0;
        var b = color.B / 255.0;
        var max = Math.Max(r, Math.Max(g, b));
        var min = Math.Min(r, Math.Min(g, b));
        var lightness = (max + min) / 2;
        var delta = max - min;
        if (delta < 1e-9)
            return (0, 0, lightness);

        var saturation = delta / (1 - Math.Abs(2 * lightness - 1));
        var hue =
            max == r ? (g - b) / delta % 6
            : max == g ? (b - r) / delta + 2
            : (r - g) / delta + 4;

        return ((hue * 60 + 360) % 360, saturation, lightness);
    }

    private static Color FromHsl(double hue, double saturation, double lightness, byte alpha)
    {
        var chroma = (1 - Math.Abs(2 * lightness - 1)) * saturation;
        var x = chroma * (1 - Math.Abs(hue / 60 % 2 - 1));
        var m = lightness - chroma / 2;
        var (r, g, b) = hue switch
        {
            < 60 => (chroma, x, 0.0),
            < 120 => (x, chroma, 0.0),
            < 180 => (0.0, chroma, x),
            < 240 => (0.0, x, chroma),
            < 300 => (x, 0.0, chroma),
            _ => (chroma, 0.0, x),
        };

        static byte ToByte(double value) => (byte)Math.Round(Math.Clamp(value, 0, 1) * 255);

        return Color.FromArgb(alpha, ToByte(r + m), ToByte(g + m), ToByte(b + m));
    }

    /// <summary>
    /// The color under a temperature slider's thumb at the given value, for a slider whose track
    /// runs from <paramref name="minimum" /> to <paramref name="maximum" />.
    /// </summary>
    public static Color GetTrackColor(
        double kelvin,
        double minimum = TrackMinimum,
        double maximum = TrackMaximum
    )
    {
        var fraction =
            maximum > minimum ? Math.Clamp((kelvin - minimum) / (maximum - minimum), 0, 1) : 1;
        if (double.IsNaN(fraction))
            fraction = 1;

        for (var i = 1; i < TrackStops.Length; i++)
        {
            var (f1, c1) = TrackStops[i];
            if (fraction <= f1)
            {
                var (f0, c0) = TrackStops[i - 1];
                return Mix(c0, c1, (fraction - f0) / (f1 - f0));
            }
        }

        return TrackStops[^1].Color;
    }

    private static LinearGradientBrush CreateHorizontalBrush(
        params (double Offset, Color Color)[] stops
    )
    {
        var brush = new LinearGradientBrush
        {
            StartPoint = new RelativePoint(0, 0.5, RelativeUnit.Relative),
            EndPoint = new RelativePoint(1, 0.5, RelativeUnit.Relative),
        };

        foreach (var (offset, color) in stops)
            brush.GradientStops.Add(new GradientStop(color, offset));

        return brush;
    }

    /// <summary>
    /// The track of a temperature slider: warm on the left, cool on the right.
    /// </summary>
    public static IBrush CreateTemperatureTrackBrush() =>
        CreateHorizontalBrush(Array.ConvertAll(TrackStops, s => (s.Fraction, s.Color)));

    /// <summary>
    /// The track of a brightness slider: near black at the dim end, and the given color (the one
    /// the temperature slider next to it is on) at full brightness, so that it shows how the screen
    /// will look.
    /// </summary>
    public static IBrush CreateBrightnessTrackBrush(Color full, double dimAmount = 0.08) =>
        CreateHorizontalBrush(
            (0, Mix(Dark, full, dimAmount)),
            (0.5, Mix(Dark, full, dimAmount + (1 - dimAmount) * 0.5)),
            (1, full)
        );

    /// <summary>
    /// The track of a display's temperature offset slider: the colors either side of the
    /// temperature that display is at now (the middle of the track).
    /// </summary>
    public static IBrush CreateOffsetTrackBrush(double kelvin, double range) =>
        CreateHorizontalBrush(
            (0, GetTrackColor(kelvin - range)),
            (0.5, GetTrackColor(kelvin)),
            (1, GetTrackColor(kelvin + range))
        );
}
