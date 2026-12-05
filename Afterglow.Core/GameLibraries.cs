using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using System.Text.Json;

namespace Afterglow.Core;

/// <summary>
/// Compares executable and folder paths the way Windows does: ignoring case, the direction of
/// slashes, repeated and trailing slashes, surrounding quotes, and the <c>\\?\</c> prefix.
/// </summary>
public static class GamePaths
{
    /// <summary>
    /// Normalizes a path for comparison, or returns <c>null</c> if it's blank. Folders lose their
    /// trailing slash (a drive root becomes e.g. <c>C:</c>). Case is kept: compare the results
    /// ignoring case.
    /// </summary>
    public static string? Normalize(string? path)
    {
        if (string.IsNullOrWhiteSpace(path))
            return null;

        var trimmed = path.Trim().Trim('"').Trim();
        if (trimmed.Length == 0)
            return null;

        var builder = new StringBuilder(trimmed.Length);
        foreach (var c in trimmed)
        {
            var separator = c is '/' or '\\';

            // Repeated slashes collapse into one, except the two that start a network path
            if (separator && builder.Length > 1 && builder[^1] == '\\')
                continue;

            builder.Append(separator ? '\\' : c);
        }

        var normalized = builder.ToString();

        // Long path prefix (\\?\C:\...), which the same path can come with or without
        if (normalized.StartsWith(@"\\?\", StringComparison.Ordinal))
            normalized = normalized[4..];

        normalized = normalized.TrimEnd('\\');
        return normalized.Length > 0 ? normalized : null;
    }

    /// <summary>
    /// Whether the path is inside the folder (at any depth), ignoring case. A folder is not
    /// inside itself, and a folder whose name merely starts the same (<c>Games2</c> for
    /// <c>Games</c>) doesn't count.
    /// </summary>
    public static bool IsInFolder(string? path, string? folder)
    {
        var normalizedPath = Normalize(path);
        var normalizedFolder = Normalize(folder);
        if (normalizedPath is null || normalizedFolder is null)
            return false;

        return normalizedPath.Length > normalizedFolder.Length + 1
            && normalizedPath.StartsWith(normalizedFolder, StringComparison.OrdinalIgnoreCase)
            && normalizedPath[normalizedFolder.Length] == '\\';
    }

    /// <summary>
    /// The file name of an executable (e.g. <c>game.exe</c>), from either a full path or a bare
    /// name, or <c>null</c> if it's blank.
    /// </summary>
    public static string? GetFileName(string? pathOrName)
    {
        var normalized = Normalize(pathOrName);
        if (normalized is null)
            return null;

        var separator = normalized.LastIndexOf('\\');
        var name = separator >= 0 ? normalized[(separator + 1)..] : normalized;
        return name.Length > 0 ? name : null;
    }

    // Whether the entry is a full path (as opposed to a bare file name)
    internal static bool IsPath(string normalized) =>
        normalized.Contains('\\') || normalized.Contains(':');

    // Folders below a drive's root (* stands for any one folder) that hold far more than games.
    // Windows and anything in it is left out on its own.
    private static readonly string[][] BroadFolders =
    [
        .. new[]
        {
            "Program Files",
            @"Program Files\Common Files",
            @"Program Files\WindowsApps",
            "Program Files (x86)",
            @"Program Files (x86)\Common Files",
            "ProgramData",
            "Users",
            @"Users\*",
            @"Users\*\AppData",
            @"Users\*\AppData\Local",
            @"Users\*\AppData\Local\Programs",
            @"Users\*\AppData\LocalLow",
            @"Users\*\AppData\Roaming",
            @"Users\*\Desktop",
            @"Users\*\Documents",
            @"Users\*\Downloads",
        }.Select(f => f.Split('\\')),
    ];

    /// <summary>
    /// Whether a folder can be taken as one that holds only games: a full path, on a drive
    /// (<c>D:\Games</c>) or a network share (<c>\\server\share\Games</c>), at least one folder
    /// below its root, and not one of Windows' own broad folders (Windows, Program Files,
    /// ProgramData, Users, a user's profile and its main folders). Any of those, or a drive's
    /// root, would make every application in it count as a game.
    /// </summary>
    public static bool IsSafeGameFolder(string? folder)
    {
        var normalized = Normalize(folder);
        if (normalized is null)
            return false;

        string[] segments;
        if (
            normalized.Length > 3
            && char.IsAsciiLetter(normalized[0])
            && normalized[1] == ':'
            && normalized[2] == '\\'
        )
        {
            segments = normalized[3..].Split('\\');
        }
        else if (normalized.StartsWith(@"\\", StringComparison.Ordinal))
        {
            // Server and share, then at least one folder (not a device path like \\.\C:)
            var parts = normalized[2..].Split('\\');
            if (parts.Length < 3 || parts[0] is "." or "?")
                return false;

            segments = parts[2..];
        }
        else
        {
            return false;
        }

        if (segments.Any(s => s.Trim().Length == 0 || s.Trim() is "." or ".."))
            return false;

        if (string.Equals(segments[0], "Windows", StringComparison.OrdinalIgnoreCase))
            return false;

        return !BroadFolders.Any(pattern =>
            pattern.Length == segments.Length
            && pattern
                .Zip(segments)
                .All(p =>
                    p.First == "*"
                    || string.Equals(p.First, p.Second, StringComparison.OrdinalIgnoreCase)
                )
        );
    }
}

/// <summary>
/// A game installed by the Epic Games Launcher.
/// </summary>
/// <param name="InstallLocation">The folder the game is installed in.</param>
/// <param name="LaunchExecutableFilePath">The full path of the executable it starts, if known.</param>
public readonly record struct EpicGame(string InstallLocation, string? LaunchExecutableFilePath);

/// <summary>
/// Reads where game stores install their games, from the files they keep. Every parser takes the
/// file's text (or <c>null</c> if it couldn't be read), and returns nothing, rather than throwing,
/// if it's missing or malformed.
/// </summary>
public static class GameLibraries
{
    /// <summary>
    /// The folders Steam installs games in (<c>steamapps\common</c> in each library), from its
    /// <c>steamapps\libraryfolders.vdf</c>. Both the current format (a <c>path</c> in each
    /// numbered library) and the old one (the path as the numbered value) are understood.
    /// </summary>
    public static IReadOnlyList<string> ParseSteamLibraryFolders(string? vdf)
    {
        if (string.IsNullOrWhiteSpace(vdf))
            return [];

        try
        {
            var root = KeyValuesParser.Parse(vdf);
            if (root is null)
                return [];

            var libraries = root.FirstOrDefault(e =>
                e.Key.Equals("libraryfolders", StringComparison.OrdinalIgnoreCase)
            ).Children;
            if (libraries is null)
                return [];

            var folders = new List<string>();
            foreach (var library in libraries)
            {
                // Other entries (e.g. "contentstatsid") aren't libraries
                if (!library.Key.All(char.IsAsciiDigit) || library.Key.Length == 0)
                    continue;

                var path =
                    library.Value
                    ?? library
                        .Children?.FirstOrDefault(e =>
                            e.Key.Equals("path", StringComparison.OrdinalIgnoreCase)
                        )
                        .Value;

                if (GamePaths.Normalize(path) is { } normalized)
                    folders.Add(normalized + @"\steamapps\common");
            }

            return Distinct(folders);
        }
        catch (Exception ex) when (ex is not OutOfMemoryException)
        {
            return [];
        }
    }

    /// <summary>
    /// A game installed by the Epic Games Launcher, from one of the <c>.item</c> manifests in
    /// its <c>Manifests</c> folder, or <c>null</c> if the manifest isn't for a game (e.g. Unreal
    /// Engine, whose categories don't include games) or can't be read.
    /// </summary>
    public static EpicGame? ParseEpicManifest(string? json)
    {
        if (string.IsNullOrWhiteSpace(json))
            return null;

        try
        {
            using var document = JsonDocument.Parse(
                json,
                new JsonDocumentOptions
                {
                    AllowTrailingCommas = true,
                    CommentHandling = JsonCommentHandling.Skip,
                }
            );

            var root = document.RootElement;
            if (root.ValueKind != JsonValueKind.Object)
                return null;

            if (
                root.TryGetProperty("AppCategories", out var categories)
                && categories.ValueKind == JsonValueKind.Array
                && !categories
                    .EnumerateArray()
                    .Any(c =>
                        c.ValueKind == JsonValueKind.String
                        && string.Equals(c.GetString(), "games", StringComparison.OrdinalIgnoreCase)
                    )
            )
            {
                return null;
            }

            // The executable is relative to the install location (e.g. "Binaries/Win64/Game.exe")
            return ToEpicGame(
                GetString(root, "InstallLocation"),
                GetString(root, "LaunchExecutable")
            );
        }
        catch (Exception ex) when (ex is not OutOfMemoryException)
        {
            return null;
        }
    }

    /// <summary>
    /// Games installed by Epic's newer launcher (<c>com.epicgames.eglv2</c>), from its
    /// <c>installations.jsonl</c>: one JSON object per line. Its format isn't documented, so the
    /// install location and executable are looked for under each spelling Epic has used
    /// (<c>InstallLocation</c>, <c>installLocation</c>, <c>install_location</c>, ...). Lines that
    /// can't be read, or that aren't games, are skipped.
    /// </summary>
    public static IReadOnlyList<EpicGame> ParseEpicInstallations(string? jsonl)
    {
        if (string.IsNullOrWhiteSpace(jsonl))
            return [];

        var games = new List<EpicGame>();

        foreach (var line in jsonl.Split('\n'))
        {
            if (string.IsNullOrWhiteSpace(line))
                continue;

            if (ParseEpicInstallation(line) is { } game)
                games.Add(game);
        }

        return games.DistinctBy(g => g.InstallLocation, StringComparer.OrdinalIgnoreCase).ToArray();
    }

    private static readonly string[] InstallLocationNames =
    [
        "InstallLocation",
        "installLocation",
        "install_location",
        "InstallPath",
        "installPath",
        "install_path",
        // Epic's preview installations file
        "dir",
    ];

    private static readonly string[] LaunchExecutableNames =
    [
        "LaunchExecutable",
        "launchExecutable",
        "launch_executable",
        "Executable",
        "executable",
    ];

    private static readonly string[] CategoriesNames =
    [
        "AppCategories",
        "appCategories",
        "app_categories",
        "categories",
    ];

    private static EpicGame? ParseEpicInstallation(string json)
    {
        try
        {
            using var document = JsonDocument.Parse(json, JsonOptions);
            var root = document.RootElement;
            if (root.ValueKind != JsonValueKind.Object)
                return null;

            if (
                FindProperty(root, CategoriesNames) is { ValueKind: JsonValueKind.Array } categories
                && !categories
                    .EnumerateArray()
                    .Any(c =>
                        c.ValueKind == JsonValueKind.String
                        && string.Equals(c.GetString(), "games", StringComparison.OrdinalIgnoreCase)
                    )
            )
            {
                return null;
            }

            return ToEpicGame(
                FindString(root, InstallLocationNames),
                FindString(root, LaunchExecutableNames)
            );
        }
        catch (Exception ex) when (ex is not OutOfMemoryException)
        {
            return null;
        }
    }

    private static JsonElement? FindProperty(JsonElement element, string[] names)
    {
        foreach (var name in names)
        {
            if (element.TryGetProperty(name, out var value))
                return value;
        }

        return null;
    }

    private static string? FindString(JsonElement element, string[] names) =>
        FindProperty(element, names) is { ValueKind: JsonValueKind.String } value
            ? value.GetString()
            : null;

    // The install folder must be a full path; the executable may be relative to it
    private static EpicGame? ToEpicGame(string? installLocation, string? launchExecutable)
    {
        var folder = GamePaths.Normalize(installLocation);
        if (folder is null || !GamePaths.IsPath(folder))
            return null;

        var executable = GamePaths.Normalize(launchExecutable);
        var executableFilePath =
            executable is null ? null
            : GamePaths.IsPath(executable) && executable.Contains(':') ? executable
            : folder + @"\" + executable.TrimStart('\\');

        return new EpicGame(folder, executableFilePath);
    }

    private static JsonDocumentOptions JsonOptions { get; } =
        new() { AllowTrailingCommas = true, CommentHandling = JsonCommentHandling.Skip };

    /// <summary>
    /// The folders Riot games are installed in, from Riot Client's
    /// <c>RiotClientInstalls.json</c> (in <c>%ProgramData%\Riot Games</c>), as the keys of its
    /// <c>associated_client</c> map. Riot Client's own folder isn't one of them.
    /// </summary>
    public static IReadOnlyList<string> ParseRiotClientInstalls(string? json)
    {
        if (string.IsNullOrWhiteSpace(json))
            return [];

        try
        {
            using var document = JsonDocument.Parse(
                json,
                new JsonDocumentOptions
                {
                    AllowTrailingCommas = true,
                    CommentHandling = JsonCommentHandling.Skip,
                }
            );

            if (
                document.RootElement.ValueKind != JsonValueKind.Object
                || !document.RootElement.TryGetProperty("associated_client", out var clients)
                || clients.ValueKind != JsonValueKind.Object
            )
            {
                return [];
            }

            var folders = new List<string>();
            foreach (var client in clients.EnumerateObject())
            {
                if (GamePaths.Normalize(client.Name) is { } folder && GamePaths.IsPath(folder))
                    folders.Add(folder);
            }

            return Distinct(folders);
        }
        catch (Exception ex) when (ex is not OutOfMemoryException)
        {
            return [];
        }
    }

    /// <summary>
    /// Folders that hold only games wherever they are, given the roots of the drives
    /// (e.g. <c>C:\</c>): the Xbox app's <c>XboxGames</c> folder on each drive.
    /// </summary>
    public static IReadOnlyList<string> GetFallbackFolders(IEnumerable<string?>? driveRoots) =>
        driveRoots is null
            ? []
            : Distinct(
                driveRoots
                    .Select(GamePaths.Normalize)
                    .OfType<string>()
                    .Select(root => root + @"\XboxGames")
            );

    private static string? GetString(JsonElement element, string name) =>
        element.TryGetProperty(name, out var value) && value.ValueKind == JsonValueKind.String
            ? value.GetString()
            : null;

    private static IReadOnlyList<string> Distinct(IEnumerable<string> paths) =>
        paths.Distinct(StringComparer.OrdinalIgnoreCase).ToArray();

    // A key with either a value or children, from Valve's KeyValues text format
    private readonly record struct KeyValue(
        string Key,
        string? Value,
        IReadOnlyList<KeyValue>? Children
    );

    // Valve's KeyValues text format: quoted or bare tokens, braces, and // comments
    private sealed class KeyValuesParser(string text)
    {
        private const int MaxDepth = 64;
        private int _position;

        // Returns null if the text is malformed
        public static IReadOnlyList<KeyValue>? Parse(string text)
        {
            var parser = new KeyValuesParser(text);
            var entries = parser.ParseEntries(0);
            return entries is not null && parser.NextToken(out _) is TokenKind.End ? entries : null;
        }

        private enum TokenKind
        {
            End,
            String,
            Open,
            Close,
            Invalid,
        }

        private List<KeyValue>? ParseEntries(int depth)
        {
            if (depth > MaxDepth)
                return null;

            var entries = new List<KeyValue>();
            while (true)
            {
                var position = _position;
                var kind = NextToken(out var key);

                if (kind is TokenKind.End or TokenKind.Close)
                {
                    // The closing brace (or the end) belongs to the caller
                    _position = position;
                    return entries;
                }

                if (kind is not TokenKind.String)
                    return null;

                switch (NextToken(out var value))
                {
                    case TokenKind.String:
                        entries.Add(new KeyValue(key!, value, null));
                        break;
                    case TokenKind.Open:
                        var children = ParseEntries(depth + 1);
                        if (children is null || NextToken(out _) is not TokenKind.Close)
                            return null;

                        entries.Add(new KeyValue(key!, null, children));
                        break;
                    default:
                        return null;
                }
            }
        }

        private TokenKind NextToken(out string? token)
        {
            token = null;

            while (_position < text.Length)
            {
                if (char.IsWhiteSpace(text[_position]))
                {
                    _position++;
                }
                else if (
                    text[_position] == '/'
                    && _position + 1 < text.Length
                    && text[_position + 1] == '/'
                )
                {
                    while (_position < text.Length && text[_position] != '\n')
                        _position++;
                }
                else
                {
                    break;
                }
            }

            if (_position >= text.Length)
                return TokenKind.End;

            var c = text[_position];
            if (c == '{')
            {
                _position++;
                return TokenKind.Open;
            }

            if (c == '}')
            {
                _position++;
                return TokenKind.Close;
            }

            var builder = new StringBuilder();

            if (c == '"')
            {
                _position++;
                while (_position < text.Length)
                {
                    var current = text[_position++];
                    if (current == '"')
                    {
                        token = builder.ToString();
                        return TokenKind.String;
                    }

                    if (current == '\\' && _position < text.Length)
                    {
                        var escaped = text[_position++];
                        builder.Append(
                            escaped switch
                            {
                                'n' => '\n',
                                't' => '\t',
                                _ => escaped,
                            }
                        );
                    }
                    else
                    {
                        builder.Append(current);
                    }
                }

                // Unterminated string
                return TokenKind.Invalid;
            }

            // Bare token, up to whitespace, a brace or a quote
            while (
                _position < text.Length
                && !char.IsWhiteSpace(text[_position])
                && text[_position] is not ('{' or '}' or '"')
            )
            {
                builder.Append(text[_position++]);
            }

            token = builder.ToString();
            return TokenKind.String;
        }
    }
}
