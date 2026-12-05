using System;
using Afterglow.Core;
using AwesomeAssertions;
using Xunit;

namespace Afterglow.Core.Tests;

public class SolarTimesSunUpSpecs
{
    [Theory]
    [InlineData("07:30", "16:30", "12:00", true)]
    [InlineData("07:30", "16:30", "07:30", true)]
    [InlineData("07:30", "16:30", "16:30", false)]
    [InlineData("07:30", "16:30", "03:00", false)]
    [InlineData("07:30", "16:30", "22:00", false)]
    // (sunset before sunrise on the clock: the day runs past midnight)
    [InlineData("10:00", "02:00", "23:00", true)]
    [InlineData("10:00", "02:00", "01:00", true)]
    [InlineData("10:00", "02:00", "05:00", false)]
    public void I_can_tell_whether_the_sun_is_up(
        string sunrise,
        string sunset,
        string time,
        bool expected
    )
    {
        // Arrange
        var solarTimes = new SolarTimes(TimeOnly.Parse(sunrise), TimeOnly.Parse(sunset));

        // Act & assert
        solarTimes.IsSunUpAt(TimeOnly.Parse(time)).Should().Be(expected);
    }

    [Fact]
    public void I_see_the_sun_up_all_day_under_the_midnight_sun_and_never_in_the_polar_night()
    {
        // Arrange
        var midnightSun = new SolarTimes(default, default, SolarDayKind.MidnightSun);
        var polarNight = new SolarTimes(default, default, SolarDayKind.PolarNight);

        // Act & assert
        midnightSun.IsSunUpAt(new TimeOnly(2, 0)).Should().BeTrue();
        polarNight.IsSunUpAt(new TimeOnly(12, 0)).Should().BeFalse();
    }
}
