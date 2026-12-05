using Afterglow.Models;
using Avalonia.Input;
using AwesomeAssertions;
using Xunit;

namespace Afterglow.Tests;

public class HotKeySpecs
{
    [Theory]
    [InlineData(PhysicalKey.ArrowUp, "Ctrl + Alt + ↑")]
    [InlineData(PhysicalKey.PageDown, "Ctrl + Alt + Page Down")]
    [InlineData(PhysicalKey.Digit5, "Ctrl + Alt + 5")]
    [InlineData(PhysicalKey.Digit0, "Ctrl + Alt + 0")]
    [InlineData(PhysicalKey.Digit9, "Ctrl + Alt + 9")]
    [InlineData(PhysicalKey.NumPad0, "Ctrl + Alt + Num 0")]
    [InlineData(PhysicalKey.NumPad9, "Ctrl + Alt + Num 9")]
    [InlineData(PhysicalKey.NumLock, "Ctrl + Alt + Num Lock")]
    [InlineData(PhysicalKey.NumPadAdd, "Ctrl + Alt + Num +")]
    [InlineData(PhysicalKey.PrintScreen, "Ctrl + Alt + Print Screen")]
    [InlineData(PhysicalKey.F11, "Ctrl + Alt + F11")]
    [InlineData(PhysicalKey.G, "Ctrl + Alt + G")]
    public void I_see_hotkeys_named_as_on_the_keyboard(PhysicalKey key, string expected)
    {
        // Arrange
        var hotKey = new HotKey(key, KeyModifiers.Control | KeyModifiers.Alt);

        // Act
        var text = hotKey.ToString();

        // Assert
        text.Should().Be(expected);
    }
}
