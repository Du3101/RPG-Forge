using System.Text.Json.Serialization;
using RpgForge.Domain.Characters;
using RpgForge.Domain.Common;

namespace RpgForge.Domain.Scenes;

public enum AtmospherePreset
{
    Day,
    Dusk,
    Night,
    DarkInterior
}

public sealed record AtmosphereConfig
{
    public const float MinAmbientEnergy = 0.0f;
    public const float MaxAmbientEnergy = 2.0f;
    public const float MinSunEnergy = 0.0f;
    public const float MaxSunEnergy = 4.0f;
    public const float MinSunPitchDeg = -85.0f;
    public const float MaxSunPitchDeg = -5.0f;
    public const float MinFogDensity = 0.0f;
    public const float MaxFogDensity = 0.1f;

    public AtmospherePreset Preset { get; }
    public HexColor SkyTopColorHex { get; }
    public HexColor SkyHorizonColorHex { get; }
    public HexColor AmbientColorHex { get; }
    public float AmbientEnergy { get; }
    public HexColor SunColorHex { get; }
    public float SunEnergy { get; }
    public float SunPitchDeg { get; }
    public float SunYawDeg { get; }
    public bool FogEnabled { get; }
    public HexColor FogColorHex { get; }
    public float FogDensity { get; }

    [JsonConstructor]
    private AtmosphereConfig(
        AtmospherePreset preset,
        HexColor skyTopColorHex,
        HexColor skyHorizonColorHex,
        HexColor ambientColorHex,
        float ambientEnergy,
        HexColor sunColorHex,
        float sunEnergy,
        float sunPitchDeg,
        float sunYawDeg,
        bool fogEnabled,
        HexColor fogColorHex,
        float fogDensity)
    {
        Preset = preset;
        SkyTopColorHex = skyTopColorHex;
        SkyHorizonColorHex = skyHorizonColorHex;
        AmbientColorHex = ambientColorHex;
        AmbientEnergy = ambientEnergy;
        SunColorHex = sunColorHex;
        SunEnergy = sunEnergy;
        SunPitchDeg = sunPitchDeg;
        SunYawDeg = NormalizeYaw(sunYawDeg);
        FogEnabled = fogEnabled;
        FogColorHex = fogColorHex;
        FogDensity = fogDensity;
    }

    public static Result<AtmosphereConfig> Create(
        AtmospherePreset preset,
        HexColor skyTopColorHex,
        HexColor skyHorizonColorHex,
        HexColor ambientColorHex,
        float ambientEnergy,
        HexColor sunColorHex,
        float sunEnergy,
        float sunPitchDeg,
        float sunYawDeg,
        bool fogEnabled,
        HexColor fogColorHex,
        float fogDensity)
    {
        if (!Enum.IsDefined(preset) ||
            !float.IsFinite(ambientEnergy) || ambientEnergy < MinAmbientEnergy || ambientEnergy > MaxAmbientEnergy ||
            !float.IsFinite(sunEnergy) || sunEnergy < MinSunEnergy || sunEnergy > MaxSunEnergy ||
            !float.IsFinite(sunPitchDeg) || sunPitchDeg < MinSunPitchDeg || sunPitchDeg > MaxSunPitchDeg ||
            !float.IsFinite(sunYawDeg) ||
            !float.IsFinite(fogDensity) || fogDensity < MinFogDensity || fogDensity > MaxFogDensity)
        {
            return Result<AtmosphereConfig>.Failure(ErrorCode.SceneFileCorrupted, "atmosphere");
        }

        return Result<AtmosphereConfig>.Success(new AtmosphereConfig(
            preset,
            skyTopColorHex,
            skyHorizonColorHex,
            ambientColorHex,
            ambientEnergy,
            sunColorHex,
            sunEnergy,
            sunPitchDeg,
            sunYawDeg,
            fogEnabled,
            fogColorHex,
            fogDensity));
    }

    public static AtmosphereConfig FromPreset(AtmospherePreset preset) => preset switch
    {
        AtmospherePreset.Day => new(
            AtmospherePreset.Day,
            HexColor.Create("#4E88C7").Value!,
            HexColor.Create("#CFE3F5").Value!,
            HexColor.Create("#B8CFE6").Value!,
            0.65f,
            HexColor.Create("#FFF1D6").Value!,
            1.40f,
            -48.0f,
            35.0f,
            false,
            HexColor.Create("#C8DCEE").Value!,
            0.004f),
        AtmospherePreset.Dusk => new(
            AtmospherePreset.Dusk,
            HexColor.Create("#2F2442").Value!,
            HexColor.Create("#B86B5E").Value!,
            HexColor.Create("#6D4A5D").Value!,
            0.48f,
            HexColor.Create("#FF9E64").Value!,
            0.95f,
            -22.0f,
            235.0f,
            true,
            HexColor.Create("#583E4F").Value!,
            0.012f),
        AtmospherePreset.Night => new(
            AtmospherePreset.Night,
            HexColor.Create("#0D1526").Value!,
            HexColor.Create("#253654").Value!,
            HexColor.Create("#2C3E66").Value!,
            0.35f,
            HexColor.Create("#8BB4F0").Value!,
            0.45f,
            -55.0f,
            145.0f,
            true,
            HexColor.Create("#18243B").Value!,
            0.018f),
        AtmospherePreset.DarkInterior => new(
            AtmospherePreset.DarkInterior,
            HexColor.Create("#121318").Value!,
            HexColor.Create("#1F222C").Value!,
            HexColor.Create("#363A48").Value!,
            0.30f,
            HexColor.Create("#A8B0C2").Value!,
            0.22f,
            -65.0f,
            40.0f,
            true,
            HexColor.Create("#161820").Value!,
            0.015f),
        _ => FromPreset(AtmospherePreset.Day)
    };

    public static float NormalizeYaw(float yawDeg)
    {
        var normalized = yawDeg % 360.0f;
        if (normalized < 0.0f)
        {
            normalized += 360.0f;
        }

        return normalized >= 360.0f ? 0.0f : normalized;
    }
}
