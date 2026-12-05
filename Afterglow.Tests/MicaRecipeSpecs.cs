using Afterglow.Utils;
using Avalonia.Media;
using AwesomeAssertions;
using Xunit;

namespace Afterglow.Tests;

public class MicaRecipeSpecs
{
    private static double Luminosity(Color c) => (0.3 * c.R + 0.59 * c.G + 0.11 * c.B) / 255;

    private static double Saturation(Color c)
    {
        var max = System.Math.Max(c.R, System.Math.Max(c.G, c.B));
        var min = System.Math.Min(c.R, System.Math.Min(c.G, c.B));
        return (max - min) / 255.0;
    }

    [Theory]
    [InlineData(0)]
    [InlineData(128)]
    [InlineData(255)]
    public void I_see_the_plain_tint_over_a_gray_wallpaper(byte gray)
    {
        // Act
        var dark = MicaRecipe.Apply(
            Color.FromRgb(gray, gray, gray),
            MicaRecipe.DarkTint,
            MicaRecipe.DarkTintOpacity
        );
        var light = MicaRecipe.Apply(
            Color.FromRgb(gray, gray, gray),
            MicaRecipe.LightTint,
            MicaRecipe.LightTintOpacity
        );

        // Assert
        dark.Should().Be(MicaRecipe.DarkTint);
        light.Should().Be(MicaRecipe.LightTint);
    }

    [Theory]
    [InlineData(255, 140, 40)]
    [InlineData(40, 90, 200)]
    [InlineData(250, 250, 250)]
    [InlineData(5, 8, 20)]
    public void I_see_a_window_as_light_or_dark_as_the_tint_whatever_the_wallpaper(
        byte r,
        byte g,
        byte b
    )
    {
        // Act
        var dark = MicaRecipe.Apply(
            Color.FromRgb(r, g, b),
            MicaRecipe.DarkTint,
            MicaRecipe.DarkTintOpacity
        );
        var light = MicaRecipe.Apply(
            Color.FromRgb(r, g, b),
            MicaRecipe.LightTint,
            MicaRecipe.LightTintOpacity
        );

        // Assert
        Luminosity(dark).Should().BeApproximately(Luminosity(MicaRecipe.DarkTint), 0.01);
        Luminosity(light).Should().BeApproximately(Luminosity(MicaRecipe.LightTint), 0.01);
    }

    [Theory]
    [InlineData(60, 110, 220)]
    [InlineData(230, 120, 40)]
    public void I_see_a_faint_tint_of_the_wallpaper_color_on_both_themes(byte r, byte g, byte b)
    {
        // Arrange
        var wallpaper = Color.FromRgb(r, g, b);

        // Act
        var dark = MicaRecipe.Apply(wallpaper, MicaRecipe.DarkTint, MicaRecipe.DarkTintOpacity);
        var light = MicaRecipe.Apply(wallpaper, MicaRecipe.LightTint, MicaRecipe.LightTintOpacity);

        // Assert (leaning the same way as the wallpaper, and only faintly)
        foreach (var mica in new[] { dark, light })
        {
            Saturation(mica).Should().BeInRange(0.005, 0.12);
            (mica.B > mica.R).Should().Be(b > r);
        }
    }
}
