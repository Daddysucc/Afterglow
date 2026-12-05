namespace Afterglow.Models;

/// <summary>
/// Whether the app's windows are dark or light.
/// </summary>
public enum AppTheme
{
    /// <summary>The same as Windows' app mode (and changes along with it).</summary>
    System,

    Light,

    Dark,

    /// <summary>Light while the sun is up, dark from sunset to sunrise.</summary>
    Sun,
}
