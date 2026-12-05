using System;
using System.Globalization;
using Afterglow.Utils;
using Avalonia.Data.Converters;

namespace Afterglow.Converters;

/// <summary>
/// Turns the color temperature a brightness slider goes with into that slider's track: near black
/// at the dim end, and the color under the temperature slider's thumb at full brightness. The
/// parameter can give the temperature slider's range as "minimum,maximum" (2500 to 6600 by
/// default).
/// </summary>
public class TemperatureToBrightnessTrackConverter : IValueConverter
{
    public static TemperatureToBrightnessTrackConverter Instance { get; } = new();

    public object? Convert(object? value, Type targetType, object? parameter, CultureInfo culture)
    {
        if (value is not double kelvin)
            return null;

        var minimum = TemperatureColors.TrackMinimum;
        var maximum = TemperatureColors.TrackMaximum;

        if (parameter is string range && range.Split(',') is [var min, var max])
        {
            minimum = double.Parse(min, CultureInfo.InvariantCulture);
            maximum = double.Parse(max, CultureInfo.InvariantCulture);
        }

        return TemperatureColors.CreateBrightnessTrackBrush(
            TemperatureColors.GetTrackColor(kelvin, minimum, maximum)
        );
    }

    public object ConvertBack(
        object? value,
        Type targetType,
        object? parameter,
        CultureInfo culture
    ) => throw new NotSupportedException();
}
