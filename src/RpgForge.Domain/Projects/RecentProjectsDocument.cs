namespace RpgForge.Domain.Projects;

public sealed record RecentProjectEntry(
    Guid ProjectId,
    string Name,
    string DirectoryPath,
    DateTimeOffset LastOpenedAtUtc);

public sealed record RecentProjectsDocument
{
    public const int CurrentSchemaVersion = 1;
    public const int MaxRecentProjects = 10;

    public int SchemaVersion { get; }
    public IReadOnlyList<RecentProjectEntry> Entries { get; }

    public RecentProjectsDocument(int schemaVersion, IReadOnlyList<RecentProjectEntry> entries)
    {
        SchemaVersion = schemaVersion;
        Entries = Normalize(entries);
    }

    public static RecentProjectsDocument Empty() =>
        new(CurrentSchemaVersion, Array.Empty<RecentProjectEntry>());

    public RecentProjectsDocument AddOrTouch(RecentProjectEntry entry, StringComparer pathComparer)
    {
        var normalizedTarget = NormalizePathKey(entry.DirectoryPath);
        var updated = new List<RecentProjectEntry> { entry with { DirectoryPath = normalizedTarget, LastOpenedAtUtc = entry.LastOpenedAtUtc.ToUniversalTime() } };

        foreach (var existing in Entries)
        {
            if (!pathComparer.Equals(NormalizePathKey(existing.DirectoryPath), normalizedTarget))
            {
                updated.Add(existing);
            }
        }

        return new RecentProjectsDocument(CurrentSchemaVersion, updated);
    }

    public RecentProjectsDocument Remove(string directoryPath, StringComparer pathComparer)
    {
        var normalizedTarget = NormalizePathKey(directoryPath);
        var remaining = Entries
            .Where(e => !pathComparer.Equals(NormalizePathKey(e.DirectoryPath), normalizedTarget))
            .ToArray();

        return new RecentProjectsDocument(CurrentSchemaVersion, remaining);
    }

    public static string NormalizePathKey(string path)
    {
        if (string.IsNullOrWhiteSpace(path))
        {
            return string.Empty;
        }

        var full = Path.GetFullPath(path);
        return full.TrimEnd(Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar);
    }

    private static IReadOnlyList<RecentProjectEntry> Normalize(IReadOnlyList<RecentProjectEntry> entries)
    {
        var comparer = OperatingSystem.IsWindows() ? StringComparer.OrdinalIgnoreCase : StringComparer.Ordinal;
        var seen = new HashSet<string>(comparer);
        var result = new List<RecentProjectEntry>(MaxRecentProjects);

        foreach (var entry in entries
            .Where(e => e.ProjectId != Guid.Empty && !string.IsNullOrWhiteSpace(e.Name) && !string.IsNullOrWhiteSpace(e.DirectoryPath))
            .OrderByDescending(e => e.LastOpenedAtUtc))
        {
            var key = NormalizePathKey(entry.DirectoryPath);
            if (seen.Add(key))
            {
                result.Add(entry with { DirectoryPath = key, LastOpenedAtUtc = entry.LastOpenedAtUtc.ToUniversalTime() });
                if (result.Count == MaxRecentProjects)
                {
                    break;
                }
            }
        }

        return result;
    }
}
