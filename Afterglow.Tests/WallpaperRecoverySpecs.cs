using System;
using System.Linq;
using Afterglow.Services;
using AwesomeAssertions;
using Xunit;

namespace Afterglow.Tests;

public class WallpaperRecoverySpecs
{
    [Fact]
    public void I_barely_see_the_sky_drop_away_when_drawing_it_fails_for_a_moment()
    {
        // Act
        var first = WallpaperService.GetRendererRetryDelay(1);
        var second = WallpaperService.GetRendererRetryDelay(2);

        // Assert
        first.Should().BeLessThanOrEqualTo(TimeSpan.FromMilliseconds(100));
        second.Should().BeLessThan(TimeSpan.FromSeconds(1));
    }

    [Fact]
    public void I_dont_have_the_graphics_device_re_created_over_and_over_while_the_sky_keeps_failing()
    {
        // Act
        var delays = Enumerable
            .Range(1, 20)
            .Select(WallpaperService.GetRendererRetryDelay)
            .ToArray();

        // Assert
        delays.Should().BeInAscendingOrder();
        delays[^1].Should().Be(TimeSpan.FromMinutes(1));
        delays.Should().OnlyContain(d => d <= TimeSpan.FromMinutes(1));
    }
}
