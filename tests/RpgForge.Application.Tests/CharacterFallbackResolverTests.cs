using RpgForge.Application.Abstractions;
using RpgForge.Application.Services;
using RpgForge.Domain.Assets;
using RpgForge.Domain.Characters;
using RpgForge.Domain.Common;
using Xunit;

namespace RpgForge.Application.Tests;

public sealed class CharacterFallbackResolverTests
{
    [Fact]
    public void Resolve_AllInvalidFields_FallsBackToCanonicalDefaultsAndEmitsWarning()
    {
        var catalog = new FakeCatalog();
        var invalidFace = FaceConfig.Create("missing.head", "missing.eyes", "missing.brows", "missing.mouth", "missing.detail").Value!;
        var broken = CharacterAppearance.Create(
            BodySilhouetteId.BodyB,
            1.05f,
            invalidFace,
            "missing.upper",
            "missing.lower",
            "missing.hands",
            "missing.feet",
            ["missing.acc", "core.m0.acc.cap", "core.m1.headwear.fedora"],
            CharacterColorPalette.Default).Value!;

        var (resolved, hadFallback, warning) = CharacterFallbackResolver.Resolve(broken, catalog);

        Assert.True(hadFallback);
        Assert.Equal(WarningCode.MissingAssetFallbackApplied, warning?.Code);
        Assert.Equal(FaceConfig.DefaultHeadId, resolved.Face.HeadId);
        Assert.Equal(FaceConfig.DefaultEyesId, resolved.Face.EyesId);
        Assert.Equal(FaceConfig.DefaultEyebrowsId, resolved.Face.EyebrowsId);
        Assert.Equal(FaceConfig.DefaultMouthId, resolved.Face.MouthId);
        Assert.Null(resolved.Face.DetailId);
        Assert.Equal(CharacterAppearance.DefaultUpperPartId, resolved.UpperPartId);
        Assert.Equal(CharacterAppearance.DefaultLowerPartId, resolved.LowerPartId);
        Assert.Equal(CharacterAppearance.DefaultHandsPartId, resolved.HandsPartId);
        Assert.Equal(CharacterAppearance.DefaultFeetPartId, resolved.FeetPartId);
        // Ordinal first of the two headwear accessories is core.m0.acc.cap.
        Assert.Equal(["core.m0.acc.cap"], resolved.ActiveAccessoryIds);
    }

    [Fact]
    public void Resolve_ValidAppearance_ReturnsNoFallback()
    {
        var catalog = new FakeCatalog();
        var valid = CharacterAppearance.Default.WithAccessories(["core.m0.acc.cap", "core.m1.hair.short"]);

        var (resolved, hadFallback, warning) = CharacterFallbackResolver.Resolve(valid, catalog);

        Assert.False(hadFallback);
        Assert.Null(warning);
        Assert.Equal(valid, resolved);
    }

    private sealed class FakeCatalog : IAssetCatalog
    {
        private static readonly string[] Both = [BodySilhouetteId.BodyA, BodySilhouetteId.BodyB];

        private readonly AssetDefinition[] _assets =
        [
            new("core.m0.silhouette.body_a", "a", AssetCategory.CharacterSilhouette, ["urban"], null, [BodySilhouetteId.BodyA], null, "a.glb", null, "L", "A"),
            new("core.m0.silhouette.body_b", "b", AssetCategory.CharacterSilhouette, ["urban"], null, [BodySilhouetteId.BodyB], null, "b.glb", null, "L", "A"),
            new("core.m1.head.classic", "h", AssetCategory.CharacterHead, ["urban"], null, Both, null, "h.glb", null, "L", "A"),
            new("core.m1.face.eyes.determined", "e", AssetCategory.FaceLayer, ["urban"], "eyes", [], null, null, null, "L", "A", null, false, "e.png"),
            new("core.m1.face.brows.neutral", "br", AssetCategory.FaceLayer, ["urban"], "eyebrows", [], null, null, null, "L", "A", null, false, "br.png"),
            new("core.m1.face.mouth.neutral", "m", AssetCategory.FaceLayer, ["urban"], "mouth", [], null, null, null, "L", "A", null, false, "m.png"),
            new("core.m0.upper.jacket", "u", AssetCategory.CharacterSegment, ["urban"], "upper", Both, null, "u.glb", null, "L", "A"),
            new("core.m0.lower.jeans", "l", AssetCategory.CharacterSegment, ["urban"], "lower", Both, null, "l.glb", null, "L", "A"),
            new("core.m1.hands.bare", "ha", AssetCategory.CharacterSegment, ["urban"], "hands", Both, null, "ha.glb", null, "L", "A"),
            new("core.m1.feet.boots_urban", "f", AssetCategory.CharacterSegment, ["urban"], "feet", Both, null, "f.glb", null, "L", "A"),
            new("core.m1.hair.short", "hs", AssetCategory.CharacterAccessory, ["urban"], "hair", Both, "Head", "hs.glb", null, "L", "A"),
            new("core.m0.acc.cap", "c", AssetCategory.CharacterAccessory, ["urban"], "headwear", Both, "Head", "c.glb", null, "L", "A"),
            new("core.m1.headwear.fedora", "fd", AssetCategory.CharacterAccessory, ["urban"], "headwear", Both, "Head", "fd.glb", null, "L", "A"),
        ];

        public IReadOnlyList<AssetDefinition> GetSilhouettes() => _assets.Where(a => a.Category == AssetCategory.CharacterSilhouette).ToArray();
        public IReadOnlyList<AssetDefinition> GetHeads(string silhouetteId) => _assets.Where(a => a.Category == AssetCategory.CharacterHead && a.IsCompatibleWith(silhouetteId)).ToArray();
        public IReadOnlyList<AssetDefinition> GetFaceLayers(FaceLayerCategory category) => _assets.Where(a => a.Category == AssetCategory.FaceLayer && a.Slot == category.ToWireValue()).ToArray();
        public IReadOnlyList<AssetDefinition> GetSegments(ModularSlot slot, string silhouetteId) => _assets.Where(a => a.Category == AssetCategory.CharacterSegment && a.Slot == slot.ToWireValue() && a.IsCompatibleWith(silhouetteId)).ToArray();
        public IReadOnlyList<AssetDefinition> GetAccessories(string silhouetteId, AccessorySlot? slot = null) => _assets.Where(a => a.Category == AssetCategory.CharacterAccessory && a.IsCompatibleWith(silhouetteId) && (slot is null || a.Slot == slot.Value.ToWireValue())).ToArray();
        public IReadOnlyList<AppearancePresetDefinition> GetPresets() => [];
        public IReadOnlyList<AssetDefinition> SearchAssets(AssetCategory? category = null, string? slot = null, string? silhouetteId = null, IReadOnlyCollection<string>? settingTags = null, string? query = null, Func<string, string>? labelResolver = null) => _assets;
        public AssetDefinition? FindById(string assetId) => _assets.FirstOrDefault(a => a.Id == assetId);
        public string? ResolveModelPath(string assetId, string silhouetteId) => null;
        public string? ResolveTexturePath(string assetId) => null;
        public string? ResolvePackRoot(string assetId) => null;
    }
}
