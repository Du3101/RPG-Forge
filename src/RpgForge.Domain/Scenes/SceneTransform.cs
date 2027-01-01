using System.Text.Json.Serialization;
using RpgForge.Domain.Common;

namespace RpgForge.Domain.Scenes;

public sealed record SceneTransform
{
    public const float MinHorizontalMeters = -100.0f;
    public const float MaxHorizontalMeters = 100.0f;
    public const float MinVerticalMeters = -2.0f;
    public const float MaxVerticalMeters = 20.0f;
    public const float MinScale = 0.25f;
    public const float MaxScale = 4.0f;
    public const float DefaultScale = 1.0f;

    public Vec3Value Position { get; }
    public float RotationYDeg { get; }
    public float Scale { get; }

    [JsonConstructor]
    private SceneTransform(Vec3Value position, float rotationYDeg, float scale)
    {
        Position = position;
        RotationYDeg = NormalizeAngle(rotationYDeg);
        Scale = scale;
    }

    public static SceneTransform Identity => new(Vec3Value.Zero, 0.0f, DefaultScale);

    public static Result<SceneTransform> Create(Vec3Value position, float rotationYDeg, float scale = DefaultScale)
    {
        if (!IsPositionValid(position))
        {
            return Result<SceneTransform>.Failure(ErrorCode.InvalidSceneTransform, "position");
        }

        if (!float.IsFinite(rotationYDeg))
        {
            return Result<SceneTransform>.Failure(ErrorCode.InvalidSceneTransform, "rotationYDeg");
        }

        if (!float.IsFinite(scale) || scale < MinScale || scale > MaxScale)
        {
            return Result<SceneTransform>.Failure(ErrorCode.InvalidSceneTransform, "scale");
        }

        return Result<SceneTransform>.Success(new SceneTransform(position, rotationYDeg, scale));
    }

    public static bool IsPositionValid(Vec3Value position) =>
        position.IsFinite &&
        position.X >= MinHorizontalMeters && position.X <= MaxHorizontalMeters &&
        position.Z >= MinHorizontalMeters && position.Z <= MaxHorizontalMeters &&
        position.Y >= MinVerticalMeters && position.Y <= MaxVerticalMeters;

    public static float NormalizeAngle(float deg)
    {
        var normalized = deg % 360.0f;
        if (normalized < 0.0f)
        {
            normalized += 360.0f;
        }

        return normalized >= 360.0f ? 0.0f : normalized;
    }

    public static Vec3Value ClampPosition(Vec3Value position) => new(
        Math.Clamp(position.X, MinHorizontalMeters, MaxHorizontalMeters),
        Math.Clamp(position.Y, MinVerticalMeters, MaxVerticalMeters),
        Math.Clamp(position.Z, MinHorizontalMeters, MaxHorizontalMeters));
}
