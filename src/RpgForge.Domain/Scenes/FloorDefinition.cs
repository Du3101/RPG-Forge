using RpgForge.Domain.Common;

namespace RpgForge.Domain.Scenes;

public sealed record FloorDefinition
{
    public const int MinFloors = 1;
    public const int MaxFloors = 10;
    public const int MinNameLength = 1;
    public const int MaxNameLength = 40;
    public const float MinHeightMeters = 2.0f;
    public const float MaxHeightMeters = 6.0f;
    public const float DefaultHeightMeters = 3.0f;

    public Guid Id { get; }
    public int Index { get; }
    public string Name { get; }
    public float HeightMeters { get; }

    private FloorDefinition(Guid id, int index, string name, float heightMeters)
    {
        Id = id;
        Index = index;
        Name = name;
        HeightMeters = heightMeters;
    }

    public static Result<FloorDefinition> Create(Guid id, int index, string? name, float heightMeters = DefaultHeightMeters)
    {
        if (id == Guid.Empty)
        {
            return Result<FloorDefinition>.Failure(ErrorCode.SceneFileCorrupted, "floor.id");
        }

        if (index < 0 || index >= MaxFloors)
        {
            return Result<FloorDefinition>.Failure(ErrorCode.SceneFloorLimitExceeded);
        }

        var trimmed = (name ?? string.Empty).Trim();
        if (trimmed.Length < MinNameLength)
        {
            return Result<FloorDefinition>.Failure(ErrorCode.FloorNameEmpty);
        }

        if (trimmed.Length > MaxNameLength)
        {
            trimmed = trimmed[..MaxNameLength].TrimEnd();
        }

        if (!float.IsFinite(heightMeters) || heightMeters < MinHeightMeters || heightMeters > MaxHeightMeters)
        {
            return Result<FloorDefinition>.Failure(ErrorCode.InvalidFloorHeight);
        }

        return Result<FloorDefinition>.Success(new FloorDefinition(id, index, trimmed, heightMeters));
    }

    public FloorDefinition WithIndex(int index) => new(Id, index, Name, HeightMeters);
    public FloorDefinition WithName(string trimmedName) => new(Id, Index, trimmedName, HeightMeters);
    public FloorDefinition WithHeight(float heightMeters) => new(Id, Index, Name, heightMeters);

    public static float ComputeElevation(IReadOnlyList<FloorDefinition> floors, int floorIndex)
    {
        var elevation = 0.0f;
        for (var i = 0; i < floors.Count; i++)
        {
            if (floors[i].Index < floorIndex)
            {
                elevation += floors[i].HeightMeters;
            }
        }

        return elevation;
    }
}
