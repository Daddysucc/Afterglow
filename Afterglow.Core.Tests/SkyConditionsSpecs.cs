using System;
using System.Linq;
using System.Text.Json;
using AwesomeAssertions;
using Xunit;

namespace Afterglow.Core.Tests;

public class SkyConditionsSpecs
{
    private static JsonElement Json(string json) => JsonDocument.Parse(json).RootElement;

    private const long T0 = 1795876200;

    [Fact]
    public void I_get_the_clouds_at_each_height_when_they_are_reported()
    {
        // Act
        var conditions = SkyConditions.FromReading(
            new WeatherReading(
                CloudCover: 70,
                CloudCoverLow: 10,
                CloudCoverMid: 20,
                CloudCoverHigh: 60
            )
        );

        // Assert
        conditions.LowClouds.Should().BeApproximately(0.1, 1e-9);
        conditions.MidClouds.Should().BeApproximately(0.2, 1e-9);
        conditions.HighClouds.Should().BeApproximately(0.6, 1e-9);
    }

    [Fact]
    public void I_get_the_clouds_from_the_total_cover_or_the_sunlight_or_the_weather_code_when_that_is_all_there_is()
    {
        // Act
        var total = SkyConditions.FromReading(new WeatherReading(CloudCover: 50));
        var sunlight = SkyConditions.FromReading(
            new WeatherReading(ShortwaveRadiation: 200, DirectRadiation: 0, DiffuseRadiation: 200)
        );
        var code = SkyConditions.FromReading(new WeatherReading(WeatherCode: 3));

        // Assert
        total.MidClouds.Should().BeApproximately(0.5, 1e-9);
        sunlight.MidClouds.Should().Be(1);
        code.MidClouds.Should().Be(1);
    }

    [Fact]
    public void I_get_rain_snow_fog_and_storms_from_the_weather_code_when_their_amounts_are_missing()
    {
        // Act
        var rain = SkyConditions.FromReading(new WeatherReading(WeatherCode: 63));
        var snow = SkyConditions.FromReading(new WeatherReading(WeatherCode: 75));
        var fog = SkyConditions.FromReading(new WeatherReading(WeatherCode: 45));
        var storm = SkyConditions.FromReading(new WeatherReading(WeatherCode: 99));

        // Assert
        rain.Rain.Should().BeGreaterThan(0);
        snow.Snow.Should().Be(1);
        fog.Fog.Should().Be(1);
        storm.Storm.Should().Be(1);
        storm.LowClouds.Should().Be(1);
    }

    [Fact]
    public void I_get_the_reported_amounts_rather_than_what_the_weather_code_says()
    {
        // Act
        var conditions = SkyConditions.FromReading(
            new WeatherReading(
                WeatherCode: 65,
                RainPerHour: 1,
                ShowersPerHour: 1,
                Visibility: 3000,
                AerosolOpticalDepth: 0.575,
                Dust: 250
            )
        );

        // Assert
        conditions.Rain.Should().BeApproximately(0.5, 1e-9);
        conditions.LowClouds.Should().BeGreaterThanOrEqualTo(0.85);
        conditions.Fog.Should().BeApproximately(0.5, 1e-9);
        conditions.Haze.Should().BeApproximately(0.5, 1e-9);
        conditions.Dust.Should().BeApproximately(0.5, 1e-9);
    }

    [Fact]
    public void I_get_values_that_cannot_be_right_ignored()
    {
        // Act
        var conditions = SkyConditions.FromReading(
            new WeatherReading(
                WeatherCode: 2,
                CloudCover: 150,
                RainPerHour: double.NaN,
                Visibility: -5,
                Dust: double.PositiveInfinity
            )
        );

        // Assert
        conditions.MidClouds.Should().Be(0.5);
        conditions.Rain.Should().Be(0);
        conditions.Fog.Should().Be(0);
        conditions.Dust.Should().Be(0);
    }

    [Fact]
    public void I_get_a_clear_sky_from_a_clear_reading()
    {
        // Act
        var conditions = SkyConditions.FromReading(
            new WeatherReading(
                WeatherCode: 0,
                CloudCover: 0,
                CloudCoverLow: 0,
                CloudCoverMid: 0,
                CloudCoverHigh: 0,
                RainPerHour: 0,
                SnowfallPerHour: 0,
                Visibility: 40000,
                AerosolOpticalDepth: 0.05,
                Dust: 0
            )
        );

        // Assert
        conditions.IsClear.Should().BeTrue();
    }

    [Fact]
    public void I_get_a_forecast_with_each_value_from_the_15_minute_or_else_the_hourly_forecast()
    {
        // Arrange
        var weather = Json(
            $$"""
            {
              "minutely_15": {
                "time": [{{T0}}, {{T0 + 900}}],
                "weather_code": [3, 3],
                "cloud_cover": [100, null],
                "rain": [0.5, 0.5],
                "temperature_2m": [10, null]
              },
              "hourly": {
                "time": [{{T0}}, {{T0 + 3600}}],
                "cloud_cover": [40, 40],
                "visibility": [3000, 3000],
                "temperature_2m": [12, 16]
              }
            }
            """
        );

        // Act
        var forecast = WeatherForecast.Parse(weather);

        // Assert
        forecast.Slots.Should().HaveCount(2);
        forecast.Slots[0].Conditions.MidClouds.Should().Be(1);
        forecast.Slots[0].Conditions.Rain.Should().BeApproximately(0.5, 1e-9);
        forecast.Slots[1].Conditions.Fog.Should().BeApproximately(0.5, 1e-9);
        forecast.Slots[1].Conditions.LowClouds.Should().BeGreaterThanOrEqualTo(0.85);
        forecast.Temperatures.Select(t => t.Temperature).Should().Equal(10, 13);
    }

    [Fact]
    public void I_get_the_temperature_in_between_the_slots_and_none_outside_the_forecast()
    {
        // Arrange
        var start = DateTimeOffset.FromUnixTimeSeconds(T0);
        var forecast = new WeatherForecast(
            [(start, SkyConditions.Clear)],
            temperatures:
            [
                (start, 10),
                (start.AddMinutes(15), 14),
                // (after a gap, where the models are missing it)
                (start.AddMinutes(60), -2),
            ]
        );

        // Act & Assert
        forecast.GetTemperatureAt(start).Should().Be(10);
        forecast.GetTemperatureAt(start.AddMinutes(7.5)).Should().BeApproximately(12, 1e-9);
        forecast.GetTemperatureAt(start.AddMinutes(20)).Should().Be(14);
        forecast.GetTemperatureAt(start.AddMinutes(40)).Should().BeNull();
        forecast.GetTemperatureAt(start.AddMinutes(70)).Should().Be(-2);
        forecast.GetTemperatureAt(start.AddMinutes(75)).Should().BeNull();
        forecast.GetTemperatureAt(start.AddMinutes(-1)).Should().BeNull();
        new WeatherForecast([]).GetTemperatureAt(start).Should().BeNull();
    }

    [Fact]
    public void I_get_a_forecast_from_the_hourly_one_or_the_air_alone_when_that_is_all_there_is()
    {
        // Arrange
        var hourly = Json($$"""{ "hourly": { "time": [{{T0}}], "cloud_cover": [80] } }""");
        var air = Json(
            $$"""{ "hourly": { "time": [{{T0}}], "aerosol_optical_depth": [1.0], "dust": [null] } }"""
        );

        // Act
        var fromHourly = WeatherForecast.Parse(hourly);
        var fromAir = WeatherForecast.Parse(null, air);

        // Assert
        fromHourly.Slots.Should().HaveCount(4);
        fromHourly.Slots[0].Conditions.MidClouds.Should().BeApproximately(0.8, 1e-9);
        fromAir.Slots.Should().NotBeEmpty();
        fromAir.Slots[0].Conditions.Haze.Should().Be(1);
        fromAir.Slots[0].Conditions.MidClouds.Should().Be(0);
    }

    [Theory]
    [InlineData("""{ "error": true, "reason": "Nope" }""")]
    [InlineData("""{ "minutely_15": { "time": [] } }""")]
    [InlineData("""{ "minutely_15": { "time": [3, 2, 1], "cloud_cover": [1, 2, 3] } }""")]
    [InlineData("""{ "minutely_15": { "time": ["a"], "cloud_cover": [1] } }""")]
    [InlineData("""[]""")]
    public void I_get_an_empty_forecast_from_a_response_that_cannot_be_used(string json)
    {
        // Act
        var forecast = WeatherForecast.Parse(Json(json));

        // Assert
        forecast.Slots.Should().BeEmpty();
    }

    [Fact]
    public void I_get_the_weather_smoothed_so_that_a_change_starts_ahead_of_time()
    {
        // Arrange
        var start = DateTimeOffset.FromUnixTimeSeconds(T0);
        var slots = new (DateTimeOffset, SkyConditions)[8];
        for (var i = 0; i < slots.Length; i++)
            slots[i] = (start.AddMinutes(15 * i), new SkyConditions(LowClouds: i < 4 ? 0 : 1));
        var forecast = new WeatherForecast(slots);

        // Act
        var longBefore = forecast.GetAt(start)!.Value.LowClouds;
        var justBefore = forecast.GetAt(start.AddMinutes(40))!.Value.LowClouds;
        var at = forecast.GetAt(start.AddMinutes(60))!.Value.LowClouds;

        // Assert
        longBefore.Should().Be(0);
        justBefore.Should().BeInRange(0.01, 0.99);
        at.Should().BeGreaterThan(justBefore);
    }

    [Fact]
    public void I_get_no_weather_outside_the_forecast()
    {
        // Arrange
        var start = DateTimeOffset.FromUnixTimeSeconds(T0);
        var forecast = new WeatherForecast([(start, new SkyConditions(LowClouds: 1))]);

        // Act & Assert
        forecast.GetAt(start.AddMinutes(-1)).Should().BeNull();
        forecast.GetAt(start.AddMinutes(15)).Should().BeNull();
        new WeatherForecast([]).GetAt(start).Should().BeNull();
    }

    [Fact]
    public void I_send_my_location_rounded_to_a_tenth_of_a_degree()
    {
        // Act
        var url = WeatherForecast.GetUrl(new GeoLocation(-33.87, 151.21));
        var nearZero = WeatherForecast.GetAirQualityUrl(new GeoLocation(-0.04, 0.0));

        // Assert
        url.Should().Contain("latitude=-33.9&longitude=151.2");
        nearZero.Should().Contain("latitude=0.0&longitude=0.0");
    }

    [Fact]
    public void I_get_the_last_weather_fading_away_slowly_once_the_forecast_runs_out()
    {
        // Arrange
        var start = DateTimeOffset.FromUnixTimeSeconds(T0);
        var forecast = new WeatherForecast([
            (start, new SkyConditions(LowClouds: 1, Rain: 1)),
            (start.AddMinutes(15), new SkyConditions(LowClouds: 1, Rain: 1)),
        ]);
        var end = start.AddMinutes(30);
        var fade = TimeSpan.FromHours(6);

        // Act
        var soon = forecast.GetAt(end.AddMinutes(10), fade)!.Value;
        var halfway = forecast.GetAt(end.AddHours(3), fade)!.Value;
        var gone = forecast.GetAt(end.AddHours(6), fade);
        var before = forecast.GetAt(start.AddMinutes(-1), fade);

        // Assert
        soon.Rain.Should().BeGreaterThan(0.9);
        halfway.Rain.Should().BeApproximately(0.5, 0.01);
        gone.Should().BeNull();
        before.Should().BeNull();
    }

    [Fact]
    public void I_get_the_weather_counted_as_unsettled_only_while_rain_snow_or_a_storm_is_coming()
    {
        // Arrange
        var start = DateTimeOffset.FromUnixTimeSeconds(T0);
        var forecast = new WeatherForecast([
            (start, new SkyConditions(Rain: 0.4)),
            (start.AddMinutes(15), new SkyConditions(LowClouds: 1)),
            (start.AddMinutes(30), new SkyConditions(LowClouds: 1)),
        ]);
        var cloudy = new WeatherForecast([(start, new SkyConditions(LowClouds: 1, Fog: 1))]);

        // Act & Assert
        forecast.IsUnsettled(start).Should().BeTrue();
        forecast.IsUnsettled(start.AddMinutes(20)).Should().BeFalse();
        cloudy.IsUnsettled(start).Should().BeFalse();
    }

    [Theory]
    [InlineData(0, 0, 0, 0, 0, 0, 0, 0, 0, SkyKind.Clear)]
    [InlineData(0, 0, 0.6, 0, 0, 0, 0, 0, 0, SkyKind.HighClouds)]
    [InlineData(0.3, 0, 0, 0, 0, 0, 0, 0, 0, SkyKind.PartlyCloudy)]
    [InlineData(0.5, 0.3, 0, 0, 0, 0, 0, 0, 0, SkyKind.MostlyCloudy)]
    [InlineData(1, 0, 0, 0, 0, 0, 0, 0, 0, SkyKind.Overcast)]
    [InlineData(1, 0, 0, 0.1, 0, 0, 0, 0, 0, SkyKind.LightRain)]
    [InlineData(1, 0, 0, 0.5, 0, 0, 0, 0, 0, SkyKind.Rain)]
    [InlineData(1, 0, 0, 0.9, 0, 0, 0, 0, 0, SkyKind.HeavyRain)]
    [InlineData(1, 0, 0, 0, 0.3, 0, 0, 0, 0, SkyKind.Snow)]
    [InlineData(1, 0, 0, 0, 0.8, 0, 0, 0, 0, SkyKind.HeavySnow)]
    [InlineData(1, 0, 0, 1, 0, 0.7, 0, 0, 0, SkyKind.Thunderstorm)]
    [InlineData(0.2, 0, 0, 0, 0, 0, 0.8, 0, 0, SkyKind.Fog)]
    [InlineData(0, 0, 0, 0, 0, 0, 0, 0.6, 0, SkyKind.Haze)]
    [InlineData(0, 0, 0, 0, 0, 0, 0, 0.6, 0.5, SkyKind.Dust)]
    public void I_get_the_weather_named_by_what_stands_out_the_most(
        double low,
        double mid,
        double high,
        double rain,
        double snow,
        double storm,
        double fog,
        double haze,
        double dust,
        SkyKind expected
    )
    {
        // Act
        var kind = new SkyConditions(low, mid, high, rain, snow, storm, fog, haze, dust).Kind;

        // Assert
        kind.Should().Be(expected);
    }

    [Fact]
    public void I_get_the_forecast_back_as_it_was_written_down()
    {
        // Arrange
        var start = DateTimeOffset.FromUnixTimeSeconds(T0);
        var forecast = new WeatherForecast(
            [
                (start, new SkyConditions(LowClouds: 0.5, Haze: 0.25)),
                (start.AddMinutes(15), new SkyConditions(Rain: 1, Storm: 0.7, Fog: 0.1)),
            ],
            altitude: 0.375,
            temperatures: [(start, -3.25), (start.AddMinutes(15), 21.5)]
        );
        var fetchedAt = DateTimeOffset.FromUnixTimeSeconds(T0 - 60);

        // Act
        var json = forecast.Write("https://example/forecast", fetchedAt);
        var read = WeatherForecast.TryRead(json);

        // Assert
        read.Should().NotBeNull();
        var (copy, source, when) = read!.Value;
        source.Should().Be("https://example/forecast");
        when.Should().Be(fetchedAt);
        copy.Altitude.Should().Be(0.375);
        copy.Slots.Should().Equal(forecast.Slots);
        copy.Temperatures.Should().Equal(forecast.Temperatures);
    }

    [Fact]
    public void I_get_a_forecast_written_down_before_the_temperature_was_without_it()
    {
        // Act
        var read = WeatherForecast.TryRead(
            """{ "version": 1, "source": "x", "fetched": 0, "altitude": 0, "slots": [[0, 1, 0, 0, 0, 0, 0, 0, 0, 0, 0]] }"""
        );

        // Assert
        read.Should().NotBeNull();
        read!.Value.Forecast.Slots.Should().HaveCount(1);
        read.Value.Forecast.Temperatures.Should().BeEmpty();
    }

    [Fact]
    public void I_never_get_hourly_weather_codes_interpolated_into_unrelated_codes()
    {
        // Arrange (clear 0 at T0, thunderstorm 95 at T0 + 3600)
        var hourly = Json(
            $$"""
            {
              "hourly": {
                "time": [{{T0}}, {{T0 + 3600}}],
                "weather_code": [0, 95]
              }
            }
            """
        );

        // Act
        var forecast = WeatherForecast.Parse(hourly);

        // Assert (quarters must stay clear or storm, never invented fog 48 or snow 71)
        forecast.Slots.Should().HaveCount(8);
        forecast.Slots[0].Conditions.IsClear.Should().BeTrue();
        forecast.Slots[1].Conditions.IsClear.Should().BeTrue();
        forecast.Slots[2].Conditions.IsClear.Should().BeTrue();
        forecast.Slots[3].Conditions.Storm.Should().BeGreaterThan(0);
        forecast.Slots.Should().OnlyContain(s => s.Conditions.Fog == 0 && s.Conditions.Snow == 0);
    }

    [Fact]
    public void I_get_cape_boosting_storms_during_rain_but_not_on_dry_clear_days()
    {
        // Act
        var dryCape = SkyConditions.FromReading(new WeatherReading(CloudCover: 0, Cape: 2500));
        var wetCape = SkyConditions.FromReading(new WeatherReading(RainPerHour: 2.5, Cape: 2000));

        // Assert
        dryCape.Storm.Should().Be(0);
        wetCape.Storm.Should().BeGreaterThan(0.8);
    }

    [Fact]
    public void I_get_surface_smoke_haze_from_pm25_and_humidity_only_above_dry_baseline()
    {
        // Act
        var dry = SkyConditions.FromReading(
            new WeatherReading(CloudCover: 0, RelativeHumidity: 65, Pm25: 10)
        );
        var smokyHumid = SkyConditions.FromReading(
            new WeatherReading(CloudCover: 0, RelativeHumidity: 100, Pm25: 150)
        );

        // Assert
        dry.IsClear.Should().BeTrue();
        smokyHumid.Humidity.Should().Be(1);
        smokyHumid.Haze.Should().Be(1);
    }

    [Fact]
    public void I_get_cloud_thickness_from_solar_radiation_when_coordinates_are_present()
    {
        // Arrange (midday UTC at equator around equinox -> high sun)
        var noon = new DateTimeOffset(2026, 3, 20, 12, 0, 0, TimeSpan.Zero).ToUnixTimeSeconds();
        var thinOvercast = Json(
            $$"""
            {
              "latitude": 0.0,
              "longitude": 0.0,
              "minutely_15": {
                "time": [{{noon}}],
                "cloud_cover_low": [100],
                "cloud_cover_mid": [0],
                "cloud_cover_high": [0],
                "shortwave_radiation": [850]
              }
            }
            """
        );
        var thickOvercast = Json(
            $$"""
            {
              "latitude": 0.0,
              "longitude": 0.0,
              "minutely_15": {
                "time": [{{noon}}],
                "cloud_cover_low": [100],
                "cloud_cover_mid": [0],
                "cloud_cover_high": [0],
                "shortwave_radiation": [80]
              }
            }
            """
        );

        // Act
        var thin = WeatherForecast.Parse(thinOvercast).Slots[0].Conditions;
        var thick = WeatherForecast.Parse(thickOvercast).Slots[0].Conditions;

        // Assert
        thin.CloudThickness.Should().BeLessThan(0.2);
        thick.CloudThickness.Should().BeGreaterThan(0.8);
    }

    [Fact]
    public void I_get_hourly_cloud_layers_reconciled_with_15_minute_total_cover()
    {
        // Arrange (15-min total says 20%, hourly layers still say 100% low + 50% mid)
        var weather = Json(
            $$"""
            {
              "minutely_15": {
                "time": [{{T0}}],
                "cloud_cover": [20]
              },
              "hourly": {
                "time": [{{T0}}],
                "cloud_cover_low": [100],
                "cloud_cover_mid": [50],
                "cloud_cover_high": [0]
              }
            }
            """
        );

        // Act
        var c = WeatherForecast.Parse(weather).Slots[0].Conditions;
        var total = 1 - (1 - c.LowClouds) * (1 - c.MidClouds) * (1 - c.HighClouds);

        // Assert
        total.Should().BeApproximately(0.2, 0.01);
        c.LowClouds.Should().BeGreaterThan(c.MidClouds);
    }

    [Fact]
    public void I_get_smooth_low_clouds_floor_for_trace_precipitation_and_full_floor_above_quarter()
    {
        // Act
        var trace = SkyConditions.FromReading(new WeatherReading(RainPerHour: 0.2));
        var steady = SkyConditions.FromReading(new WeatherReading(RainPerHour: 1.0));

        // Assert (0.2 mm/h -> rain = 0.05 -> floor = 0.85 * 0.2 = 0.17; 1.0 mm/h -> rain = 0.25 -> 0.85)
        trace.LowClouds.Should().BeApproximately(0.17, 1e-9);
        steady.LowClouds.Should().BeApproximately(0.85, 1e-9);
    }

    [Fact]
    public void I_get_extended_forecast_fields_round_tripped_and_urls_updated()
    {
        // Arrange
        var start = DateTimeOffset.FromUnixTimeSeconds(T0);
        var forecast = new WeatherForecast([
            (start, new SkyConditions(LowClouds: 0.8, CloudThickness: 0.65, Humidity: 0.4)),
        ]);

        // Act
        var json = forecast.Write("https://example/forecast", start);
        var read = WeatherForecast.TryRead(json);
        var weatherUrl = WeatherForecast.GetUrl(new GeoLocation(47.6, -122.3));
        var airUrl = WeatherForecast.GetAirQualityUrl(new GeoLocation(47.6, -122.3));

        // Assert
        read.Should().NotBeNull();
        read!.Value.Forecast.Slots.Should().Equal(forecast.Slots);
        weatherUrl.Should().Contain("relative_humidity_2m").And.Contain("cape");
        weatherUrl.Should().Contain("past_minutely_15=1").And.Contain("past_hours=1");
        airUrl.Should().Contain("pm2_5").And.Contain("past_hours=1");
    }

    [Fact]
    public void I_degrade_cleanly_when_regional_data_is_partial_or_out_of_range()
    {
        // Arrange (invalid 15-min cloud_cover, missing airQuality/coords/radiation/cape/humidity)
        var outOfRange = Json(
            $$"""
            {
              "minutely_15": {
                "time": [{{T0}}],
                "cloud_cover": [200]
              },
              "hourly": {
                "time": [{{T0}}],
                "cloud_cover_low": [80],
                "cloud_cover_mid": [20],
                "cloud_cover_high": [0]
              }
            }
            """
        );
        var hourlyOnly = Json(
            $$"""
            {
              "hourly": {
                "time": [{{T0}}],
                "cloud_cover_low": [100],
                "cloud_cover_mid": [0],
                "cloud_cover_high": [0]
              }
            }
            """
        );

        // Act
        var guarded = WeatherForecast.Parse(outOfRange).Slots[0].Conditions;
        var hourlyFallback = WeatherForecast.Parse(hourlyOnly).Slots[0].Conditions;
        var partialLayer = SkyConditions.FromReading(new WeatherReading(CloudCoverLow: 80));

        // Assert
        guarded.LowClouds.Should().BeApproximately(0.8, 1e-9);
        guarded.MidClouds.Should().BeApproximately(0.2, 1e-9);
        hourlyFallback.LowClouds.Should().Be(1);
        hourlyFallback.CloudThickness.Should().BeApproximately(0.55, 1e-9);
        partialLayer.LowClouds.Should().BeApproximately(0.8, 1e-9);
    }

    [Fact]
    public void I_provide_minimal_fallback_urls_that_parse_cleanly_with_core_variables_only()
    {
        // Arrange
        var location = new GeoLocation(47.64, -122.36);
        var fallbackPayload = Json(
            $$"""
            {
              "hourly": {
                "time": [{{T0}}],
                "weather_code": [61],
                "cloud_cover": [85],
                "rain": [1.2],
                "snowfall": [0.0],
                "temperature_2m": [8.5]
              }
            }
            """
        );

        // Act
        var fallbackUrl = WeatherForecast.GetFallbackUrl(location);
        var airFallbackUrl = WeatherForecast.GetAirQualityFallbackUrl(location);
        var forecast = WeatherForecast.Parse(fallbackPayload);
        var c = forecast.Slots[0].Conditions;

        // Assert
        fallbackUrl.Should().Contain("latitude=47.6&longitude=-122.4");
        fallbackUrl
            .Should()
            .Contain("hourly=weather_code,cloud_cover,rain,snowfall,temperature_2m");
        fallbackUrl
            .Should()
            .NotContain("minutely_15")
            .And.NotContain("past_minutely_15")
            .And.NotContain("past_hours")
            .And.NotContain("cape")
            .And.NotContain("relative_humidity_2m");

        airFallbackUrl.Should().Contain("hourly=aerosol_optical_depth,dust");
        airFallbackUrl.Should().NotContain("pm2_5").And.NotContain("past_hours");

        forecast.Slots.Should().HaveCount(4);
        c.MidClouds.Should().BeApproximately(0.85, 1e-9);
        c.Rain.Should().BeApproximately(0.3, 1e-9);
        c.LowClouds.Should().BeApproximately(0.85, 1e-9);
        c.CloudThickness.Should().BeGreaterThan(0);
        c.Humidity.Should().Be(0);
        c.Haze.Should().Be(0);
        c.Dust.Should().Be(0);
        forecast.Temperatures[0].Temperature.Should().Be(8.5);
    }

    [Theory]
    [InlineData("")]
    [InlineData("not json")]
    [InlineData("""{ "version": 2, "source": "x", "fetched": 0, "altitude": 0, "slots": [] }""")]
    [InlineData(
        """{ "version": 1, "source": "x", "fetched": 0, "altitude": 0, "slots": [[0, 1]] }"""
    )]
    [InlineData(
        """{ "version": 1, "source": "x", "fetched": 0, "altitude": 0, "slots": [[0, 5, 0, 0, 0, 0, 0, 0, 0, 0, 0]] }"""
    )]
    [InlineData("""{ "version": 1, "source": "x", "fetched": 0, "altitude": 7, "slots": [] }""")]
    [InlineData("""{ "version": 1, "fetched": 0, "altitude": 0, "slots": [] }""")]
    [InlineData(
        """{ "version": 1, "source": "x", "fetched": 0, "altitude": 0, "slots": [], "temperatures": [[0, 500]] }"""
    )]
    public void I_get_nothing_from_a_written_forecast_that_is_not_quite_right(string json)
    {
        // Act & Assert
        WeatherForecast.TryRead(json).Should().BeNull();
    }
}
