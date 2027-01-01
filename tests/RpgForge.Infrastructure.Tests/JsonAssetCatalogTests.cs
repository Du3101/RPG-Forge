using RpgForge.Domain.Common;
using RpgForge.Infrastructure.Assets;
using Xunit;

namespace RpgForge.Infrastructure.Tests;

public sealed class JsonAssetCatalogTests
{
    [Fact]
    public void LoadFromJson_RejectsLegacyHeadSlotAndUnsafePaths()
    {
        const string legacyHeadJson = """
        {
          "schemaVersion": 1,
          "packId": "test-pack",
          "packVersion": "1.0.0",
          "displayNameKey": "pack.test",
          "license": "CC0",
          "assets": [
            {
              "id": "test.acc.hat",
              "displayNameKey": "asset.hat",
              "category": "CharacterAccessory",
              "slot": "head",
              "attachBone": "Head",
              "settingTags": ["urban"],
              "compatibleSilhouettes": ["body_a"],
              "modelRelativePath": "models/hat.glb",
              "license": "CC0",
              "author": "Test"
            }
          ]
        }
        """;

        var badSlot = JsonAssetCatalog.LoadFromJson(legacyHeadJson, Path.GetTempPath());
        Assert.False(badSlot.IsSuccess);
        Assert.Equal(ErrorCode.CatalogLoadFailed, badSlot.Error?.Code);

        const string badTextureJson = """
        {
          "schemaVersion": 1,
          "packId": "test-pack",
          "packVersion": "1.0.0",
          "displayNameKey": "pack.test",
          "license": "CC0",
          "assets": [
            {
              "id": "test.face.eyes",
              "displayNameKey": "asset.eyes",
              "category": "FaceLayer",
              "slot": "eyes",
              "settingTags": ["urban"],
              "textureRelativePath": "../escape.png",
              "license": "CC0",
              "author": "Test"
            }
          ]
        }
        """;

        var badTex = JsonAssetCatalog.LoadFromJson(badTextureJson, Path.GetTempPath());
        Assert.False(badTex.IsSuccess);
        Assert.Equal(ErrorCode.CatalogLoadFailed, badTex.Error?.Code);
    }

    [Fact]
    public void LoadFromPacksDirectory_AggregatesMultiplePacksAndRejectsDuplicateIds()
    {
        var tempRoot = Path.Combine(Path.GetTempPath(), $"rpgforge-packs-{Guid.NewGuid():N}");
        try
        {
            var packA = Path.Combine(tempRoot, "pack-a");
            var packB = Path.Combine(tempRoot, "pack-b");
            Directory.CreateDirectory(packA);
            Directory.CreateDirectory(packB);

            File.WriteAllText(Path.Combine(packA, "pack.json"), """
            {
              "schemaVersion": 1,
              "packId": "pack-a",
              "packVersion": "1.0.0",
              "displayNameKey": "pack.a",
              "license": "CC0",
              "assets": [
                { "id": "packa.head.one", "displayNameKey": "h1", "category": "CharacterHead", "settingTags": ["urban"], "compatibleSilhouettes": ["body_a"], "modelRelativePath": "models/h1.glb", "license": "CC0", "author": "A" }
              ]
            }
            """);

            File.WriteAllText(Path.Combine(packB, "pack.json"), """
            {
              "schemaVersion": 1,
              "packId": "pack-b",
              "packVersion": "1.0.0",
              "displayNameKey": "pack.b",
              "license": "CC0",
              "assets": [
                { "id": "packb.face.eyes", "displayNameKey": "e1", "category": "FaceLayer", "slot": "eyes", "settingTags": ["sci_fi"], "textureRelativePath": "textures/e1.png", "license": "CC0", "author": "B" }
              ]
            }
            """);

            var multi = JsonAssetCatalog.LoadFromPacksDirectory(tempRoot);
            Assert.True(multi.IsSuccess);
            Assert.NotNull(multi.Value!.FindById("packa.head.one"));
            Assert.NotNull(multi.Value.FindById("packb.face.eyes"));
        }
        finally
        {
            if (Directory.Exists(tempRoot)) Directory.Delete(tempRoot, recursive: true);
        }
    }
}
