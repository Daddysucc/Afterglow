using System;
using Afterglow.Localization;
using Afterglow.Services;
using Afterglow.ViewModels.Components;
using AwesomeAssertions;
using Xunit;

namespace Afterglow.Tests;

public class TrayMenuSpecs
{
    private static readonly DateTimeOffset Now = new(2026, 11, 28, 21, 0, 0, TimeSpan.Zero);

    private static LocalizationManager CreateLocalization() =>
        new(new SettingsService { Language = Language.English });

    [Fact]
    public void I_see_paused_without_a_time_when_something_is_paused_until_i_resume_it()
    {
        // Arrange
        using var localization = CreateLocalization();

        // Act & assert
        DashboardViewModel.FormatPausedBadge(null, Now, localization).Should().Be("Paused");
        DashboardViewModel
            .FormatPausedBadge(DateTimeOffset.MaxValue, Now, localization)
            .Should()
            .Be("Paused");
    }

    [Theory]
    // Starts at the time chosen (rather than a minute less, a moment later)
    [InlineData(15 * 60, "Paused · 15 min")]
    [InlineData(14 * 60 + 1, "Paused · 15 min")]
    [InlineData(14 * 60, "Paused · 14 min")]
    // Says a minute until it's over, rather than none
    [InlineData(1, "Paused · 1 min")]
    [InlineData(0, "Paused · 1 min")]
    [InlineData(60 * 60, "Paused · 1 h")]
    [InlineData(3 * 60 * 60, "Paused · 3 h")]
    [InlineData(9 * 60 * 60 + 32 * 60, "Paused · 9 h 32 min")]
    public void I_see_how_long_is_left_when_something_is_paused_for_a_while(
        int secondsLeft,
        string expected
    )
    {
        // Arrange
        using var localization = CreateLocalization();

        // Act
        var text = DashboardViewModel.FormatPausedBadge(
            Now + TimeSpan.FromSeconds(secondsLeft),
            Now,
            localization
        );

        // Assert
        text.Should().Be(expected);
    }
}
