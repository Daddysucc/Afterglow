using System;
using Afterglow.Utils;
using Avalonia.Media;
using AwesomeAssertions;
using Xunit;

namespace Afterglow.Tests;

public class TemperatureColorsSpecs
{
    private static double GetHue(Color color) => color.ToHsl().H;

    private static double GetLuminance(Color color)
    {
        static double Channel(byte value)
        {
            var c = value / 255.0;
            return c <= 0.04045 ? c / 12.92 : Math.Pow((c + 0.055) / 1.055, 2.4);
        }

        return 0.2126 * Channel(color.R) + 0.7152 * Channel(color.G) + 0.0722 * Channel(color.B);
    }

    // Contrast against white, as WCAG works it out
    private static double GetContrastOnWhite(Color color) => 1.05 / (GetLuminance(color) + 0.05);

    [Theory]
    [InlineData(1900)]
    [InlineData(3400)]
    [InlineData(5600)]
    [InlineData(6600)]
    public void I_see_the_accent_keep_its_color_on_the_light_palette(double kelvin)
    {
        // Arrange
        var accent = TemperatureColors.GetAccent(kelvin);

        // Act
        var deeper = TemperatureColors.ForLightBackground(accent);

        // Assert
        GetHue(deeper).Should().BeApproximately(GetHue(accent), 2);
        GetLuminance(deeper).Should().BeLessThan(GetLuminance(accent));
    }

    [Theory]
    [InlineData(1900)]
    [InlineData(3400)]
    [InlineData(5600)]
    [InlineData(6100)]
    [InlineData(6600)]
    public void I_can_read_accent_text_on_the_light_palette(double kelvin)
    {
        // Act
        var text = TemperatureColors.ForLightBackgroundText(TemperatureColors.GetAccent(kelvin));

        // Assert
        GetContrastOnWhite(text).Should().BeGreaterThanOrEqualTo(4.5);
    }
}
