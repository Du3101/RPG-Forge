using System.Buffers.Binary;
using RpgForge.Domain.Assets;
using RpgForge.Infrastructure.Assets;
using Xunit;

namespace RpgForge.Infrastructure.Tests;

public sealed class CoreM2SceneAssetPackTests
{
    private static string ResolvePacksRoot()
    {
        var dir = new DirectoryInfo(AppContext.BaseDirectory);
        while (dir is not null)
        {
            var candidate = Path.Combine(dir.FullName, "src", "RpgForge.Presentation", "assets", "packs");
            if (Directory.Exists(candidate))
            {
                return candidate;
            }

            dir = dir.Parent;
        }

        throw new DirectoryNotFoundException("Could not locate src/RpgForge.Presentation/assets/packs.");
    }

    [Fact]
    public void MultiPackDiscovery_LoadsCoreM0AndCoreM2WithoutIdCollisions()
    {
        var packsRoot = ResolvePacksRoot();
        var result = JsonAssetCatalog.LoadFromPacksDirectory(packsRoot);
        Assert.True(result.IsSuccess, result.Error?.ToString());

        var catalog = result.Value!;
        Assert.Contains(catalog.Manifests, m => m.PackId == "core-m0");
        Assert.Contains(catalog.Manifests, m => m.PackId == "core-m2-scenes");

        var m2Pack = catalog.Manifests.Single(m => m.PackId == "core-m2-scenes");
        Assert.Equal("1.0.0", m2Pack.PackVersion);
        Assert.Equal("CC0-1.0", m2Pack.License);
        Assert.Equal(104, m2Pack.Assets.Count);

        var sceneAssets = catalog.GetSceneAssets();
        var creatures = catalog.GetCreatures();
        Assert.Equal(96, sceneAssets.Count);
        Assert.Equal(8, creatures.Count);

        // 32 pieces per thematic axis
        Assert.Equal(32, sceneAssets.Count(a => a.SettingTags.Contains("urban")));
        Assert.Equal(32, sceneAssets.Count(a => a.SettingTags.Contains("medieval")));
        Assert.Equal(32, sceneAssets.Count(a => a.SettingTags.Contains("sci_fi")));

        // 3 + 3 + 2 creatures
        Assert.Equal(3, creatures.Count(a => a.SettingTags.Contains("urban")));
        Assert.Equal(3, creatures.Count(a => a.SettingTags.Contains("medieval")));
        Assert.Equal(2, creatures.Count(a => a.SettingTags.Contains("sci_fi")));

        // Required clean indoor floor asset ID
        Assert.NotNull(catalog.FindById("core.m2.floor.stone_slab"));

        // Every structural/prop slot represented
        foreach (var slot in Enum.GetValues<SceneStructuralSlot>().Where(s => s != SceneStructuralSlot.Creature))
        {
            Assert.Contains(sceneAssets, a => a.Slot == slot.ToWireValue());
        }
    }

    [Fact]
    public void All104Assets_HaveGlb_Png128x128_License_Author_AndValidMetadata()
    {
        var packsRoot = ResolvePacksRoot();
        var result = JsonAssetCatalog.LoadFromPacksDirectory(packsRoot);
        Assert.True(result.IsSuccess, result.Error?.ToString());

        var catalog = result.Value!;
        var m2Pack = catalog.Manifests.Single(m => m.PackId == "core-m2-scenes");

        foreach (var asset in m2Pack.Assets)
        {
            Assert.Equal("CC0-1.0", asset.License);
            Assert.False(string.IsNullOrWhiteSpace(asset.Author));
            Assert.NotNull(asset.Footprint);

            var glbPath = catalog.ResolveModelPath(asset.Id, "body_a");
            // Scene assets have empty CompatibleSilhouettes, resolve directly under pack root.
            var packRoot = catalog.ResolvePackRoot(asset.Id)!;
            Assert.NotNull(asset.ModelRelativePath);
            var fullGlb = Path.Combine(packRoot, asset.ModelRelativePath!.Replace('/', Path.DirectorySeparatorChar));
            Assert.True(File.Exists(fullGlb), $"Missing .glb for {asset.Id}: {fullGlb}");
            Assert.True(new FileInfo(fullGlb).Length > 100, $"Empty .glb for {asset.Id}");

            var thumbPath = catalog.ResolveThumbnailPath(asset.Id);
            Assert.False(string.IsNullOrWhiteSpace(thumbPath), $"Missing thumbnailRelativePath for {asset.Id}");
            Assert.True(File.Exists(thumbPath), $"Missing thumbnail PNG for {asset.Id}: {thumbPath}");

            var (w, h) = ReadPngSize(thumbPath!);
            Assert.Equal(128, w);
            Assert.Equal(128, h);

            if (asset.Slot == SceneStructuralSlot.LightFixture.ToWireValue())
            {
                Assert.Equal(SceneInteractivityKind.LightSource, asset.Interactivity);
                Assert.NotNull(asset.DefaultLight);
                Assert.InRange(asset.DefaultLight!.OffsetY, 0.0f, 6.0f);
            }

            if (asset.Slot == SceneStructuralSlot.DoorWall.ToWireValue())
            {
                Assert.Equal(SceneInteractivityKind.Door, asset.Interactivity);
            }

            // Ensure glbPath is null only because silhouettes are unused for scenes/creatures.
            _ = glbPath;
        }
    }

    [Fact]
    public void SceneCatalogSearch_AppliesOrTagsAndSlotAndQuery()
    {
        var packsRoot = ResolvePacksRoot();
        var catalog = JsonAssetCatalog.LoadFromPacksDirectory(packsRoot).Value!;

        var urbanOrSciFiWalls = catalog.GetSceneAssets(
            SceneStructuralSlot.Wall,
            ["urban", "sci_fi"]);
        Assert.Equal(6, urbanOrSciFiWalls.Count);

        var filtered = catalog.GetSceneAssets(
            SceneStructuralSlot.Floor,
            ["medieval"],
            "stone_slab");
        Assert.Single(filtered);
        Assert.Equal("core.m2.floor.stone_slab", filtered[0].Id);
    }

    private static (int Width, int Height) ReadPngSize(string path)
    {
        var bytes = File.ReadAllBytes(path);
        Assert.True(bytes.Length >= 24);
        Assert.Equal(new byte[] { 0x89, 0x50, 0x4E, 0x47, 0x0D, 0x0A, 0x1A, 0x0A }, bytes[..8]);
        Assert.Equal((byte)'I', bytes[12]);
        Assert.Equal((byte)'H', bytes[13]);
        Assert.Equal((byte)'D', bytes[14]);
        Assert.Equal((byte)'R', bytes[15]);
        var w = BinaryPrimitives.ReadInt32BigEndian(bytes.AsSpan(16, 4));
        var h = BinaryPrimitives.ReadInt32BigEndian(bytes.AsSpan(20, 4));
        return (w, h);
    }
}
