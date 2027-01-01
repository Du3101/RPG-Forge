using System.Text.Json;
using RpgForge.Application.Abstractions;
using RpgForge.Domain.Common;
using RpgForge.Domain.Projects;

namespace RpgForge.Infrastructure.Persistence;

public sealed class JsonRecentProjectsStore : IRecentProjectsStore
{
    private static readonly JsonSerializerOptions SerializerOptions = new()
    {
        WriteIndented = true,
        PropertyNamingPolicy = JsonNamingPolicy.CamelCase,
        ReadCommentHandling = JsonCommentHandling.Disallow,
        AllowTrailingCommas = false
    };

    private static readonly StringComparer PathComparer =
        OperatingSystem.IsWindows() ? StringComparer.OrdinalIgnoreCase : StringComparer.Ordinal;

    private readonly string _filePath;

    public JsonRecentProjectsStore(string? customFilePath = null)
    {
        if (!string.IsNullOrWhiteSpace(customFilePath))
        {
            _filePath = Path.GetFullPath(customFilePath);
            return;
        }

        var localAppData = Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData);
        _filePath = Path.Combine(localAppData, "RpgForge", "recent-projects.json");
    }

    public Task<LoadRecentProjectsResult> GetAllAsync(CancellationToken cancellationToken = default)
    {
        cancellationToken.ThrowIfCancellationRequested();

        if (!File.Exists(_filePath))
        {
            return Task.FromResult(new LoadRecentProjectsResult(Array.Empty<RecentProjectEntry>()));
        }

        try
        {
            var json = File.ReadAllText(_filePath, AtomicFileWriter.Utf8NoBom);
            var dto = JsonSerializer.Deserialize<RecentProjectsDto>(json, SerializerOptions);

            if (dto is null || dto.SchemaVersion != RecentProjectsDocument.CurrentSchemaVersion || dto.Entries is null)
            {
                BackupCorruptedFile();
                return Task.FromResult(new LoadRecentProjectsResult(
                    Array.Empty<RecentProjectEntry>(),
                    new AppWarning(WarningCode.RecentProjectsCorrupted)));
            }

            var entries = dto.Entries
                .Where(e => e is not null && e.ProjectId != Guid.Empty && !string.IsNullOrWhiteSpace(e.Name) && !string.IsNullOrWhiteSpace(e.DirectoryPath))
                .Select(e => new RecentProjectEntry(e!.ProjectId, e.Name!, e.DirectoryPath!, e.LastOpenedAtUtc))
                .ToArray();

            var doc = new RecentProjectsDocument(dto.SchemaVersion, entries);
            return Task.FromResult(new LoadRecentProjectsResult(doc.Entries));
        }
        catch (JsonException)
        {
            BackupCorruptedFile();
            return Task.FromResult(new LoadRecentProjectsResult(
                Array.Empty<RecentProjectEntry>(),
                new AppWarning(WarningCode.RecentProjectsCorrupted)));
        }
        catch (IOException)
        {
            BackupCorruptedFile();
            return Task.FromResult(new LoadRecentProjectsResult(
                Array.Empty<RecentProjectEntry>(),
                new AppWarning(WarningCode.RecentProjectsCorrupted)));
        }
    }

    public async Task<Result> AddOrTouchAsync(RecentProjectEntry entry, CancellationToken cancellationToken = default)
    {
        var current = await GetAllAsync(cancellationToken);
        var doc = new RecentProjectsDocument(RecentProjectsDocument.CurrentSchemaVersion, current.Entries)
            .AddOrTouch(entry, PathComparer);
        return SaveDocument(doc);
    }

    public async Task<Result> RemoveAsync(string directoryPath, CancellationToken cancellationToken = default)
    {
        var current = await GetAllAsync(cancellationToken);
        var doc = new RecentProjectsDocument(RecentProjectsDocument.CurrentSchemaVersion, current.Entries)
            .Remove(directoryPath, PathComparer);
        return SaveDocument(doc);
    }

    private Result SaveDocument(RecentProjectsDocument document)
    {
        var dto = new RecentProjectsDto
        {
            SchemaVersion = document.SchemaVersion,
            Entries = document.Entries
                .Select(e => (RecentEntryDto?)new RecentEntryDto
                {
                    ProjectId = e.ProjectId,
                    Name = e.Name,
                    DirectoryPath = e.DirectoryPath,
                    LastOpenedAtUtc = e.LastOpenedAtUtc
                })
                .ToList()
        };

        var json = JsonSerializer.Serialize(dto, SerializerOptions);
        return AtomicFileWriter.WriteTextAtomically(_filePath, json, createBackup: true);
    }

    private void BackupCorruptedFile()
    {
        try
        {
            var stamp = DateTimeOffset.UtcNow.ToString("yyyyMMddHHmmssfff");
            var backupPath = $"{_filePath}.corrupted.{stamp}";
            File.Move(_filePath, backupPath, overwrite: true);
        }
        catch
        {
            // Keep running safely with empty recent list even if rename fails.
        }
    }

    private sealed class RecentProjectsDto
    {
        public int SchemaVersion { get; set; }
        public List<RecentEntryDto?>? Entries { get; set; }
    }

    private sealed class RecentEntryDto
    {
        public Guid ProjectId { get; set; }
        public string? Name { get; set; }
        public string? DirectoryPath { get; set; }
        public DateTimeOffset LastOpenedAtUtc { get; set; }
    }
}
