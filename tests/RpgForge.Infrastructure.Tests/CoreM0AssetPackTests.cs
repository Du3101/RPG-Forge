using RpgForge.Domain.Assets;
using RpgForge.Domain.Characters;
using RpgForge.Infrastructure.Assets;
using Xunit;

namespace RpgForge.Infrastructure.Tests;

public sealed class CoreM0AssetPackTests
{
    private static string GetPackDir()
    {
        var dir = new DirectoryInfo(AppContext.BaseDirectory);
        while (dir is not null && !File.Exists(Path.Combine(dir.FullName, "RpgForge.sln")))
        {
            dir = dir.Parent;
        }

        return Path.Combine(dir!.FullName, "src", "RpgForge.Presentation", "assets", "packs", "core-m0");
    }

    [Fact]
    public void CoreM0PackV2_LoadsWith57Assets3PresetsAndAllM0IdsPreserved()
    {
        var packDir = GetPackDir();
        var loaded = JsonAssetCatalog.LoadFromFile(Path.Combine(packDir, "pack.json"));

        Assert.True(loaded.IsSuccess, loaded.Error?.ContextKey);
        var catalog = loaded.Value!;
        Assert.Equal("2.0.0", catalog.Manifest.PackVersion);
        Assert.Equal("2.0.0", catalog.Manifest.RigContractVersion);
        Assert.Equal(57, catalog.Manifest.Assets.Count);
        Assert.Equal(3, catalog.Manifest.ResolvedPresets.Count);

        string[] m0Ids =
        [
            "core.m0.silhouette.body_a", "core.m0.silhouette.body_b",
            "core.m0.upper.jacket", "core.m0.upper.tactical",
            "core.m0.lower.jeans", "core.m0.lower.tactical",
            "core.m0.acc.cap", "core.m0.acc.backpack"
        ];
        foreach (var id in m0Ids)
        {
            Assert.NotNull(catalog.FindById(id));
        }

        Assert.Equal("headwear", catalog.FindById("core.m0.acc.cap")!.Slot);
        Assert.False(catalog.FindById("core.m0.acc.cap")!.HidesHair);
        Assert.True(catalog.FindById("core.m1.headwear.helmet_medieval")!.HidesHair);

        foreach (var asset in catalog.Manifest.Assets)
        {
            if (asset.Category == AssetCategory.FaceLayer)
            {
                var texPath = catalog.ResolveTexturePath(asset.Id);
                Assert.NotNull(texPath);
                Assert.True(File.Exists(texPath!), $"Missing texture: {texPath}");
            }
            else
            {
                foreach (var sil in asset.CompatibleSilhouettes)
                {
                    var modelPath = catalog.ResolveModelPath(asset.Id, sil);
                    Assert.NotNull(modelPath);
                    Assert.True(File.Exists(modelPath!), $"Missing model: {modelPath}");
                }
            }
        }
    }

    [Fact]
    public void CoreM0PackV2_SearchAssets_UsesOrAcrossTagsAndAndWithSlot()
    {
        var packDir = GetPackDir();
        var catalog = JsonAssetCatalog.LoadFromFile(Path.Combine(packDir, "pack.json")).Value!;

        var mixedUpper = catalog.SearchAssets(
            category: AssetCategory.CharacterSegment,
            slot: "upper",
            silhouetteId: BodySilhouetteId.BodyA,
            settingTags: ["medieval", "cyberpunk"]);

        Assert.Contains(mixedUpper, a => a.Id == "core.m1.upper.tunic");
        Assert.Contains(mixedUpper, a => a.Id == "core.m1.upper.cyber_coat");
        Assert.DoesNotContain(mixedUpper, a => a.Id == "core.m0.upper.jacket");

        var searchByText = catalog.SearchAssets(
            category: AssetCategory.CharacterAccessory,
            slot: "headwear",
            query: "helmet");
        Assert.Single(searchByText);
        Assert.Equal("core.m1.headwear.helmet_medieval", searchByText[0].Id);
    }
}
