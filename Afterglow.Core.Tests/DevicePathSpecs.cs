using System;
using System.Collections.Generic;
using Afterglow.Core;
using AwesomeAssertions;
using Xunit;

namespace Afterglow.Core.Tests;

public class DevicePathSpecs
{
    private static readonly Dictionary<string, string> Drives = new()
    {
        ["C:"] = @"\Device\HarddiskVolume3",
        ["D:"] = @"\Device\HarddiskVolume1",
        ["E:"] = @"\Device\HarddiskVolume10",
    };

    // ---- Conversion ----

    [Theory]
    [InlineData(@"\Device\HarddiskVolume3\Windows\notepad.exe", @"C:\Windows\notepad.exe")]
    [InlineData(
        @"\Device\HarddiskVolume1\SteamLibrary\steamapps\common\Hades\Hades.exe",
        @"D:\SteamLibrary\steamapps\common\Hades\Hades.exe"
    )]
    [InlineData(@"\device\harddiskvolume3\Games\x.exe", @"C:\Games\x.exe")]
    public void I_can_get_an_ordinary_path_for_a_kernel_path(string kernelPath, string expected)
    {
        // Act & assert
        DevicePathMap.Convert(kernelPath, Drives).Should().Be(expected);
    }

    [Fact]
    public void I_get_the_drive_of_the_device_whose_whole_name_the_path_is_on()
    {
        // Act & assert (HarddiskVolume1 is not where HarddiskVolume10 is)
        DevicePathMap
            .Convert(@"\Device\HarddiskVolume10\Games\x.exe", Drives)
            .Should()
            .Be(@"E:\Games\x.exe");
    }

    [Fact]
    public void I_get_the_drive_letter_in_upper_case()
    {
        // Act & assert
        DevicePathMap
            .Convert(
                @"\Device\HarddiskVolume3\x.exe",
                new Dictionary<string, string> { ["c:"] = @"\Device\HarddiskVolume3\" }
            )
            .Should()
            .Be(@"C:\x.exe");
    }

    [Fact]
    public void I_can_get_a_network_path_for_a_kernel_path_on_the_network()
    {
        // Act & assert
        DevicePathMap
            .Convert(@"\Device\Mup\server\share\Games\x.exe", Drives)
            .Should()
            .Be(@"\\server\share\Games\x.exe");
    }

    [Theory]
    [InlineData(@"\??\C:\Games\x.exe", @"C:\Games\x.exe")]
    [InlineData(@"\\?\C:\Games\x.exe", @"C:\Games\x.exe")]
    [InlineData(@"C:\Games\x.exe", @"C:\Games\x.exe")]
    public void I_get_a_path_that_names_a_drive_already_as_it_is(string path, string expected)
    {
        // Act & assert
        DevicePathMap.Convert(path, Drives).Should().Be(expected);
    }

    [Theory]
    [InlineData(@"\Device\HarddiskVolume7\Games\x.exe")]
    [InlineData(@"\Device\HarddiskVolume3")]
    [InlineData(@"\Device\HarddiskVolume3\")]
    [InlineData(@"\Device\Mup\")]
    [InlineData(@"relative\x.exe")]
    [InlineData("")]
    [InlineData("   ")]
    [InlineData(null)]
    public void I_cannot_get_an_ordinary_path_for_a_path_on_no_known_drive(string? kernelPath)
    {
        // Act & assert
        DevicePathMap.Convert(kernelPath, Drives).Should().BeNull();
        DevicePathMap.Convert(kernelPath, null).Should().BeNull();
    }

    [Fact]
    public void I_cannot_get_an_ordinary_path_from_entries_that_are_not_drives()
    {
        // Arrange (e.g. other names that stand for devices)
        var devices = new Dictionary<string, string>
        {
            ["PhysicalDrive0"] = @"\Device\HarddiskVolume3",
        };

        // Act & assert
        DevicePathMap.Convert(@"\Device\HarddiskVolume3\x.exe", devices).Should().BeNull();
    }

    // ---- Looking the drives up ----

    private sealed class Clock
    {
        public DateTimeOffset Now { get; set; } = new(2026, 12, 5, 20, 0, 0, TimeSpan.Zero);
    }

    [Fact]
    public void I_get_the_drives_looked_up_once_for_paths_on_known_drives()
    {
        // Arrange
        var map = new DevicePathMap(
            () => Drives,
            () => DateTimeOffset.UnixEpoch,
            TimeSpan.FromSeconds(30)
        );

        // Act
        for (var i = 0; i < 10; i++)
            map.TryConvert(@"\Device\HarddiskVolume3\Games\x.exe").Should().Be(@"C:\Games\x.exe");

        // Assert
        map.LoadCount.Should().Be(1);
    }

    [Fact]
    public void I_get_the_drives_looked_up_again_when_a_path_on_a_new_drive_turns_up()
    {
        // Arrange (a drive is plugged in after the drives were looked up)
        var clock = new Clock();
        var drives = new Dictionary<string, string>(Drives);
        var map = new DevicePathMap(
            () => new Dictionary<string, string>(drives),
            () => clock.Now,
            TimeSpan.FromSeconds(30)
        );
        map.TryConvert(@"\Device\HarddiskVolume3\x.exe");

        drives["G:"] = @"\Device\HarddiskVolume12";
        clock.Now += TimeSpan.FromMinutes(1);

        // Act
        var path = map.TryConvert(@"\Device\HarddiskVolume12\Games\x.exe");

        // Assert
        path.Should().Be(@"G:\Games\x.exe");
        map.LoadCount.Should().Be(2);
    }

    [Fact]
    public void I_do_not_get_the_drives_looked_up_again_and_again_for_a_device_no_drive_stands_for()
    {
        // Arrange
        var clock = new Clock();
        var map = new DevicePathMap(() => Drives, () => clock.Now, TimeSpan.FromSeconds(30));

        // Act
        for (var i = 0; i < 10; i++)
        {
            map.TryConvert(@"\Device\HarddiskVolume7\x.exe").Should().BeNull();
            clock.Now += TimeSpan.FromSeconds(1);
        }

        var countBefore = map.LoadCount;
        clock.Now += TimeSpan.FromSeconds(30);
        map.TryConvert(@"\Device\HarddiskVolume7\x.exe");

        // Assert (once at first, and once more after the interval)
        countBefore.Should().Be(1);
        map.LoadCount.Should().Be(2);
    }

    [Fact]
    public void I_do_not_get_the_drives_looked_up_for_network_paths_or_paths_that_are_not_the_kernel_s()
    {
        // Arrange
        var clock = new Clock();
        var map = new DevicePathMap(() => Drives, () => clock.Now, TimeSpan.Zero);
        map.TryConvert(@"\Device\HarddiskVolume3\x.exe");

        // Act
        map.TryConvert(@"\Device\Mup\server\share\x.exe").Should().Be(@"\\server\share\x.exe");
        map.TryConvert(@"relative\x.exe").Should().BeNull();

        // Assert
        map.LoadCount.Should().Be(1);
    }

    [Fact]
    public void I_cannot_get_an_ordinary_path_when_the_drives_cannot_be_looked_up()
    {
        // Arrange
        var map = new DevicePathMap(
            () => throw new InvalidOperationException("Access denied"),
            () => DateTimeOffset.UnixEpoch,
            TimeSpan.FromSeconds(30)
        );

        // Act & assert
        map.TryConvert(@"\Device\HarddiskVolume3\x.exe").Should().BeNull();
        map.TryConvert(@"\??\C:\x.exe").Should().Be(@"C:\x.exe");
    }
}
