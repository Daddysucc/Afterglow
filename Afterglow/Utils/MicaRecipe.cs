using System;
using Avalonia.Media;

namespace Afterglow.Utils;

/// <summary>
/// Windows 11's Mica material, as WinUI's MicaController builds it: the blurred wallpaper given
/// the tint color's luminosity (keeping its own hue and saturation), with the tint color laid
/// over it at the tint opacity, blending its color in while keeping that luminosity. With the
/// gray tints Windows uses, this leaves the window as light or dark as the tint, faintly
/// colored by the wallpaper.
/// </summary>
public static class MicaRecipe
{
    /// <summary>Windows' Mica tint and its opacity on the dark theme.</summary>
    public static Color DarkTint { get; } = Color.FromRgb(32, 32, 32);

    public const double DarkTintOpacity = 0.8;

    /// <summary>Windows' Mica tint and its opacity on the light theme.</summary>
    public static Color LightTint { get; } = Color.FromRgb(243, 243, 243);

    public const double LightTintOpacity = 0.5;

    /// <summary>
    /// The Mica color over a (blurred) wallpaper color, for the given tint.
    /// </summary>
    public static Color Apply(Color wallpaper, Color tint, double tintOpacity)
    {
        var backdrop = ToUnit(wallpaper);
        var tintColor = ToUnit(tint);

        // The wallpaper at the tint's luminosity (the luminosity layer, at full opacity)
        var luminosityLayer = SetLuminosity(backdrop, Luminosity(tintColor));

        // The tint's color at that luminosity (a gray tint: a gray as light as the tint), laid
        // over it at the tint opacity
        var tintLayer = SetLuminosity(tintColor, Luminosity(luminosityLayer));
        var result = (
            Lerp(luminosityLayer.R, tintLayer.R, tintOpacity),
            Lerp(luminosityLayer.G, tintLayer.G, tintOpacity),
            Lerp(luminosityLayer.B, tintLayer.B, tintOpacity)
        );

        return Color.FromRgb(ToByte(result.Item1), ToByte(result.Item2), ToByte(result.Item3));
    }

    // (the non-separable blend modes' luminosity and its helpers, as the W3C compositing spec
    // and Direct2D define them)
    private static double Luminosity((double R, double G, double B) c) =>
        0.3 * c.R + 0.59 * c.G + 0.11 * c.B;

    private static (double R, double G, double B) SetLuminosity(
        (double R, double G, double B) c,
        double luminosity
    )
    {
        var d = luminosity - Luminosity(c);
        return Clip((c.R + d, c.G + d, c.B + d));
    }

    private static (double R, double G, double B) Clip((double R, double G, double B) c)
    {
        var l = Luminosity(c);
        var n = Math.Min(c.R, Math.Min(c.G, c.B));
        var x = Math.Max(c.R, Math.Max(c.G, c.B));

        if (n < 0)
            c = (
                l + (c.R - l) * l / (l - n),
                l + (c.G - l) * l / (l - n),
                l + (c.B - l) * l / (l - n)
            );
        if (x > 1)
            c = (
                l + (c.R - l) * (1 - l) / (x - l),
                l + (c.G - l) * (1 - l) / (x - l),
                l + (c.B - l) * (1 - l) / (x - l)
            );

        return c;
    }

    private static (double R, double G, double B) ToUnit(Color c) =>
        (c.R / 255.0, c.G / 255.0, c.B / 255.0);

    private static double Lerp(double from, double to, double amount) =>
        from + (to - from) * amount;

    private static byte ToByte(double value) => (byte)Math.Round(Math.Clamp(value, 0, 1) * 255);
}
