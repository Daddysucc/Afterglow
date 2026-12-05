using System;

namespace Afterglow.Utils;

/// <summary>
/// What a temperature slider shows for a stage's temperature, which can be typed in beyond the
/// slider's range: the slider then sits at its end, and stays there until it's moved.
/// </summary>
/// <remarks>
/// The range is fixed. One that took in the temperature (widening for 1900 K, say) would have to
/// move as the temperature changes, and a slider whose range moves before its value cuts the
/// value short and passes that back, replacing what was typed (1900 K, then 4500 K, would end up
/// as 2500 K).
/// </remarks>
public static class SliderTemperature
{
    public const double Minimum = TemperatureColors.TrackMinimum;
    public const double Maximum = TemperatureColors.TrackMaximum;

    public static double ToSlider(double temperature) =>
        double.IsFinite(temperature) ? Math.Clamp(temperature, Minimum, Maximum) : Maximum;

    /// <summary>
    /// Whether a value from the slider changes the temperature, rather than being the slider
    /// showing it at its end (which it reports back as if it had been moved there).
    /// </summary>
    public static bool IsChange(double sliderValue, double temperature) =>
        !sliderValue.Equals(ToSlider(temperature));
}
