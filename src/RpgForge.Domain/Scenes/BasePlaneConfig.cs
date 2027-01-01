using System.Text.Json.Serialization;
using RpgForge.Domain.Common;

namespace RpgForge.Domain.Scenes;

public enum BasePlaneSize
{
    Small20 = 20,
    Medium30 = 30,
    Large50 = 50
}

public enum BasePlaneSurface
{
    Grass,
    DirtStone,
    UrbanAsphalt,
    NeutralGrid
}

public enum SceneStarterTemplate
{
    OpenTerrain,
    CleanIndoorBase
}

public sealed record BasePlaneConfig
{
    public const string CleanIndoorFloorAssetId = "core.m2.floor.stone_slab";

    public BasePlaneSize SizeMeters { get; }
    public BasePlaneSurface Surface { get; }

    [JsonConstructor]
    private BasePlaneConfig(BasePlaneSize sizeMeters, BasePlaneSurface surface)
    {
        SizeMeters = sizeMeters;
        Surface = surface;
    }

    public static BasePlaneConfig Default => new(BasePlaneSize.Medium30, BasePlaneSurface.Grass);

    public static Result<BasePlaneConfig> Create(BasePlaneSize sizeMeters, BasePlaneSurface surface)
    {
        if (!Enum.IsDefined(sizeMeters) || !Enum.IsDefined(surface))
        {
            return Result<BasePlaneConfig>.Failure(ErrorCode.SceneFileCorrupted, "basePlane");
        }

        return Result<BasePlaneConfig>.Success(new BasePlaneConfig(sizeMeters, surface));
    }

    public static BasePlaneConfig FromStarter(SceneStarterTemplate starter) => starter switch
    {
        SceneStarterTemplate.OpenTerrain => new(BasePlaneSize.Medium30, BasePlaneSurface.Grass),
        SceneStarterTemplate.CleanIndoorBase => new(BasePlaneSize.Medium30, BasePlaneSurface.NeutralGrid),
        _ => Default
    };
}
