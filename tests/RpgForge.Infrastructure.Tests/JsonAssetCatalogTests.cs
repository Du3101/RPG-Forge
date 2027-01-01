using RpgForge.Domain.Characters;
using RpgForge.Domain.Common;
using RpgForge.Infrastructure.Assets;
using Xunit;

namespace RpgForge.Infrastructure.Tests;

public sealed class JsonAssetCatalogTests
{
    private const string ValidManifest = """
    {
      "schemaVersion": 1,
      "packId": "test-pack",
      "packVersion": "1.0.0",
      "displayNameKey": "asset.pack.test",
      "license": "CC0-1.0",
      "rigContractVersion": "1.0.0",
      "assets": [
        {
          "id": "test.silhouette.body_a",
          "displayNameKey": "asset.silhouette.body_a",
          "category": "CharacterSilhouette",
          "settingTags": ["contemporary"],
          "compatibleSilhouettes": ["body_a"],
          "modelRelativePath": "models/body_a.glb",
          "license": "CC0-1.0",
          "author": "Test"
        },
        {
          "id": "test.upper.shirt",
          "displayNameKey": "asset.upper.shirt",
          "category": "CharacterSegment",
          "settingTags": ["contemporary"],
          "slot": "upper",
          "compatibleSilhouettes": ["body_a", "body_b"],
          "modelPathsBySilhouette": {
            "body_a": "models/shirt_a.glb",
            "body_b": "models/shirt_b.glb"
          },
          "license": "CC0-1.0",
          "author": "Test"
        },
        {
          "id": "test.acc.cap",
          "displayNameKey": "asset.acc.cap",
          "category": "CharacterAccessory",
          "settingTags": ["contemporary"],
          "slot": "head",
          "attachBone": "Head",
          "compatibleSilhouettes": ["body_a", "body_b"],
          "modelRelativePath": "models/cap.glb",
          "license": "CC0-1.0",
          "author": "Test"
        }
      ]
    }
    """;

    [Fact]
    public void LoadFromJson_ValidManifest_ResolvesSilhouetteSpecificAndDirectPaths()
    {
        var root = Path.GetTempPath();
        var result = JsonAssetCatalog.LoadFromJson(ValidManifest, root);

        Assert.True(result.IsSuccess);
        var catalog = result.Value!;
        Assert.Single(catalog.GetSilhouettes());
        Assert.Single(catalog.GetSegments(ModularSlot.Upper, BodySilhouetteId.BodyA));
        Assert.Single(catalog.GetAccessories(BodySilhouetteId.BodyB));
        Assert.Equal("models/shirt_b.glb", catalog.ResolveRelativeModelPath("test.upper.shirt", BodySilhouetteId.BodyB));
        Assert.Equal("models/cap.glb", catalog.ResolveRelativeModelPath("test.acc.cap", BodySilhouetteId.BodyA));
    }

    [Fact]
    public void LoadFromJson_WhenPathTraversalDetected_ReturnsCatalogLoadFailed()
    {
        var bad = ValidManifest.Replace("models/cap.glb", "../evil.glb", StringComparison.Ordinal);

        var result = JsonAssetCatalog.LoadFromJson(bad, Path.GetTempPath());

        Assert.False(result.IsSuccess);
        Assert.Equal(ErrorCode.CatalogLoadFailed, result.Error?.Code);
    }

    [Fact]
    public void LoadFromJson_WhenDuplicateAssetIds_ReturnsCatalogLoadFailed()
    {
        var bad = ValidManifest.Replace("test.acc.cap", "test.upper.shirt", StringComparison.Ordinal);

        var result = JsonAssetCatalog.LoadFromJson(bad, Path.GetTempPath());

        Assert.False(result.IsSuccess);
        Assert.Equal(ErrorCode.CatalogLoadFailed, result.Error?.Code);
    }
}
