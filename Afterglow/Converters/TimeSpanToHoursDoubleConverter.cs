using System;
using System.Globalization;
using Avalonia.Data.Converters;

namespace Afterglow.Converters;

public class TimeSpanToHoursDoubleConverter : IValueConverter
{
    public static TimeSpanToHoursDoubleConverter Instance { get; } = new();

    public object Convert(object? value, Type targetType, object? parameter, CultureInfo culture) =>
        value is TimeSpan timeSpanValue ? timeSpanValue.TotalHours : default;

    public object ConvertBack(
        object? value,
        Type targetType,
        object? parameter,
        CultureInfo culture
    ) =>
        // (to the minute, so that a slider's steps of a fraction of an hour, e.g. 5 minutes,
        // which can't be represented exactly, don't leave a duration a hair short of the step)
        value is double doubleValue
            ? TimeSpan.FromMinutes(Math.Round(doubleValue * 60))
            : default;
}
