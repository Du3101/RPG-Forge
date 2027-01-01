namespace RpgForge.Infrastructure.Persistence;

public static class SafePathValidator
{
    public static bool IsSafeRelativeModelPath(string? relativePath)
    {
        if (!TryNormalizeSafeRelativePath(relativePath, out var lower))
        {
            return false;
        }

        return lower.EndsWith(".glb", StringComparison.Ordinal) || lower.EndsWith(".gltf", StringComparison.Ordinal);
    }

    private static readonly string[] AllowedGltfResourceExtensions = [".bin", ".png", ".jpg", ".jpeg", ".webp"];
    private static readonly string[] ForbiddenUriSchemes = ["http://", "https://", "file://", "ftp://"];

    public static bool IsSafeRelativeTexturePath(string? relativePath)
    {
        if (!TryNormalizeSafeRelativePath(relativePath, out var lower))
        {
            return false;
        }

        return lower.EndsWith(".png", StringComparison.Ordinal);
    }

    public static bool IsSafeRelativeGltfResourcePath(string? relativePath)
    {
        if (!TryNormalizeSafeRelativePath(relativePath, out var lower))
        {
            return false;
        }

        return AllowedGltfResourceExtensions.Any(ext => lower.EndsWith(ext, StringComparison.Ordinal));
    }

    public static string? CombineUnderRoot(string rootDirectory, string relativePath)
    {
        if (!IsSafeRelativeModelPath(relativePath) || string.IsNullOrWhiteSpace(rootDirectory))
        {
            return null;
        }

        return CombineNormalizedUnderRoot(rootDirectory, relativePath);
    }

    public static string? CombineTextureUnderRoot(string rootDirectory, string relativePath)
    {
        if (!IsSafeRelativeTexturePath(relativePath) || string.IsNullOrWhiteSpace(rootDirectory))
        {
            return null;
        }

        return CombineNormalizedUnderRoot(rootDirectory, relativePath);
    }

    public static string? CombineAllowedResourceUnderRoot(string rootDirectory, string relativePath)
    {
        if (!IsSafeRelativeGltfResourcePath(relativePath) || string.IsNullOrWhiteSpace(rootDirectory))
        {
            return null;
        }

        return CombineNormalizedUnderRoot(rootDirectory, relativePath);
    }

    public static bool TryDecodeAndCheckNoTraversal(string? rawRelativePath, out string normalizedRelative)
    {
        normalizedRelative = string.Empty;
        if (string.IsNullOrWhiteSpace(rawRelativePath) || rawRelativePath.Contains('\0'))
        {
            return false;
        }

        // Iteratively URL-decode to defeat double-encoded traversal (%252e%252e).
        var current = rawRelativePath;
        for (var i = 0; i < 4; i++)
        {
            string decoded;
            try
            {
                decoded = Uri.UnescapeDataString(current);
            }
            catch (UriFormatException)
            {
                return false;
            }

            if (string.Equals(decoded, current, StringComparison.Ordinal))
            {
                break;
            }

            current = decoded;
        }

        if (current.Contains('\0') || current.Contains('%'))
        {
            // Check raw percent escapes only if they decode to suspicious chars; allow harmless spaces/names?
            // Safer: reject remaining invalid percent encodings only if they represent path separators or dots.
            var lowerPct = current.ToLowerInvariant();
            if (lowerPct.Contains("%2e") || lowerPct.Contains("%2f") || lowerPct.Contains("%5c"))
            {
                return false;
            }
        }

        var lowerCurrent = current.ToLowerInvariant();
        if (ForbiddenUriSchemes.Any(s => lowerCurrent.StartsWith(s, StringComparison.Ordinal)))
        {
            return false;
        }

        // Reject any arbitrary URI scheme like "javascript:" or "C:" before checking segments.
        if (current.Contains(':'))
        {
            return false;
        }

        if (!TryNormalizeSafeRelativePath(current, out _))
        {
            return false;
        }

        normalizedRelative = current.Replace('\\', '/');
        return true;
    }

    private static bool TryNormalizeSafeRelativePath(string? relativePath, out string lowerNormalized)
    {
        lowerNormalized = string.Empty;
        if (string.IsNullOrWhiteSpace(relativePath) || relativePath.Contains('\0'))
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

        // Reject Windows drive prefix (e.g. C:foo), UNC paths, or arbitrary URI schemes.
        if (relativePath.Length >= 2 && char.IsAsciiLetter(relativePath[0]) && relativePath[1] == ':')
        {
            return false;
        }

        if (relativePath.Contains(':'))
        {
            return false;
        }

        var lowerRaw = relativePath.ToLowerInvariant();
        if (lowerRaw.Contains("%2e") || lowerRaw.Contains("%2f") || lowerRaw.Contains("%5c"))
        {
            return false;
        }

        var normalized = relativePath.Replace('\\', '/');
        var segments = normalized.Split('/', StringSplitOptions.RemoveEmptyEntries);
        if (segments.Length == 0 || segments.Any(s => s is ".." or "."))
        {
            return false;
        }

        lowerNormalized = normalized.ToLowerInvariant();
        return true;
    }

    private static string? CombineNormalizedUnderRoot(string rootDirectory, string relativePath)
    {
        var fullRoot = Path.GetFullPath(rootDirectory)
            .TrimEnd(Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar) + Path.DirectorySeparatorChar;
        var candidate = Path.GetFullPath(Path.Combine(fullRoot, relativePath.Replace('/', Path.DirectorySeparatorChar)));

        var comparison = OperatingSystem.IsWindows() ? StringComparison.OrdinalIgnoreCase : StringComparison.Ordinal;
        return candidate.StartsWith(fullRoot, comparison) ? candidate : null;
    }
}
