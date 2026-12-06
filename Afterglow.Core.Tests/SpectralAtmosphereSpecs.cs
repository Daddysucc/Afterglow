using System;
using System.Globalization;
using System.Text.Json;
using AwesomeAssertions;
using Xunit;

namespace Afterglow.Core.Tests;

public class SpectralAtmosphereSpecs
{
    private static readonly GeoLocation Seattle = new(47.6062, -122.3321);

    private static JsonElement Json(string text) => JsonDocument.Parse(text).RootElement.Clone();

    [Fact]
    public void I_keep_dawn_brightness_monotonically_rising_without_twilight_dips()
    {
        var instant = new DateTimeOffset(2026, 6, 15, 12, 0, 0, TimeSpan.Zero);
        double prevZenithLum = -1;
        double prevHorizonLum = -1;

        for (var elev = -20.0; elev <= 5.0; elev += 0.5)
        {
            var gradient = DynamicWallpaper.ComputeSkyGradient(
                elev,
                65.0,
                instant,
                Seattle,
                SkyConditions.Clear,
                includeMoonlight: false,
                includeLightPollution: false,
                includeAurora: false
            );

            var zenithLum = Luminance(gradient.Zenith);
            var horizonLum = Luminance(gradient.Horizon);

            zenithLum.Should().BeGreaterThanOrEqualTo(prevZenithLum - 1e-4);
            horizonLum.Should().BeGreaterThanOrEqualTo(prevHorizonLum - 3e-3);
            prevZenithLum = zenithLum;
            prevHorizonLum = horizonLum;
        }
    }

    [Fact]
    public void I_apply_hunt_effect_finish_to_clear_skies_while_keeping_overcast_neutral()
    {
        var instant = new DateTimeOffset(2026, 6, 15, 19, 0, 0, TimeSpan.Zero);
        var clear = DynamicWallpaper.ComputeSkyGradient(
            35.0,
            180.0,
            instant,
            Seattle,
            SkyConditions.Clear,
            includeMoonlight: false,
            includeLightPollution: false
        );
        var overcast = DynamicWallpaper.ComputeSkyGradient(
            35.0,
            180.0,
            instant,
            Seattle,
            new SkyConditions(LowClouds: 1, CloudThickness: 0.65),
            includeMoonlight: false,
            includeLightPollution: false
        );
        var storm = DynamicWallpaper.ComputeSkyGradient(
            35.0,
            180.0,
            instant,
            Seattle,
            new SkyConditions(LowClouds: 1, MidClouds: 1, Rain: 1, Storm: 1, CloudThickness: 1),
            includeMoonlight: false,
            includeLightPollution: false
        );

        (clear.Zenith.Blue - clear.Zenith.Red).Should().BeGreaterThan(85);
        ChromaSpread(overcast.Zenith).Should().BeLessThan(35);
        ChromaSpread(overcast.Horizon).Should().BeLessThan(25);
        ChromaSpread(storm.Horizon).Should().BeLessThan(35);
    }

    [Fact]
    public void I_match_real_viewing_azimuths_including_ninety_degree_deep_blue_and_antisolar_belt_of_venus()
    {
        var instant = new DateTimeOffset(2026, 6, 15, 4, 0, 0, TimeSpan.Zero);
        var solar = new SolarPosition(Elevation: -2.0, Azimuth: 295.0);
        var lunar = new LunarPosition(-30.0, 0.0, 0.0, 180.0);

        var facingSun = SpectralAtmosphere.ComputeGradient(
            solar,
            lunar,
            SkyConditions.Clear,
            Seattle,
            instant,
            includeMoonlight: false,
            viewAzimuthDeg: 295.0
        );
        var rightAngle = SpectralAtmosphere.ComputeGradient(
            solar,
            lunar,
            SkyConditions.Clear,
            Seattle,
            instant,
            includeMoonlight: false,
            viewAzimuthDeg: 25.0
        );
        var antisolar = SpectralAtmosphere.ComputeGradient(
            solar,
            lunar,
            SkyConditions.Clear,
            Seattle,
            instant,
            includeMoonlight: false,
            viewAzimuthDeg: 115.0
        );

        facingSun.GlowStrength.Should().BeGreaterThan(0.5);
        rightAngle.GlowStrength.Should().BeLessThan(facingSun.GlowStrength);
        antisolar.GlowStrength.Should().Be(0);
        antisolar.GlowSpread.Should().Be(facingSun.GlowSpread);
        facingSun.Horizon.Red.Should().BeGreaterThan(rightAngle.Horizon.Red);
        rightAngle.Horizon.Red.Should().BeGreaterThan(antisolar.Horizon.Red);
        antisolar.Horizon.Red.Should().BeGreaterThanOrEqualTo(antisolar.Horizon.Blue);
        antisolar.Zenith.Blue.Should().BeGreaterThan(antisolar.Zenith.Red);
        (facingSun.Horizon.Red - facingSun.Horizon.Blue)
            .Should()
            .BeGreaterThan(rightAngle.Horizon.Red - rightAngle.Horizon.Blue);
    }

    [Fact]
    public void I_let_distant_horizon_clouds_and_mountain_ridges_modulate_sunset_glow()
    {
        var instant = new DateTimeOffset(2026, 6, 15, 4, 0, 0, TimeSpan.Zero);

        var clearWest = DynamicWallpaper.ComputeSkyGradient(
            -1.0,
            270.0,
            instant,
            Seattle,
            new SkyConditions(HighClouds: 0.75, HorizonSunClearness: 1.0)
        );
        var blockedWest = DynamicWallpaper.ComputeSkyGradient(
            -1.0,
            270.0,
            instant,
            Seattle,
            new SkyConditions(HighClouds: 0.75, HorizonSunClearness: 0.0)
        );
        var noRidge = DynamicWallpaper.ComputeSkyGradient(
            1.5,
            270.0,
            instant,
            Seattle,
            new SkyConditions(HorizonRidgeAngleDeg: 0.0)
        );
        var ridgeShadowed = DynamicWallpaper.ComputeSkyGradient(
            1.5,
            270.0,
            instant,
            Seattle,
            new SkyConditions(HorizonRidgeAngleDeg: 5.5)
        );

        clearWest.GlowStrength.Should().BeGreaterThan(blockedWest.GlowStrength);
        noRidge.GlowStrength.Should().BeGreaterThan(ridgeShadowed.GlowStrength);
    }

    [Fact]
    public void I_use_raw_aerosol_optical_depth_and_eclipse_coverage_physically()
    {
        var instant = new DateTimeOffset(2026, 6, 15, 19, 0, 0, TimeSpan.Zero);
        var cleanAir = DynamicWallpaper.ComputeSkyGradient(
            35.0,
            180.0,
            instant,
            Seattle,
            new SkyConditions(AerosolOpticalDepth550: 0.05)
        );
        var heavyAod = DynamicWallpaper.ComputeSkyGradient(
            35.0,
            180.0,
            instant,
            Seattle,
            new SkyConditions(AerosolOpticalDepth550: 0.90)
        );

        heavyAod.GlowSpread.Should().BeGreaterThan(cleanAir.GlowSpread);
        (cleanAir.Zenith.Blue - cleanAir.Zenith.Red)
            .Should()
            .BeGreaterThan(heavyAod.Zenith.Blue - heavyAod.Zenith.Red);

        var midday = DynamicWallpaper.ComputeSkyGradient(
            45.0,
            180.0,
            instant,
            Seattle,
            SkyConditions.Clear
        );
        var totalEclipse = DynamicWallpaper.ComputeSkyGradient(
            45.0,
            180.0,
            instant,
            Seattle,
            new SkyConditions(EclipseCoverage: 0.99)
        );
        Luminance(totalEclipse.Zenith).Should().BeLessThan(Luminance(midday.Zenith) * 0.25);
    }

    [Fact]
    public void I_compute_noaa_solar_lunar_geomagnetic_and_horizon_geometry_accurately()
    {
        var greenwich = new GeoLocation(51.48, 0.0);
        var equinoxNoon = new DateTimeOffset(2026, 3, 20, 12, 7, 0, TimeSpan.Zero);
        var solar = Astronomy.ComputeSolarPosition(greenwich, equinoxNoon);
        solar.Elevation.Should().BeApproximately(38.5, 0.6);
        solar.Azimuth.Should().BeInRange(175.0, 185.0);

        var moon = Astronomy.ComputeLunarPosition(greenwich, equinoxNoon);
        moon.Illumination.Should().BeInRange(0.0, 1.0);
        moon.Azimuth.Should().BeInRange(0.0, 360.0);

        Astronomy
            .ComputeGeomagneticLatitude(new GeoLocation(69.65, 18.96)) // Tromso
            .Should()
            .BeGreaterThan(Astronomy.ComputeGeomagneticLatitude(Seattle));

        var offsetNorth = Astronomy.ComputeHorizonOffsetLatLon(Seattle, 0.0, 111.0);
        offsetNorth.Latitude.Should().BeGreaterThan(Seattle.Latitude + 0.9);
        offsetNorth.Longitude.Should().BeApproximately(Seattle.Longitude, 0.02);
    }

    [Fact]
    public void I_build_and_interpolate_a_25_point_open_meteo_horizon_ridge_profile()
    {
        var url = HorizonProfile.BuildElevationUrl(Seattle);
        url.Should().Contain("https://api.open-meteo.com/v1/elevation?latitude=");

        var elevs = new double[25];
        elevs[0] = 50.0;
        // Bearing index 6 (270 deg West) at index 1 + 6 * 3 + 1 (40 km) = 20 -> 2500 m peak
        elevs[1 + 6 * 3 + 1] = 2500.0;
        var payload = Json($$"""{"elevation":[{{string.Join(',', elevs)}}]}""");

        var profile = HorizonProfile.Parse(Seattle, payload);
        profile.Should().NotBeNull();
        profile!.GetRidgeAngleAt(270.0).Should().BeGreaterThan(3.0);
        profile.GetRidgeAngleAt(90.0).Should().BeApproximately(0.0, 1e-6);
        profile
            .GetRidgeAngleAt(247.5)
            .Should()
            .BeApproximately(profile.GetRidgeAngleAt(270.0) * 0.5, 1e-6);
    }

    [Fact]
    public void I_keep_light_pollution_wind_independent_for_major_cities_and_dark_in_rural_mountains()
    {
        var seattleBaseline = LightPollutionCatalog.EstimateBaseline(Seattle, 40.0);
        var ruralDesert = LightPollutionCatalog.EstimateBaseline(
            new GeoLocation(38.5, -115.5),
            1800.0
        );

        seattleBaseline.Should().BeGreaterThan(0.70);
        ruralDesert.Should().BeLessThan(0.05);

        // Windy night blowing NO2 to 0 should still retain at least 65% of the geographic urban baseline
        var windyNight = LightPollutionCatalog.CombineWithNo2(seattleBaseline, 0.0, hasNo2: true);
        windyNight.Should().BeGreaterThanOrEqualTo(seattleBaseline * 0.65 - 1e-9);
        windyNight.Should().BeGreaterThan(0.45);
    }

    [Fact]
    public void I_only_send_the_aviation_weather_my_location_to_about_10_km()
    {
        // Act (two places a couple of kilometers apart, in the same 0.1° cell)
        var url = MetarObservation.BuildBboxUrl(Seattle);
        var nearbyUrl = MetarObservation.BuildBboxUrl(new GeoLocation(47.6249, -122.3488));

        // Assert
        nearbyUrl.Should().Be(url);
        url.Should().NotContain("47.61").And.NotContain("122.33");
        url.Should().Contain("bbox=47.10,").And.Contain(",48.10,");
    }

    [Fact]
    public void I_parse_nearest_metar_and_blend_it_conservatively_into_live_conditions()
    {
        var now = new DateTimeOffset(2026, 6, 15, 18, 30, 0, TimeSpan.Zero);
        var url = MetarObservation.BuildBboxUrl(Seattle);
        url.Should().Contain("aviationweather.gov/api/data/metar?bbox=");

        var payload = Json(
            $$"""
            [
              {
                "icaoId": "KSEA",
                "lat": 47.450,
                "lon": -122.309,
                "obsTime": {{now.AddMinutes(-12).ToUnixTimeSeconds()}},
                "visib": 2.0,
                "wxString": "+RA BR",
                "temp": 11.0,
                "dewp": 10.0,
                "altim": 1004.2,
                "clouds": [
                  { "cover": "OVC", "base": 1200 }
                ]
              }
            ]
            """
        );

        var metar = MetarObservation.ParseNearest(Seattle, now, payload);
        metar.Should().NotBeNull();
        metar!.StationId.Should().Be("KSEA");
        metar.LowClouds.Should().BeGreaterThan(0.9);
        metar.Rain.Should().BeGreaterThan(0.5);

        var blended = metar.BlendInto(SkyConditions.Clear, now);
        blended.LowClouds.Should().BeGreaterThan(0.4);
        blended.Rain.Should().BeGreaterThan(0.25);
        blended.VisibilityKm.Should().BeLessThan(5.0);
    }

    [Theory]
    // An automated station's "clear" only covers what it can see (below about 12,000 ft)
    [InlineData("""[ { "cover": "CLR" } ]""", 0.0, null, null)]
    [InlineData("""[ { "cover": "NCD" } ]""", 0.0, null, null)]
    [InlineData("""[ { "cover": "CAVOK" } ]""", 0.0, null, null)]
    // An observer's "sky clear" covers the whole sky
    [InlineData("""[ { "cover": "SKC" } ]""", 0.0, 0.0, 0.0)]
    // Layers above the highest one reported are unknown (hidden or out of range)
    [InlineData("""[ { "cover": "FEW", "base": 3000 } ]""", 0.18, null, null)]
    [InlineData("""[ { "cover": "OVC", "base": 1200 } ]""", 1.0, null, null)]
    // Layers below one that was seen are known to be clear
    [InlineData("""[ { "cover": "BKN", "base": 9000 } ]""", 0.0, 0.78, null)]
    [InlineData("""[ { "cover": "SCT", "base": 25000 } ]""", 0.0, 0.0, 0.45)]
    [InlineData(
        """[ { "cover": "FEW", "base": 3000 }, { "cover": "SCT", "base": 25000 } ]""",
        0.18,
        0.0,
        0.45
    )]
    public void I_only_take_the_cloud_layers_a_metar_station_actually_reports(
        string clouds,
        double? low,
        double? mid,
        double? high
    )
    {
        var now = new DateTimeOffset(2026, 6, 15, 18, 30, 0, TimeSpan.Zero);
        var payload = Json(
            $$"""
            [
              {
                "icaoId": "KSEA",
                "lat": 47.450,
                "lon": -122.309,
                "obsTime": {{now.AddMinutes(-12).ToUnixTimeSeconds()}},
                "clouds": {{clouds}}
              }
            ]
            """
        );

        var metar = MetarObservation.ParseNearest(Seattle, now, payload);

        metar.Should().NotBeNull();
        metar!.LowClouds.Should().Be(low);
        metar.MidClouds.Should().Be(mid);
        metar.HighClouds.Should().Be(high);
    }

    [Theory]
    // A thunderstorm in the vicinity isn't one overhead, and brings no rain here
    [InlineData("VCTS", 0.0, 0.25, null)]
    // Shallow fog or fog in patches leaves most of the sky clear
    [InlineData("MIFG", 0.0, null, 0.30)]
    [InlineData("BCFG", 0.0, null, 0.30)]
    // Mist alone means nothing is falling
    [InlineData("BR", 0.0, null, 0.42)]
    // A thunderstorm with heavy rain, as before
    [InlineData("+TSRA", 0.90, 0.95, null)]
    public void I_decode_metar_weather_groups_with_their_qualifiers(
        string wx,
        double rain,
        double? storm,
        double? fog
    )
    {
        var now = new DateTimeOffset(2026, 6, 15, 18, 30, 0, TimeSpan.Zero);
        var payload = Json(
            $$"""
            [
              {
                "icaoId": "KSEA",
                "lat": 47.450,
                "lon": -122.309,
                "obsTime": {{now.AddMinutes(-5).ToUnixTimeSeconds()}},
                "wxString": "{{wx}}"
              }
            ]
            """
        );

        var metar = MetarObservation.ParseNearest(Seattle, now, payload)!;

        metar.Rain.Should().BeApproximately(rain, 1e-9);
        metar.Storm.Should().Be(storm);
        if (fog is { } expectedFog)
            metar.Fog.Should().BeApproximately(expectedFog, 1e-9);
        else
            metar.Fog.Should().BeNull();
    }

    [Fact]
    public void I_trust_fog_seen_at_the_station_over_a_forecast_that_misses_it()
    {
        var now = new DateTimeOffset(2026, 12, 6, 5, 30, 0, TimeSpan.Zero);
        MetarObservation Station(string wx, string visib) =>
            MetarObservation.ParseNearest(
                Seattle,
                now,
                Json(
                    $$"""
                    [
                      {
                        "icaoId": "KXXX",
                        "lat": {{Seattle.Latitude}},
                        "lon": {{Seattle.Longitude}},
                        "obsTime": {{now.ToUnixTimeSeconds()}},
                        "wxString": "{{wx}}",
                        "visib": "{{visib}}"
                      }
                    ]
                    """
                )
            )!;

        // A nearby, fresh report counts for 0.78 of the blend, and fog it sees for 0.85
        var foggy = Station("FG", "1/4");
        foggy
            .BlendInto(SkyConditions.Clear, now)
            .Fog.Should()
            .BeApproximately(foggy.Fog!.Value * 0.85, 1e-9);

        var clear = Station("", "10");
        clear
            .BlendInto(SkyConditions.Clear with { Fog = 1 }, now)
            .Fog.Should()
            .BeApproximately(1.0 - 0.78, 1e-9);
    }

    [Fact]
    public void I_take_a_visibility_of_at_least_six_miles_as_a_lower_bound_and_infer_no_haze_from_it()
    {
        var now = new DateTimeOffset(2026, 6, 15, 18, 30, 0, TimeSpan.Zero);
        var payload = Json(
            $$"""
            [
              {
                "icaoId": "KSEA",
                "lat": 47.450,
                "lon": -122.309,
                "obsTime": {{now.AddMinutes(-5).ToUnixTimeSeconds()}},
                "visib": "6+"
              }
            ]
            """
        );

        var metar = MetarObservation.ParseNearest(Seattle, now, payload)!;

        metar.IsVisibilityLowerBound.Should().BeTrue();
        metar.Haze.Should().BeNull();

        // It can raise how far the forecast says one can see, but never lower it
        metar
            .BlendInto(SkyConditions.Clear with { VisibilityKm = 30 }, now)
            .VisibilityKm.Should()
            .Be(30);
        metar
            .BlendInto(SkyConditions.Clear with { VisibilityKm = 4 }, now)
            .VisibilityKm.Should()
            .BeGreaterThan(4);
    }

    [Fact]
    public void I_keep_forecast_high_clouds_when_a_nearby_automated_station_reports_clear()
    {
        var now = new DateTimeOffset(2026, 6, 15, 18, 30, 0, TimeSpan.Zero);
        var payload = Json(
            $$"""
            [
              {
                "icaoId": "KSEA",
                "lat": 47.450,
                "lon": -122.309,
                "obsTime": {{now.AddMinutes(-5).ToUnixTimeSeconds()}},
                "altim": 1030.0,
                "clouds": [ { "cover": "CLR" } ]
              }
            ]
            """
        );
        var forecast = SkyConditions.Clear with
        {
            LowClouds = 0.3,
            HighClouds = 0.6,
            PressureHpa = 840.0,
        };

        var blended = MetarObservation
            .ParseNearest(Seattle, now, payload)!
            .BlendInto(forecast, now);

        blended.HighClouds.Should().Be(0.6);
        blended.LowClouds.Should().BeLessThan(0.3);
        // (the station's pressure is reduced to sea level, so it's not the pressure at the ground)
        blended.PressureHpa.Should().Be(840.0);
    }

    [Fact]
    public void I_prefer_instant_radiation_current_snapshot_and_four_point_horizon_ring()
    {
        var t0 = new DateTimeOffset(2026, 6, 15, 18, 0, 0, TimeSpan.Zero);
        var t0Unix = t0.ToUnixTimeSeconds().ToString(CultureInfo.InvariantCulture);
        var t1Unix = t0.AddHours(1).ToUnixTimeSeconds().ToString(CultureInfo.InvariantCulture);

        var weatherUrls = WeatherForecast.GetWeatherUrls(Seattle);
        weatherUrls[0].Should().Contain("shortwave_radiation_instant");
        weatherUrls[0].Should().Contain("total_column_integrated_water_vapour");
        weatherUrls[0].Should().Contain("boundary_layer_height");
        weatherUrls[0].Should().Contain("current=");

        var aqUrls = WeatherForecast.GetAirQualityUrls(Seattle);
        aqUrls[0].Should().Contain("uv_index_clear_sky");
        aqUrls[0].Should().Contain("sulphur_dioxide");

        var ringUrl = WeatherForecast.GetHorizonRingUrl(Seattle);
        ringUrl.Should().Contain("api.open-meteo.com/v1/forecast");

        var weatherJson = Json(
            $$"""
            {
              "utc_offset_seconds": 0,
              "elevation": 56.0,
              "hourly": {
                "time": [{{t0Unix}}, {{t1Unix}}],
                "weather_code": [3, 0],
                "cloud_cover_low": [80, 10],
                "cloud_cover_mid": [20, 10],
                "cloud_cover_high": [10, 80],
                "shortwave_radiation": [50, 50],
                "shortwave_radiation_instant": [600, 700],
                "direct_radiation_instant": [480, 580],
                "diffuse_radiation_instant": [120, 120],
                "total_column_integrated_water_vapour": [28.0, 22.0],
                "boundary_layer_height": [900.0, 1100.0],
                "rain": [0.0, 0.0],
                "snowfall": [0.0, 0.0],
                "temperature_2m": [16.0, 18.0]
              },
              "current": {
                "time": {{t0Unix}},
                "weather_code": 0,
                "cloud_cover": 15,
                "cloud_cover_low": 10,
                "cloud_cover_mid": 10,
                "cloud_cover_high": 30,
                "temperature_2m": 19.0
              }
            }
            """
        );

        var airJson = Json(
            $$"""
            {
              "hourly": {
                "time": [{{t0Unix}}, {{t1Unix}}],
                "aerosol_optical_depth": [0.42, 0.25],
                "dust": [5.0, 4.0],
                "ozone": [310.0, 310.0],
                "nitrogen_dioxide": [14.0, 12.0],
                "sulphur_dioxide": [8.0, 6.0],
                "uv_index": [4.0, 5.0],
                "uv_index_clear_sky": [5.0, 5.0]
              }
            }
            """
        );

        var ringJson = Json(
            $$$"""
            [
              {"hourly":{"time":[{{{t0Unix}}},{{{t1Unix}}}],"cloud_cover_low":[0,0],"cloud_cover_mid":[0,0]}},
              {"hourly":{"time":[{{{t0Unix}}},{{{t1Unix}}}],"cloud_cover_low":[0,0],"cloud_cover_mid":[0,0]}},
              {"hourly":{"time":[{{{t0Unix}}},{{{t1Unix}}}],"cloud_cover_low":[0,0],"cloud_cover_mid":[0,0]}},
              {"hourly":{"time":[{{{t0Unix}}},{{{t1Unix}}}],"cloud_cover_low":[100,100],"cloud_cover_mid":[100,100]}}
            ]
            """
        );

        var forecast = WeatherForecast.Parse(weatherJson, airJson, horizonRing: ringJson);
        var cond = forecast.GetAt(t0);
        cond.Should().NotBeNull();
        cond!.Value.ShortwaveRadiationWm2.Should().BeInRange(590.0, 660.0);
        cond.Value.ColumnWaterVaporKgM2.Should().BeInRange(22.0, 29.0);
        cond.Value.BoundaryLayerHeightM.Should().BeInRange(890.0, 1110.0);
        cond.Value.AerosolOpticalDepth550.Should().BeInRange(0.24, 0.43);
        cond.Value.UvTransmittance.Should().BeInRange(0.79, 1.0);
        cond.Value.So2UgM3.Should().BeInRange(5.9, 8.1);

        forecast.GetHorizonClearnessAt(t0, 90.0).Should().BeApproximately(1.0, 1e-6);
        forecast.GetHorizonClearnessAt(t0, 270.0).Should().BeApproximately(0.0, 1e-6);

        var saved = forecast.Write("Open-Meteo", t0);
        var roundTripped = WeatherForecast.TryRead(saved);
        roundTripped.Should().NotBeNull();
        roundTripped!
            .Value.Forecast.GetHorizonClearnessAt(t0, 270.0)
            .Should()
            .BeApproximately(0.0, 1e-6);
        roundTripped
            .Value.Forecast.GetAt(t0)!
            .Value.AerosolOpticalDepth550.Should()
            .BeInRange(0.24, 0.43);
    }

    [Fact]
    public void I_flip_default_solar_glow_orientation_for_southern_hemisphere_and_handle_polar_sun()
    {
        var instant = new DateTimeOffset(2026, 6, 21, 12, 0, 0, TimeSpan.Zero);
        var north = DynamicWallpaper.ComputeSkyGradient(
            5.0,
            90.0,
            instant,
            new GeoLocation(47.6, -122.3),
            SkyConditions.Clear
        );
        var south = DynamicWallpaper.ComputeSkyGradient(
            5.0,
            90.0,
            instant,
            new GeoLocation(-33.9, 151.2),
            SkyConditions.Clear
        );
        north.SunHorizontalPosition.Should().BeLessThan(0.5);
        south.SunHorizontalPosition.Should().BeGreaterThan(0.5);

        // Polar midnight sun & polar night stay continuously in Day and Night stages without NaNs
        var svalbardSummer = SolarTimes.Calculate(
            new GeoLocation(78.22, 15.63),
            new DateTimeOffset(2026, 6, 21, 12, 0, 0, TimeSpan.Zero)
        );
        var svalbardWinter = SolarTimes.Calculate(
            new GeoLocation(78.22, 15.63),
            new DateTimeOffset(2026, 12, 21, 12, 0, 0, TimeSpan.Zero)
        );

        svalbardSummer.Kind.Should().Be(SolarDayKind.MidnightSun);
        svalbardWinter.Kind.Should().Be(SolarDayKind.PolarNight);

        var dayCfg = new ColorConfiguration(6500, 1.0);
        var nightCfg = new ColorConfiguration(3400, 0.8);
        Cycle
            .GetPhase(svalbardSummer, TimeSpan.FromMinutes(40), 0.5, null, instant)
            .Should()
            .Be(new CyclePhase(CycleStage.Day, false));
        Cycle
            .InterpolateConfiguration(
                svalbardSummer,
                dayCfg,
                nightCfg,
                TimeSpan.FromMinutes(40),
                0.5,
                instant
            )
            .Should()
            .Be(dayCfg);
        Cycle
            .GetPhase(svalbardWinter, TimeSpan.FromMinutes(40), 0.5, null, instant)
            .Should()
            .Be(new CyclePhase(CycleStage.Night, false));
        Cycle
            .InterpolateConfiguration(
                svalbardWinter,
                dayCfg,
                nightCfg,
                TimeSpan.FromMinutes(40),
                0.5,
                instant
            )
            .Should()
            .Be(nightCfg);
    }

    [Fact]
    public void I_parse_fractional_metar_visibility_wrap_antimeridian_and_lift_unlisted_cities()
    {
        var suvaFiji = new GeoLocation(-18.14, 179.8);
        var now = new DateTimeOffset(2026, 6, 15, 18, 30, 0, TimeSpan.Zero);
        var payload = Json(
            $$"""
            [
              {
                "icaoId": "NFNA",
                "lat": -18.04,
                "lon": -179.9,
                "obsTime": {{now.AddMinutes(-5).ToUnixTimeSeconds()}},
                "visib": "1 1/2",
                "wxString": "+FG",
                "clouds": [ { "cover": "OVC", "base": 300 } ]
              }
            ]
            """
        );

        var metar = MetarObservation.ParseNearest(suvaFiji, now, payload, maxDistanceKm: 60.0);
        metar.Should().NotBeNull();
        metar!.DistanceKm.Should().BeLessThan(40.0);
        metar.VisibilityMeters.Should().BeApproximately(1.5 * 1609.34, 1.0);
        metar.Fog.Should().BeGreaterThan(0.5);

        // A mid-sized city (Wrocław) shows urban skyglow from its measured night lights alone,
        // and NO2 doesn't take it away
        var unlistedBaseline = LightPollutionCatalog.EstimateBaseline(new GeoLocation(51.1, 17.0));
        unlistedBaseline.Should().BeGreaterThan(0.5);
        LightPollutionCatalog
            .CombineWithNo2(unlistedBaseline, 30.0, hasNo2: true)
            .Should()
            .BeGreaterThan(0.5);
    }

    [Fact]
    public void I_see_less_city_glow_bounced_off_clouds_when_fog_or_mist_holds_it_down()
    {
        var instant = new DateTimeOffset(2026, 12, 6, 5, 40, 0, TimeSpan.Zero);
        var overcast = new SkyConditions(MidClouds: 1, HighClouds: 1, CloudThickness: 0.35);

        double ZenithLum(SkyConditions conditions) =>
            Luminance(
                DynamicWallpaper
                    .ComputeSkyGradient(
                        -52.0,
                        180.0,
                        instant,
                        Seattle,
                        conditions,
                        includeMoonlight: false,
                        includeLightPollution: true,
                        includeAurora: false
                    )
                    .Zenith
            );

        var noVisibility = ZenithLum(overcast);
        var clearAir = ZenithLum(overcast with { VisibilityKm = 30 });
        var mist = ZenithLum(overcast with { VisibilityKm = 3, Fog = 0.42 });
        var fog = ZenithLum(overcast with { VisibilityKm = 0.4, Fog = 0.85 });
        var snowfall = ZenithLum(overcast with { VisibilityKm = 0.4, Fog = 0.85, Snow = 1 });

        // Clear air barely dims it; mist a little; thick fog a lot
        clearAir.Should().BeGreaterThan(noVisibility * 0.97);
        mist.Should().BeLessThan(clearAir);
        fog.Should().BeLessThan(mist);
        // Falling snow, which also lowers visibility, isn't fog
        snowfall.Should().BeGreaterThan(fog);
    }

    [Fact]
    public void I_see_only_nearby_city_lights_through_fog_and_every_city_in_clear_air()
    {
        // Across the water from a big city, with a small town of its own
        var acrossTheSound = new GeoLocation(47.6011, -122.6305);

        var unknown = LightPollutionCatalog.EstimateBaseline(acrossTheSound);
        var clear = LightPollutionCatalog.EstimateBaseline(acrossTheSound, visibilityKm: 15);
        var fog = LightPollutionCatalog.EstimateBaseline(acrossTheSound, visibilityKm: 1.6);
        var cityClear = LightPollutionCatalog.EstimateBaseline(Seattle, visibilityKm: 15);
        var cityFog = LightPollutionCatalog.EstimateBaseline(Seattle, visibilityKm: 1.6);

        clear.Should().Be(unknown);
        fog.Should().BeLessThan(clear * 0.6);
        // In the city itself, its own lights are all around, so fog keeps more of its glow
        cityFog.Should().BeGreaterThan(fog * 1.5);
        (cityFog / cityClear).Should().BeGreaterThan(fog / clear);
    }

    [Fact]
    public void I_see_more_city_glow_bounced_off_low_clouds_than_off_high_ones()
    {
        var instant = new DateTimeOffset(2026, 12, 6, 5, 40, 0, TimeSpan.Zero);

        double ZenithLum(SkyConditions conditions) =>
            Luminance(
                DynamicWallpaper
                    .ComputeSkyGradient(
                        -52.0,
                        180.0,
                        instant,
                        Seattle,
                        conditions,
                        includeMoonlight: false,
                        includeLightPollution: true,
                        includeAurora: false
                    )
                    .Zenith
            );

        double CityGlow(SkyConditions conditions)
        {
            var withCity = ZenithLum(conditions);
            var withoutCity = Luminance(
                DynamicWallpaper
                    .ComputeSkyGradient(
                        -52.0,
                        180.0,
                        instant,
                        Seattle,
                        conditions,
                        includeMoonlight: false,
                        includeLightPollution: false,
                        includeAurora: false
                    )
                    .Zenith
            );
            return withCity - withoutCity;
        }

        var low = CityGlow(new SkyConditions(LowClouds: 1, CloudThickness: 0.6));
        var mid = CityGlow(new SkyConditions(MidClouds: 1, CloudThickness: 0.6));

        low.Should().BeGreaterThan(mid);
    }

    private static double Luminance(SkyColor c) =>
        0.2126 * Math.Pow(c.Red / 255.0, 2.2)
        + 0.7152 * Math.Pow(c.Green / 255.0, 2.2)
        + 0.0722 * Math.Pow(c.Blue / 255.0, 2.2);

    private static int ChromaSpread(SkyColor c) =>
        Math.Max(c.Red, Math.Max(c.Green, c.Blue)) - Math.Min(c.Red, Math.Min(c.Green, c.Blue));
}
