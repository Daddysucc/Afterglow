using System;

namespace Afterglow.Core;

public readonly partial record struct ColorConfiguration(double Temperature, double Brightness)
{
    public ColorConfiguration WithOffset(double temperatureOffset, double brightnessOffset) =>
        new(Temperature + temperatureOffset, Brightness + brightnessOffset);

    public ColorConfiguration Clamp(
        double minimumTemperature,
        double maximumTemperature,
        double minimumBrightness,
        double maximumBrightness
    )
    {
        var temperature = double.IsFinite(Temperature) ? Temperature : Default.Temperature;
        var brightness = double.IsFinite(Brightness) ? Brightness : Default.Brightness;

        return new(
            Math.Clamp(temperature, minimumTemperature, maximumTemperature),
            Math.Clamp(brightness, minimumBrightness, maximumBrightness)
        );
    }
}

public partial record struct ColorConfiguration
{
    public static ColorConfiguration Default { get; } = new(6600, 1);
}
