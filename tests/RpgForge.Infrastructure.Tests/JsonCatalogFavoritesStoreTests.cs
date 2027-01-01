using RpgForge.Domain.Common;
using RpgForge.Infrastructure.Persistence;
using Xunit;

namespace RpgForge.Infrastructure.Tests;

public sealed class JsonCatalogFavoritesStoreTests : IDisposable
{
    private readonly string _tempDir;
    private readonly string _storePath;

    public JsonCatalogFavoritesStoreTests()
    {
        _tempDir = Path.Combine(Path.GetTempPath(), $"rpgforge_favs_{Guid.NewGuid():N}");
        Directory.CreateDirectory(_tempDir);
        _storePath = Path.Combine(_tempDir, "catalog-favorites.json");
    }

    public void Dispose()
    {
        if (Directory.Exists(_tempDir))
        {
            Directory.Delete(_tempDir, recursive: true);
        }
    }

    [Fact]
    public async Task Toggle_PersistsAcrossReloadsAndRemovesOnSecondToggle()
    {
        var store = new JsonCatalogFavoritesStore(_storePath);

        var initial = await store.GetAllAsync();
        Assert.Empty(initial.FavoriteAssetIds);
        Assert.Null(initial.Warning);

        var add1 = await store.ToggleAsync("core.m2.floor.stone_slab");
        Assert.True(add1.IsSuccess);
        Assert.Contains("core.m2.floor.stone_slab", add1.Value!);

        var add2 = await store.ToggleAsync("core.m2.creature.zombie");
        Assert.True(add2.IsSuccess);
        Assert.Equal(2, add2.Value!.Count);

        // Reload fresh instance to prove atomic disk persistence
        var reloaded = new JsonCatalogFavoritesStore(_storePath);
        var loaded = await reloaded.GetAllAsync();
        Assert.Equal(2, loaded.FavoriteAssetIds.Count);
        Assert.Contains("core.m2.floor.stone_slab", loaded.FavoriteAssetIds);

        var removed = await reloaded.ToggleAsync("core.m2.floor.stone_slab");
        Assert.True(removed.IsSuccess);
        Assert.DoesNotContain("core.m2.floor.stone_slab", removed.Value!);
        Assert.Contains("core.m2.creature.zombie", removed.Value!);
    }

    [Fact]
    public async Task GetAllAsync_RecoversFromCorruptedFileWithBackup()
    {
        await File.WriteAllTextAsync(_storePath, "{ invalid json !!!");
        var store = new JsonCatalogFavoritesStore(_storePath);

        var res = await store.GetAllAsync();
        Assert.Empty(res.FavoriteAssetIds);
        Assert.NotNull(res.Warning);
        Assert.Equal(WarningCode.CatalogFavoritesCorrupted, res.Warning!.Code);

        var backups = Directory.GetFiles(_tempDir, "catalog-favorites.json.corrupt-*");
        Assert.NotEmpty(backups);
    }

    [Fact]
    public async Task ToggleAsync_RejectsProjectImportGuidsOrEmptyIds()
    {
        var store = new JsonCatalogFavoritesStore(_storePath);
        var emptyRes = await store.ToggleAsync("   ");
        Assert.False(emptyRes.IsSuccess);

        var guidRes = await store.ToggleAsync(Guid.NewGuid().ToString("D"));
        Assert.False(guidRes.IsSuccess);
    }
}
