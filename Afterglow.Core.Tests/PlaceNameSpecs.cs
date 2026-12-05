using System.Text.Json;
using AwesomeAssertions;
using Xunit;

namespace Afterglow.Core.Tests;

public class PlaceNameSpecs
{
    private static string? GetName(string json) =>
        GeoLocation.GetPlaceName(JsonDocument.Parse(json).RootElement);

    [Fact]
    public void I_see_the_city_I_searched_for_rather_than_its_whole_address()
    {
        // Act
        var name = GetName(
            """
            {
              "name": "Seattle",
              "display_name": "Seattle, King County, Washington, United States",
              "address": { "city": "Seattle", "county": "King County", "state": "Washington" }
            }
            """
        );

        // Assert
        name.Should().Be("Seattle");
    }

    [Fact]
    public void I_see_the_town_or_village_I_live_in_when_it_isnt_a_city()
    {
        // Act
        var name = GetName(
            """{ "address": { "village": "Hallstatt", "county": "Gmunden District" } }"""
        );

        // Assert
        name.Should().Be("Hallstatt");
    }

    [Fact]
    public void I_see_the_place_I_searched_for_rather_than_its_country_when_it_isnt_in_a_town()
    {
        // Act
        var name = GetName(
            """
            {
              "name": "Tokyo",
              "display_name": "Tokyo, Japan",
              "address": { "province": "Tokyo", "country": "Japan" }
            }
            """
        );

        // Assert
        name.Should().Be("Tokyo");
    }

    [Fact]
    public void I_see_the_region_a_place_is_in_when_it_has_no_name_of_its_own()
    {
        // Act
        var name = GetName(
            """{ "address": { "county": "Gmunden District", "country": "Austria" } }"""
        );

        // Assert
        name.Should().Be("Gmunden District");
    }

    [Fact]
    public void I_see_a_name_even_when_the_place_found_has_no_address()
    {
        // Act
        var name = GetName("""{ "display_name": "Mount Rainier, Pierce County, Washington" }""");

        // Assert
        name.Should().Be("Mount Rainier");
    }

    [Fact]
    public void I_see_no_name_when_the_place_found_has_none()
    {
        // Act
        var name = GetName("""{ "address": { "city": " " }, "display_name": "" }""");

        // Assert
        name.Should().BeNull();
    }
}
