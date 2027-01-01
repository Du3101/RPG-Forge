namespace RpgForge.Infrastructure.Persistence;

public static class SafePathValidator
{
    public static bool IsSafeRelativeModelPath(string? relativePath)
    {
        if (string.IsNullOrWhiteSpace(relativePath))
        {
            return false;
        }

        if (relativePath.StartsWith('/') || relativePath.StartsWith('\\'))
        {
            return false;
        }

        if (Path.IsPathRooted(relativePath))
        {
            return false;
        }

        // Reject Windows drive prefix (e.g. C:foo) or UNC paths.
        if (relativePath.Length >= 2 && char.IsAsciiLetter(relativePath[0]) && relativePath[1] == ':')
        {
            return false;
        }

        var normalized = relativePath.Replace('\\', '/');
        var segments = normalized.Split('/', StringSplitOptions.RemoveEmptyEntries);
        if (segments.Length == 0 || segments.Any(s => s is ".." or "."))
        {
            return false;
        }

        var lower = normalized.ToLowerInvariant();
        return lower.EndsWith(".glb", StringComparison.Ordinal) || lower.EndsWith(".gltf", StringComparison.Ordinal);
    }

    public static string? CombineUnderRoot(string rootDirectory, string relativePath)
    {
        if (!IsSafeRelativeModelPath(relativePath) || string.IsNullOrWhiteSpace(rootDirectory))
        {
            return null;
        }

        var fullRoot = Path.GetFullPath(rootDirectory)
            .TrimEnd(Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar) + Path.DirectorySeparatorChar;
        var candidate = Path.GetFullPath(Path.Combine(fullRoot, relativePath.Replace('/', Path.DirectorySeparatorChar)));

        var comparison = OperatingSystem.IsWindows() ? StringComparison.OrdinalIgnoreCase : StringComparison.Ordinal;
        return candidate.StartsWith(fullRoot, comparison) ? candidate : null;
    }
}
