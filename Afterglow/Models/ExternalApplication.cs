using System;
using System.IO;

namespace Afterglow.Models;

public partial class ExternalApplication(string executableFilePath)
{
    public string ExecutableFilePath { get; } = NormalizeFilePath(executableFilePath);

    public string Name => Path.GetFileNameWithoutExtension(ExecutableFilePath);

    public override string ToString() => Name;
}

public partial class ExternalApplication
{
    private static string NormalizeFilePath(string filePath)
    {
        if (string.IsNullOrWhiteSpace(filePath))
            return filePath;

        try
        {
            return Path.GetFullPath(filePath);
        }
        catch (Exception ex)
            when (ex is ArgumentException or NotSupportedException or PathTooLongException)
        {
            return filePath;
        }
    }
}

public partial class ExternalApplication : IEquatable<ExternalApplication>
{
    public bool Equals(ExternalApplication? other)
    {
        if (ReferenceEquals(null, other))
            return false;
        if (ReferenceEquals(this, other))
            return true;

        return string.Equals(
            ExecutableFilePath,
            other.ExecutableFilePath,
            StringComparison.OrdinalIgnoreCase
        );
    }

    public override bool Equals(object? obj)
    {
        if (ReferenceEquals(null, obj))
            return false;
        if (ReferenceEquals(this, obj))
            return true;

        return obj.GetType() == GetType() && Equals((ExternalApplication)obj);
    }

    public override int GetHashCode() =>
        StringComparer.OrdinalIgnoreCase.GetHashCode(ExecutableFilePath);

    public static bool operator ==(ExternalApplication? a, ExternalApplication? b) => Equals(a, b);

    public static bool operator !=(ExternalApplication? a, ExternalApplication? b) => !(a == b);
}
