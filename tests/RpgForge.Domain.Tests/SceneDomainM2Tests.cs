using RpgForge.Domain.Assets;
using RpgForge.Domain.Characters;
using RpgForge.Domain.Common;
using RpgForge.Domain.Scenes;
using Xunit;

namespace RpgForge.Domain.Tests;

public sealed class SceneDomainM2Tests
{
    private static readonly DateTimeOffset T0 = new(2027, 1, 1, 12, 0, 0, TimeSpan.Zero);

    [Fact]
    public void BasePlaneConfig_FromStarter_ReturnsExpectedDefaults()
    {
        var open = BasePlaneConfig.FromStarter(SceneStarterTemplate.OpenTerrain);
        Assert.Equal(BasePlaneSize.Medium30, open.SizeMeters);
        Assert.Equal(BasePlaneSurface.Grass, open.Surface);

        var indoor = BasePlaneConfig.FromStarter(SceneStarterTemplate.CleanIndoorBase);
        Assert.Equal(BasePlaneSize.Medium30, indoor.SizeMeters);
        Assert.Equal(BasePlaneSurface.NeutralGrid, indoor.Surface);
    }

    [Fact]
    public void FloorDefinition_ValidatesBoundsAndComputesAccumulatedElevation()
    {
        var f0 = FloorDefinition.Create(Guid.NewGuid(), 0, "Térreo", 3.5f);
        var f1 = FloorDefinition.Create(Guid.NewGuid(), 1, "1º Andar", 4.0f);
        var f2 = FloorDefinition.Create(Guid.NewGuid(), 2, "2º Andar", 2.5f);
        Assert.True(f0.IsSuccess && f1.IsSuccess && f2.IsSuccess);

        var floors = new[] { f0.Value!, f1.Value!, f2.Value! };
        Assert.Equal(0.0f, FloorDefinition.ComputeElevation(floors, 0));
        Assert.Equal(3.5f, FloorDefinition.ComputeElevation(floors, 1));
        Assert.Equal(7.5f, FloorDefinition.ComputeElevation(floors, 2));

        Assert.Equal(ErrorCode.FloorNameEmpty, FloorDefinition.Create(Guid.NewGuid(), 0, "   ").Error!.Code);
        Assert.Equal(ErrorCode.InvalidFloorHeight, FloorDefinition.Create(Guid.NewGuid(), 0, "Subsolo", 1.5f).Error!.Code);
        Assert.Equal(ErrorCode.InvalidFloorHeight, FloorDefinition.Create(Guid.NewGuid(), 0, "Salão", 6.5f).Error!.Code);
        Assert.Equal(ErrorCode.SceneFloorLimitExceeded, FloorDefinition.Create(Guid.NewGuid(), 10, "Topo").Error!.Code);
    }

    [Theory]
    [InlineData(AtmospherePreset.Day)]
    [InlineData(AtmospherePreset.Dusk)]
    [InlineData(AtmospherePreset.Night)]
    [InlineData(AtmospherePreset.DarkInterior)]
    public void AtmosphereConfig_AllPresetsAreValidAndNormalized(AtmospherePreset preset)
    {
        var cfg = AtmosphereConfig.FromPreset(preset);
        Assert.Equal(preset, cfg.Preset);
        Assert.InRange(cfg.SunYawDeg, 0.0f, 359.9999f);
        Assert.InRange(cfg.SunPitchDeg, AtmosphereConfig.MinSunPitchDeg, AtmosphereConfig.MaxSunPitchDeg);
        Assert.InRange(cfg.AmbientEnergy, AtmosphereConfig.MinAmbientEnergy, AtmosphereConfig.MaxAmbientEnergy);
        Assert.InRange(cfg.SunEnergy, AtmosphereConfig.MinSunEnergy, AtmosphereConfig.MaxSunEnergy);
        Assert.InRange(cfg.FogDensity, AtmosphereConfig.MinFogDensity, AtmosphereConfig.MaxFogDensity);
    }

    [Fact]
    public void SceneTransform_EnforcesPositionAndScaleLimitsAndNormalizesAngle()
    {
        var valid = SceneTransform.Create(new Vec3Value(-100f, -2f, 100f), -90f, 0.25f);
        Assert.True(valid.IsSuccess);
        Assert.Equal(270f, valid.Value!.RotationYDeg);

        var wrap360 = SceneTransform.Create(new Vec3Value(0f, 20f, 0f), 360f, 4.0f);
        Assert.True(wrap360.IsSuccess);
        Assert.Equal(0f, wrap360.Value!.RotationYDeg);

        Assert.Equal(ErrorCode.InvalidSceneTransform, SceneTransform.Create(new Vec3Value(100.1f, 0f, 0f), 0f, 1f).Error!.Code);
        Assert.Equal(ErrorCode.InvalidSceneTransform, SceneTransform.Create(new Vec3Value(0f, 20.1f, 0f), 0f, 1f).Error!.Code);
        Assert.Equal(ErrorCode.InvalidSceneTransform, SceneTransform.Create(new Vec3Value(0f, -2.1f, 0f), 0f, 1f).Error!.Code);
        Assert.Equal(ErrorCode.InvalidSceneTransform, SceneTransform.Create(Vec3Value.Zero, 0f, 0.2f).Error!.Code);
        Assert.Equal(ErrorCode.InvalidSceneTransform, SceneTransform.Create(Vec3Value.Zero, 0f, 4.1f).Error!.Code);
        Assert.Equal(ErrorCode.InvalidSceneTransform, SceneTransform.Create(new Vec3Value(float.NaN, 0f, 0f), 0f, 1f).Error!.Code);
    }

    [Fact]
    public void SceneLightingBudget_CountsPositionedSourcesRegardlessOfDefaultOn()
    {
        var floor = FloorDefinition.Create(Guid.NewGuid(), 0, "Térreo").Value!;
        var objects = new List<SceneObject>();
        for (var i = 0; i < 32; i++)
        {
            var emission = LightEmissionConfig.DefaultPoint.WithIsDefaultOn(false).WithCastShadow(i < 8);
            var obj = SceneObject.Create(
                Guid.NewGuid(),
                SceneAssetSource.InternalCatalog,
                "core.m2.light_fixture.torch",
                null,
                floor.Id,
                null,
                SceneTransform.Identity,
                lightEmission: emission).Value!;
            objects.Add(obj);
        }

        Assert.Equal(32, SceneLightingBudget.CountLocalizedLights(objects, Array.Empty<SceneLight>()));
        Assert.Equal(8, SceneLightingBudget.CountShadowCastingLights(objects, Array.Empty<SceneLight>()));

        var okDoc = SceneDocument.Create(Guid.NewGuid(), "Cena Limite", T0, T0, BasePlaneConfig.Default, AtmosphereConfig.FromPreset(AtmospherePreset.Dusk), [floor], objects);
        Assert.True(okDoc.IsSuccess);

        var extraLight = SceneLight.Create(Guid.NewGuid(), "Extra", floor.Id, Vec3Value.Zero, 0f, 0f, LightEmissionConfig.DefaultPoint).Value!;
        var tooMany = SceneDocument.Create(Guid.NewGuid(), "Cena 33", T0, T0, BasePlaneConfig.Default, AtmosphereConfig.FromPreset(AtmospherePreset.Dusk), [floor], objects, null, [extraLight]);
        Assert.Equal(ErrorCode.SceneLightLimitExceeded, tooMany.Error!.Code);

        objects[8] = objects[8].WithLightEmission(objects[8].LightEmission!.WithCastShadow(true));
        var tooManyShadows = SceneDocument.Create(Guid.NewGuid(), "Cena 9 Sombras", T0, T0, BasePlaneConfig.Default, AtmosphereConfig.FromPreset(AtmospherePreset.Dusk), [floor], objects);
        Assert.Equal(ErrorCode.SceneShadowLightLimitExceeded, tooManyShadows.Error!.Code);
    }

    [Fact]
    public void SceneDocument_RejectsCrossFloorGroupMembershipAndGeneratesUniqueCopyNames()
    {
        var f0 = FloorDefinition.Create(Guid.NewGuid(), 0, "Térreo").Value!;
        var f1 = FloorDefinition.Create(Guid.NewGuid(), 1, "1º Andar").Value!;
        var grp = SceneObjectGroup.Create(Guid.NewGuid(), "Mesa", f0.Id).Value!;
        var badObj = SceneObject.Create(Guid.NewGuid(), SceneAssetSource.InternalCatalog, "core.m2.prop.crate", null, f1.Id, grp.Id, SceneTransform.Identity).Value!;

        var res = SceneDocument.Create(Guid.NewGuid(), "Invalida", T0, T0, BasePlaneConfig.Default, AtmosphereConfig.FromPreset(AtmospherePreset.Day), [f0, f1], [badObj], [grp]);
        Assert.Equal(ErrorCode.GroupRequiresSameFloor, res.Error!.Code);

        var names = new List<string> { "Taverna da Encruzilhada" };
        var c1 = SceneDocument.BuildUniqueCopyName("Taverna da Encruzilhada", "Cópia", names);
        Assert.Equal("Taverna da Encruzilhada (Cópia)", c1);
        names.Add(c1);
        var c2 = SceneDocument.BuildUniqueCopyName(c1, "Cópia", names);
        Assert.Equal("Taverna da Encruzilhada (Cópia 2)", c2);

        var longName = new string('A', 80);
        var longCopy = SceneDocument.BuildUniqueCopyName(longName, "Cópia", [longName]);
        Assert.InRange(longCopy.Length, 1, SceneDocument.MaxNameLength);
    }

    [Fact]
    public void ImportedAssetDefinition_KeepsClassificationImmutableAndValidatesSlot()
    {
        var created = ImportedAssetDefinition.Create(
            Guid.NewGuid(),
            "Barril",
            ImportedAssetClassification.SceneStaticObject,
            SceneStructuralSlot.Prop,
            ["medieval"],
            "models/id/barril.glb",
            1.0f,
            true,
            ImportedAssetFinishMode.ApplyPsxModernized,
            120,
            1,
            2048,
            "glb",
            T0);
        Assert.True(created.IsSuccess);

        var wrongSlot = created.Value!.WithUpdatedMetadata("Barril", SceneStructuralSlot.Creature, ["medieval"], 1.2f, true, ImportedAssetFinishMode.KeepOriginal);
        Assert.Equal(ErrorCode.IncompatibleAsset, wrongSlot.Error!.Code);

        var updated = created.Value.WithUpdatedMetadata("Barril Velho", SceneStructuralSlot.Furniture, ["medieval", "urban"], 1.2f, false, ImportedAssetFinishMode.KeepOriginal);
        Assert.True(updated.IsSuccess);
        Assert.Equal(ImportedAssetClassification.SceneStaticObject, updated.Value!.Classification);
        Assert.Equal("Barril Velho", updated.Value.Name);
        Assert.Equal(SceneStructuralSlot.Furniture, updated.Value.Slot);
    }

    [Fact]
    public void CatalogFavoritesDocument_TogglesDistinctSortedIds()
    {
        var doc = CatalogFavoritesDocument.Empty
            .Toggle("core.m2.prop.crate")
            .Toggle("core.m2.floor.stone_slab")
            .Toggle("core.m2.prop.crate");

        Assert.Equal(["core.m2.floor.stone_slab"], doc.FavoriteAssetIds);
    }

    [Fact]
    public void LightEmissionDefaults_ValidatesOffsetY()
    {
        var hex = HexColor.Create("#FFAA55").Value!;
        Assert.True(LightEmissionDefaults.Create(SceneLightKind.Point, hex, 2.0f, 8.0f, 45.0f, false, true, 1.8f).IsSuccess);
        Assert.False(LightEmissionDefaults.Create(SceneLightKind.Point, hex, 2.0f, 8.0f, 45.0f, false, true, 6.5f).IsSuccess);
        Assert.False(LightEmissionDefaults.Create(SceneLightKind.Point, hex, 2.0f, 8.0f, 45.0f, false, true, -0.1f).IsSuccess);
    }
}
