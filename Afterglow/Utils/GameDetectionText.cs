using System.Globalization;
using System.IO;
using Afterglow.Core;
using Afterglow.Localization;

namespace Afterglow.Utils;

/// <summary>
/// How a detected game reads in the interface.
/// </summary>
public static class GameDetectionText
{
    // Longest game name in the status sentence, so that it stays on its one line
    public const int MaxStatusNameLength = 20;

    /// <summary>
    /// The game's name: its window's title, or its executable's name (without <c>.exe</c>) while
    /// the window has no title yet.
    /// </summary>
    public static string GetName(GameDetection detection) =>
        !string.IsNullOrWhiteSpace(detection.Title)
            ? detection.Title.Trim()
            : Path.GetFileNameWithoutExtension(detection.ExeFileName);

    /// <summary>
    /// The name cut short to fit the status sentence (e.g. "Cyberpunk 2077 (C) …").
    /// </summary>
    public static string GetShortName(GameDetection detection)
    {
        var name = GetName(detection);
        return name.Length <= MaxStatusNameLength
            ? name
            : name[..(MaxStatusNameLength - 1)].TrimEnd() + "…";
    }

    /// <summary>
    /// Why it counts as a game, e.g. "Known to Game Bar", "Steam folder", "Launched by steam.exe".
    /// </summary>
    public static string GetReason(GameDetection detection, LocalizationManager localization)
    {
        var template = detection.Kind switch
        {
            GameMatchKind.KnownGame => localization.GameReasonKnownText,
            GameMatchKind.GameFolder => localization.GameReasonFolderText,
            GameMatchKind.Launcher => localization.GameReasonLauncherText,
            _ => null,
        };

        return template is null || string.IsNullOrWhiteSpace(detection.Detail)
            ? ""
            : string.Format(CultureInfo.CurrentCulture, template, detection.Detail);
    }

    /// <summary>
    /// Where the game is, or a note that it hides that.
    /// </summary>
    public static string GetPath(GameDetection detection, LocalizationManager localization) =>
        detection.ExecutableFilePath ?? localization.GamePathHiddenText;
}
