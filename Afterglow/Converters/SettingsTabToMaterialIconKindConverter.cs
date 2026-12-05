using System;
using System.Globalization;
using Afterglow.ViewModels.Components.Settings;
using Avalonia.Data.Converters;
using Material.Icons;

namespace Afterglow.Converters;

public class SettingsTabToMaterialIconKindConverter : IValueConverter
{
    public static SettingsTabToMaterialIconKindConverter Instance { get; } = new();

    public object Convert(object? value, Type targetType, object? parameter, CultureInfo culture) =>
        value switch
        {
            CycleSettingsTabViewModel => MaterialIconKind.WhiteBalanceSunny,
            ScheduleSettingsTabViewModel => MaterialIconKind.MapMarkerOutline,
            RulesSettingsTabViewModel => MaterialIconKind.PauseCircleOutline,
            WallpaperSettingsTabViewModel => MaterialIconKind.WeatherPartlyCloudy,
            SmartLightsSettingsTabViewModel => MaterialIconKind.LightbulbOutline,
            ControlsSettingsTabViewModel => MaterialIconKind.KeyboardOutline,
            // Shouldn't happen
            _ => MaterialIconKind.QuestionMark,
        };

    public object ConvertBack(
        object? value,
        Type targetType,
        object? parameter,
        CultureInfo culture
    ) => throw new NotSupportedException();
}
