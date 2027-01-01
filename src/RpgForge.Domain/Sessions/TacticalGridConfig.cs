using System.Text.Json.Serialization;
using RpgForge.Domain.Common;

namespace RpgForge.Domain.Sessions;

public sealed record TacticalGridConfig
{
    public const float DefaultCellSizeMeters = 1.0f;
    public const float DefaultOpacity = 0.35f;
    public const float MinOpacity = 0.10f;
    public const float MaxOpacity = 1.00f;

    public static readonly IReadOnlyList<float> AllowedCellSizes = [1.0f, 1.5f, 2.0f];

    public static TacticalGridConfig Default { get; } = new(false, DefaultCellSizeMeters, DefaultOpacity, false);

    public bool IsVisible { get; }
    public float CellSizeMeters { get; }
    public float Opacity { get; }
    public bool SnapTokensToGrid { get; }

    [JsonConstructor]
    private TacticalGridConfig(bool isVisible, float cellSizeMeters, float opacity, bool snapTokensToGrid)
    {
        IsVisible = isVisible;
        CellSizeMeters = cellSizeMeters;
        Opacity = opacity;
        SnapTokensToGrid = snapTokensToGrid;
    }

    public static bool IsAllowedCellSize(float cellSizeMeters) =>
        float.IsFinite(cellSizeMeters) &&
        AllowedCellSizes.Any(s => MathF.Abs(s - cellSizeMeters) < 0.001f);

    public static Result<TacticalGridConfig> Create(
        bool isVisible,
        float cellSizeMeters,
        float opacity,
        bool snapTokensToGrid)
    {
        if (!IsAllowedCellSize(cellSizeMeters))
        {
            return Result<TacticalGridConfig>.Failure(ErrorCode.SessionFileCorrupted, "tacticalGrid.cellSizeMeters");
        }

        if (!float.IsFinite(opacity) || opacity < MinOpacity || opacity > MaxOpacity)
        {
            return Result<TacticalGridConfig>.Failure(ErrorCode.SessionFileCorrupted, "tacticalGrid.opacity");
        }

        var canonicalSize = AllowedCellSizes.First(s => MathF.Abs(s - cellSizeMeters) < 0.001f);
        return Result<TacticalGridConfig>.Success(new TacticalGridConfig(isVisible, canonicalSize, opacity, snapTokensToGrid));
    }

    public float SnapToCellCenter(float value) =>
        MathF.Floor(value / CellSizeMeters) * CellSizeMeters + CellSizeMeters * 0.5f;
}
