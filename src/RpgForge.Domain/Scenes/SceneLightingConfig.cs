using System.Text.Json.Serialization;
using RpgForge.Domain.Assets;
using RpgForge.Domain.Characters;
using RpgForge.Domain.Common;

namespace RpgForge.Domain.Scenes;

public sealed record LightEmissionConfig
{
    public const float MinIntensity = LightEmissionDefaults.MinIntensity;
    public const float MaxIntensity = LightEmissionDefaults.MaxIntensity;
    public const float MinRangeMeters = LightEmissionDefaults.MinRangeMeters;
    public const float MaxRangeMeters = LightEmissionDefaults.MaxRangeMeters;
    public const float MinSpotAngleDeg = LightEmissionDefaults.MinSpotAngleDeg;
    public const float MaxSpotAngleDeg = LightEmissionDefaults.MaxSpotAngleDeg;

    public SceneLightKind Kind { get; }
    public HexColor ColorHex { get; }
    public float Intensity { get; }
    public float RangeMeters { get; }
    public float SpotAngleDeg { get; }
    public bool CastShadow { get; }
    public bool IsDefaultOn { get; }

    [JsonConstructor]
    private LightEmissionConfig(
        SceneLightKind kind,
        HexColor colorHex,
        float intensity,
        float rangeMeters,
        float spotAngleDeg,
        bool castShadow,
        bool isDefaultOn)
    {
        Kind = kind;
        ColorHex = colorHex;
        Intensity = intensity;
        RangeMeters = rangeMeters;
        SpotAngleDeg = spotAngleDeg;
        CastShadow = castShadow;
        IsDefaultOn = isDefaultOn;
    }

    public static Result<LightEmissionConfig> Create(
        SceneLightKind kind,
        HexColor colorHex,
        float intensity,
        float rangeMeters,
        float spotAngleDeg,
        bool castShadow,
        bool isDefaultOn)
    {
        if (!Enum.IsDefined(kind) ||
            !float.IsFinite(intensity) || intensity < MinIntensity || intensity > MaxIntensity ||
            !float.IsFinite(rangeMeters) || rangeMeters < MinRangeMeters || rangeMeters > MaxRangeMeters ||
            !float.IsFinite(spotAngleDeg) || spotAngleDeg < MinSpotAngleDeg || spotAngleDeg > MaxSpotAngleDeg)
        {
            return Result<LightEmissionConfig>.Failure(ErrorCode.SceneFileCorrupted, "lightEmission");
        }

        return Result<LightEmissionConfig>.Success(new LightEmissionConfig(
            kind, colorHex, intensity, rangeMeters, spotAngleDeg, castShadow, isDefaultOn));
    }

    public static LightEmissionConfig FromDefaults(LightEmissionDefaults defaults) => new(
        defaults.Kind,
        defaults.ColorHex,
        defaults.Intensity,
        defaults.RangeMeters,
        defaults.SpotAngleDeg,
        defaults.CastShadow,
        defaults.IsDefaultOn);

    public static LightEmissionConfig DefaultPoint => new(
        SceneLightKind.Point,
        HexColor.Create("#FFCC88").Value!,
        2.0f,
        8.0f,
        45.0f,
        false,
        true);

    public static LightEmissionConfig DefaultSpot => new(
        SceneLightKind.Spot,
        HexColor.Create("#FFE2B0").Value!,
        2.6f,
        12.0f,
        42.0f,
        false,
        true);

    public LightEmissionConfig WithCastShadow(bool castShadow) =>
        new(Kind, ColorHex, Intensity, RangeMeters, SpotAngleDeg, castShadow, IsDefaultOn);

    public LightEmissionConfig WithIsDefaultOn(bool isDefaultOn) =>
        new(Kind, ColorHex, Intensity, RangeMeters, SpotAngleDeg, CastShadow, isDefaultOn);
}

public sealed record ObjectInteractiveState(
    bool? DefaultDoorOpen = null,
    bool? DefaultLightOn = null);

public static class SceneLightingBudget
{
    public const int MaxLocalizedLights = 32;
    public const int MaxShadowCastingLights = 8;

    public static int CountLocalizedLights(IReadOnlyList<SceneObject> objects, IReadOnlyList<SceneLight> lights) =>
        objects.Count(o => o.LightEmission is not null) + lights.Count;

    public static int CountShadowCastingLights(IReadOnlyList<SceneObject> objects, IReadOnlyList<SceneLight> lights) =>
        objects.Count(o => o.LightEmission?.CastShadow == true) + lights.Count(l => l.Emission.CastShadow);
}
