using Afterglow.Core;
using Afterglow.Views.Controls;
using AwesomeAssertions;
using Xunit;

namespace Afterglow.Tests;

public class CycleChartSpecs
{
    [Theory]
    [InlineData(12, 0)]
    [InlineData(2, 1)]
    [InlineData(22, 1)]
    public void I_see_the_sun_by_day_and_the_moon_by_night(double hour, double expected)
    {
        // Act
        var moon = CycleChart.GetMoonAmount(hour, 7.5, 16.5);

        // Assert
        moon.Should().BeApproximately(expected, 0.001);
    }

    [Fact]
    public void I_see_the_sun_fade_into_the_moon_around_sunset()
    {
        // Act
        var moon = CycleChart.GetMoonAmount(16.5, 7.5, 16.5);

        // Assert
        moon.Should().BeInRange(0.1, 0.9);
    }

    [Theory]
    // (sunrise at 10:40 and sunset at 01:00, e.g. for a place far to the west of the time zone)
    [InlineData(12, 0)]
    [InlineData(23.5, 0)]
    [InlineData(0.5, 0)]
    [InlineData(5, 1)]
    public void I_see_the_sun_until_sunset_even_when_sunset_is_after_midnight(
        double hour,
        double expected
    )
    {
        // Act
        var moon = CycleChart.GetMoonAmount(hour, 10 + 40 / 60.0, 1);

        // Assert
        moon.Should().BeApproximately(expected, 0.001);
    }

    [Theory]
    [InlineData(SolarDayKind.MidnightSun, 0)]
    [InlineData(SolarDayKind.PolarNight, 1)]
    public void I_see_the_sun_or_the_moon_all_day_when_the_sun_doesnt_rise_or_set(
        SolarDayKind kind,
        double expected
    )
    {
        // Act
        var atMidnight = CycleChart.GetMoonAmount(0, 12, 12, kind);
        var atNoon = CycleChart.GetMoonAmount(12, 12, 12, kind);

        // Assert
        atMidnight.Should().Be(expected);
        atNoon.Should().Be(expected);
    }
}
