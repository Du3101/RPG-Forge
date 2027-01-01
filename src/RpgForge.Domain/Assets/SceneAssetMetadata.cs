using RpgForge.Domain.Characters;
using RpgForge.Domain.Common;

namespace RpgForge.Domain.Assets;

public enum SceneStructuralSlot
{
    Floor,
    Wall,
    DoorWall,
    WindowWall,
    Pillar,
    Stairs,
    Roof,
    Ramp,
    Elevation,
    Furniture,
    Outdoor,
    LightFixture,
    Prop,
    Creature
}

public enum SceneInteractivityKind
{
    None,
    Door,
    LightSource
}

public enum SceneLightKind
{
    Point,
    Spot
}

public static class SceneSlotNames
{
    public static string ToWireValue(this SceneStructuralSlot slot) => slot switch
    {
        SceneStructuralSlot.Floor => "floor",
        SceneStructuralSlot.Wall => "wall",
        SceneStructuralSlot.DoorWall => "door_wall",
        SceneStructuralSlot.WindowWall => "window_wall",
        SceneStructuralSlot.Pillar => "pillar",
        SceneStructuralSlot.Stairs => "stairs",
        SceneStructuralSlot.Roof => "roof",
        SceneStructuralSlot.Ramp => "ramp",
        SceneStructuralSlot.Elevation => "elevation",
        SceneStructuralSlot.Furniture => "furniture",
        SceneStructuralSlot.Outdoor => "outdoor",
        SceneStructuralSlot.LightFixture => "light_fixture",
        SceneStructuralSlot.Prop => "prop",
        SceneStructuralSlot.Creature => "creature",
        _ => throw new ArgumentOutOfRangeException(nameof(slot))
    };

    public static bool TryParse(string? raw, out SceneStructuralSlot slot)
    {
        switch (raw)
        {
            case "floor": slot = SceneStructuralSlot.Floor; return true;
            case "wall": slot = SceneStructuralSlot.Wall; return true;
            case "door_wall": slot = SceneStructuralSlot.DoorWall; return true;
            case "window_wall": slot = SceneStructuralSlot.WindowWall; return true;
            case "pillar": slot = SceneStructuralSlot.Pillar; return true;
            case "stairs": slot = SceneStructuralSlot.Stairs; return true;
            case "roof": slot = SceneStructuralSlot.Roof; return true;
            case "ramp": slot = SceneStructuralSlot.Ramp; return true;
            case "elevation": slot = SceneStructuralSlot.Elevation; return true;
            case "furniture": slot = SceneStructuralSlot.Furniture; return true;
            case "outdoor": slot = SceneStructuralSlot.Outdoor; return true;
            case "light_fixture": slot = SceneStructuralSlot.LightFixture; return true;
            case "prop": slot = SceneStructuralSlot.Prop; return true;
            case "creature": slot = SceneStructuralSlot.Creature; return true;
            default: slot = default; return false;
        }
    }

    public static bool IsValidForCategory(SceneStructuralSlot slot, AssetCategory category) => category switch
    {
        AssetCategory.SceneStructure => slot is SceneStructuralSlot.Floor or SceneStructuralSlot.Wall
            or SceneStructuralSlot.DoorWall or SceneStructuralSlot.WindowWall
            or SceneStructuralSlot.Pillar or SceneStructuralSlot.Stairs
            or SceneStructuralSlot.Roof or SceneStructuralSlot.Ramp or SceneStructuralSlot.Elevation,
        AssetCategory.SceneProp => slot is SceneStructuralSlot.Furniture or SceneStructuralSlot.Outdoor
            or SceneStructuralSlot.LightFixture or SceneStructuralSlot.Prop,
        AssetCategory.Creature => slot == SceneStructuralSlot.Creature,
        _ => false
    };
}

public sealed record AssetFootprint
{
    public float WidthX { get; }
    public float HeightY { get; }
    public float DepthZ { get; }

    private AssetFootprint(float widthX, float heightY, float depthZ)
    {
        WidthX = widthX;
        HeightY = heightY;
        DepthZ = depthZ;
    }

    public static Result<AssetFootprint> Create(float widthX, float heightY, float depthZ)
    {
        if (!float.IsFinite(widthX) || widthX <= 0.0f ||
            !float.IsFinite(heightY) || heightY <= 0.0f ||
            !float.IsFinite(depthZ) || depthZ <= 0.0f)
        {
            return Result<AssetFootprint>.Failure(ErrorCode.CatalogLoadFailed, "footprint");
        }

        return Result<AssetFootprint>.Success(new AssetFootprint(widthX, heightY, depthZ));
    }
}

public sealed record LightEmissionDefaults
{
    public const float MinIntensity = 0.1f;
    public const float MaxIntensity = 8.0f;
    public const float MinRangeMeters = 1.0f;
    public const float MaxRangeMeters = 40.0f;
    public const float MinSpotAngleDeg = 15.0f;
    public const float MaxSpotAngleDeg = 85.0f;
    public const float MinOffsetY = 0.0f;
    public const float MaxOffsetY = 6.0f;
    public const float DefaultOffsetY = 0.8f;

    public SceneLightKind Kind { get; }
    public HexColor ColorHex { get; }
    public float Intensity { get; }
    public float RangeMeters { get; }
    public float SpotAngleDeg { get; }
    public bool CastShadow { get; }
    public bool IsDefaultOn { get; }
    public float OffsetY { get; }

    private LightEmissionDefaults(
        SceneLightKind kind,
        HexColor colorHex,
        float intensity,
        float rangeMeters,
        float spotAngleDeg,
        bool castShadow,
        bool isDefaultOn,
        float offsetY)
    {
        Kind = kind;
        ColorHex = colorHex;
        Intensity = intensity;
        RangeMeters = rangeMeters;
        SpotAngleDeg = spotAngleDeg;
        CastShadow = castShadow;
        IsDefaultOn = isDefaultOn;
        OffsetY = offsetY;
    }

    public static Result<LightEmissionDefaults> Create(
        SceneLightKind kind,
        HexColor colorHex,
        float intensity,
        float rangeMeters,
        float spotAngleDeg,
        bool castShadow,
        bool isDefaultOn,
        float offsetY = DefaultOffsetY)
    {
        if (!Enum.IsDefined(kind) ||
            !float.IsFinite(intensity) || intensity < MinIntensity || intensity > MaxIntensity ||
            !float.IsFinite(rangeMeters) || rangeMeters < MinRangeMeters || rangeMeters > MaxRangeMeters ||
            !float.IsFinite(spotAngleDeg) || spotAngleDeg < MinSpotAngleDeg || spotAngleDeg > MaxSpotAngleDeg ||
            !float.IsFinite(offsetY) || offsetY < MinOffsetY || offsetY > MaxOffsetY)
        {
            return Result<LightEmissionDefaults>.Failure(ErrorCode.CatalogLoadFailed, "defaultLight");
        }

        return Result<LightEmissionDefaults>.Success(new LightEmissionDefaults(
            kind, colorHex, intensity, rangeMeters, spotAngleDeg, castShadow, isDefaultOn, offsetY));
    }
}
