using RpgForge.Domain.Common;
using RpgForge.Domain.Projects;
using RpgForge.Infrastructure.Persistence;
using Xunit;

namespace RpgForge.Infrastructure.Tests;

public sealed class JsonRecentProjectsStoreTests : IDisposable
{
    private readonly string _tempDir = Path.Combine(Path.GetTempPath(), $"rpgforge-recents-{Guid.NewGuid():N}");

    public JsonRecentProjectsStoreTests() => Directory.CreateDirectory(_tempDir);

    [Fact]
    public async Task AddOrTouchAsync_DeduplicatesOrdersDescendingAndCapsAtTen()
    {
        var storeFile = Path.Combine(_tempDir, "recent-projects.json");
        var store = new JsonRecentProjectsStore(storeFile);
        var baseTime = new DateTimeOffset(2026, 12, 31, 10, 0, 0, TimeSpan.Zero);

        for (var i = 1; i <= 12; i++)
        {
            await store.AddOrTouchAsync(new RecentProjectEntry(
                Guid.NewGuid(),
                $"Projeto {i}",
                Path.Combine(_tempDir, $"proj-{i}"),
                baseTime.AddMinutes(i)));
        }

        // Touch proj-3 again so it moves to top without duplicating.
        var touchedPath = Path.Combine(_tempDir, "proj-3");
        await store.AddOrTouchAsync(new RecentProjectEntry(
            Guid.NewGuid(),
            "Projeto 3 Atualizado",
            touchedPath,
            baseTime.AddHours(1)));

        var loaded = await store.GetAllAsync();
        Assert.Null(loaded.Warning);
        Assert.Equal(RecentProjectsDocument.MaxRecentProjects, loaded.Entries.Count);
        Assert.Equal("Projeto 3 Atualizado", loaded.Entries[0].Name);
        Assert.Single(loaded.Entries, e => string.Equals(e.DirectoryPath, touchedPath, StringComparison.OrdinalIgnoreCase));
    }

    [Fact]
    public async Task GetAllAsync_WhenCorrupted_BacksUpFileAndReturnsEmptyListWithWarning()
    {
        var storeFile = Path.Combine(_tempDir, "recent-projects.json");
        File.WriteAllText(storeFile, "{corrupted!!!");
        var store = new JsonRecentProjectsStore(storeFile);

        var loaded = await store.GetAllAsync();

        Assert.Empty(loaded.Entries);
        Assert.NotNull(loaded.Warning);
        Assert.Equal(WarningCode.RecentProjectsCorrupted, loaded.Warning!.Code);
        var backups = Directory.GetFiles(_tempDir, "recent-projects.json.corrupted.*");
        Assert.Single(backups);
        Assert.Equal("{corrupted!!!", File.ReadAllText(backups[0]));
    }

    [Fact]
    public async Task RemoveAsync_RemovesOnlyShortcutWithoutDeletingDirectory()
    {
        var storeFile = Path.Combine(_tempDir, "recent-projects.json");
        var store = new JsonRecentProjectsStore(storeFile);
        var projDir = Path.Combine(_tempDir, "keep-me");
        Directory.CreateDirectory(projDir);

        await store.AddOrTouchAsync(new RecentProjectEntry(Guid.NewGuid(), "Keep", projDir, DateTimeOffset.UtcNow));
        var remove = await store.RemoveAsync(projDir);

        Assert.True(remove.IsSuccess);
        Assert.True(Directory.Exists(projDir));
        var loaded = await store.GetAllAsync();
        Assert.Empty(loaded.Entries);
    }

    public void Dispose()
    {
        if (Directory.Exists(_tempDir))
        {
            Directory.Delete(_tempDir, recursive: true);
        }
    }
}
