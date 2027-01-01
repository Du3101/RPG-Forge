using System.Text.RegularExpressions;
using RpgForge.Domain.Common;

namespace RpgForge.Domain.Scenes;

public sealed record SceneSummary(
    Guid Id,
    string Name,
    int ObjectCount,
    int FloorCount,
    int LightCount,
    BasePlaneSize BasePlaneSize,
    BasePlaneSurface BasePlaneSurface,
    DateTimeOffset UpdatedAtUtc);

public sealed record SceneDocument
{
    public const int CurrentSchemaVersion = 1;
    public const int MaxNameLength = 80;

    public int SchemaVersion { get; }
    public Guid Id { get; }
    public string Name { get; }
    public DateTimeOffset CreatedAtUtc { get; }
    public DateTimeOffset UpdatedAtUtc { get; }
    public BasePlaneConfig BasePlane { get; }
    public AtmosphereConfig Atmosphere { get; }
    public IReadOnlyList<FloorDefinition> Floors { get; }
    public IReadOnlyList<SceneObject> Objects { get; }
    public IReadOnlyList<SceneObjectGroup> Groups { get; }
    public IReadOnlyList<SceneLight> Lights { get; }

    private SceneDocument(
        int schemaVersion,
        Guid id,
        string name,
        DateTimeOffset createdAtUtc,
        DateTimeOffset updatedAtUtc,
        BasePlaneConfig basePlane,
        AtmosphereConfig atmosphere,
        IReadOnlyList<FloorDefinition> floors,
        IReadOnlyList<SceneObject> objects,
        IReadOnlyList<SceneObjectGroup> groups,
        IReadOnlyList<SceneLight> lights)
    {
        SchemaVersion = schemaVersion;
        Id = id;
        Name = name;
        CreatedAtUtc = createdAtUtc;
        UpdatedAtUtc = updatedAtUtc;
        BasePlane = basePlane;
        Atmosphere = atmosphere;
        Floors = floors;
        Objects = objects;
        Groups = groups;
        Lights = lights;
    }

    public static Result<string> ValidateName(string? rawName)
    {
        var trimmed = (rawName ?? string.Empty).Trim();
        if (trimmed.Length == 0)
        {
            return Result<string>.Failure(ErrorCode.SceneNameEmpty);
        }

        if (trimmed.Length > MaxNameLength)
        {
            return Result<string>.Failure(ErrorCode.SceneNameTooLong);
        }

        return Result<string>.Success(trimmed);
    }

    public static Result<SceneDocument> Create(
        Guid id,
        string? rawName,
        DateTimeOffset createdAtUtc,
        DateTimeOffset updatedAtUtc,
        BasePlaneConfig basePlane,
        AtmosphereConfig atmosphere,
        IReadOnlyList<FloorDefinition> floors,
        IReadOnlyList<SceneObject>? objects = null,
        IReadOnlyList<SceneObjectGroup>? groups = null,
        IReadOnlyList<SceneLight>? lights = null,
        int schemaVersion = CurrentSchemaVersion)
    {
        if (schemaVersion != CurrentSchemaVersion)
        {
            return Result<SceneDocument>.Failure(ErrorCode.UnsupportedSchemaVersion);
        }

        if (id == Guid.Empty)
        {
            return Result<SceneDocument>.Failure(ErrorCode.SceneFileCorrupted, "id");
        }

        var nameResult = ValidateName(rawName);
        if (!nameResult.IsSuccess)
        {
            return Result<SceneDocument>.Failure(nameResult.Error!);
        }

        var createdUtc = createdAtUtc.ToUniversalTime();
        var updatedUtc = updatedAtUtc.ToUniversalTime();
        if (updatedUtc < createdUtc)
        {
            return Result<SceneDocument>.Failure(ErrorCode.SceneFileCorrupted, "updatedAtUtc");
        }

        if (floors is null || floors.Count < FloorDefinition.MinFloors)
        {
            return Result<SceneDocument>.Failure(ErrorCode.SceneCannotDeleteLastFloor);
        }

        if (floors.Count > FloorDefinition.MaxFloors)
        {
            return Result<SceneDocument>.Failure(ErrorCode.SceneFloorLimitExceeded);
        }

        var floorIds = new HashSet<Guid>();
        foreach (var floor in floors)
        {
            if (!floorIds.Add(floor.Id))
            {
                return Result<SceneDocument>.Failure(ErrorCode.SceneFileCorrupted, "duplicate_floor_id");
            }
        }

        var orderedFloors = floors
            .OrderBy(f => f.Index)
            .Select((f, idx) => f.Index == idx ? f : f.WithIndex(idx))
            .ToArray();

        var groupList = (groups ?? Array.Empty<SceneObjectGroup>()).ToArray();
        var groupMap = new Dictionary<Guid, SceneObjectGroup>(groupList.Length);
        foreach (var grp in groupList)
        {
            if (!floorIds.Contains(grp.FloorId) || !groupMap.TryAdd(grp.Id, grp))
            {
                return Result<SceneDocument>.Failure(ErrorCode.SceneFileCorrupted, "group");
            }
        }

        var objectList = (objects ?? Array.Empty<SceneObject>()).ToArray();
        var objectIds = new HashSet<Guid>();
        foreach (var obj in objectList)
        {
            if (!objectIds.Add(obj.Id) || !floorIds.Contains(obj.FloorId))
            {
                return Result<SceneDocument>.Failure(ErrorCode.SceneFileCorrupted, "object");
            }

            if (obj.GroupId is not null)
            {
                if (!groupMap.TryGetValue(obj.GroupId.Value, out var grp) || grp.FloorId != obj.FloorId)
                {
                    return Result<SceneDocument>.Failure(ErrorCode.GroupRequiresSameFloor);
                }
            }
        }

        var lightList = (lights ?? Array.Empty<SceneLight>()).ToArray();
        var lightIds = new HashSet<Guid>();
        foreach (var light in lightList)
        {
            if (!lightIds.Add(light.Id) || !floorIds.Contains(light.FloorId))
            {
                return Result<SceneDocument>.Failure(ErrorCode.SceneFileCorrupted, "light");
            }
        }

        if (SceneLightingBudget.CountLocalizedLights(objectList, lightList) > SceneLightingBudget.MaxLocalizedLights)
        {
            return Result<SceneDocument>.Failure(ErrorCode.SceneLightLimitExceeded);
        }

        if (SceneLightingBudget.CountShadowCastingLights(objectList, lightList) > SceneLightingBudget.MaxShadowCastingLights)
        {
            return Result<SceneDocument>.Failure(ErrorCode.SceneShadowLightLimitExceeded);
        }

        return Result<SceneDocument>.Success(new SceneDocument(
            schemaVersion,
            id,
            nameResult.Value!,
            createdUtc,
            updatedUtc,
            basePlane,
            atmosphere,
            orderedFloors,
            objectList,
            groupList,
            lightList));
    }

    public SceneSummary ToSummary() => new(
        Id,
        Name,
        Objects.Count,
        Floors.Count,
        SceneLightingBudget.CountLocalizedLights(Objects, Lights),
        BasePlane.SizeMeters,
        BasePlane.Surface,
        UpdatedAtUtc);

    public float GetFloorElevation(Guid floorId)
    {
        var floor = Floors.FirstOrDefault(f => f.Id == floorId);
        return floor is null ? 0.0f : FloorDefinition.ComputeElevation(Floors, floor.Index);
    }

    public bool StructurallyEquals(SceneDocument? other)
    {
        if (other is null) return false;
        if (ReferenceEquals(this, other)) return true;

        return SchemaVersion == other.SchemaVersion &&
               Id == other.Id &&
               string.Equals(Name, other.Name, StringComparison.Ordinal) &&
               BasePlane == other.BasePlane &&
               Atmosphere == other.Atmosphere &&
               Floors.SequenceEqual(other.Floors) &&
               Objects.SequenceEqual(other.Objects) &&
               Groups.SequenceEqual(other.Groups) &&
               Lights.SequenceEqual(other.Lights);
    }

    public SceneDocument WithUpdatedTimestamp(DateTimeOffset updatedAtUtc)
    {
        var utc = updatedAtUtc.ToUniversalTime();
        var clamped = utc < CreatedAtUtc ? CreatedAtUtc : utc;
        return new(SchemaVersion, Id, Name, CreatedAtUtc, clamped, BasePlane, Atmosphere, Floors, Objects, Groups, Lights);
    }

    public SceneDocument WithName(string name) =>
        new(SchemaVersion, Id, name, CreatedAtUtc, UpdatedAtUtc, BasePlane, Atmosphere, Floors, Objects, Groups, Lights);

    public SceneDocument WithBasePlane(BasePlaneConfig basePlane) =>
        new(SchemaVersion, Id, Name, CreatedAtUtc, UpdatedAtUtc, basePlane, Atmosphere, Floors, Objects, Groups, Lights);

    public SceneDocument WithAtmosphere(AtmosphereConfig atmosphere) =>
        new(SchemaVersion, Id, Name, CreatedAtUtc, UpdatedAtUtc, BasePlane, atmosphere, Floors, Objects, Groups, Lights);

    public SceneDocument WithSceneGraph(
        IReadOnlyList<FloorDefinition>? floors = null,
        IReadOnlyList<SceneObject>? objects = null,
        IReadOnlyList<SceneObjectGroup>? groups = null,
        IReadOnlyList<SceneLight>? lights = null) =>
        new(
            SchemaVersion,
            Id,
            Name,
            CreatedAtUtc,
            UpdatedAtUtc,
            BasePlane,
            Atmosphere,
            floors ?? Floors,
            objects ?? Objects,
            groups ?? Groups,
            lights ?? Lights);

    public static string BuildUniqueCopyName(string sourceName, string suffixWord, IReadOnlyCollection<string> existingNames)
    {
        var normalizedSuffix = Regex.Escape(suffixWord.Trim());
        var stripped = Regex.Replace(sourceName.Trim(), $@"\s*\({normalizedSuffix}(?:\s+\d+)?\)$", string.Empty, RegexOptions.IgnoreCase).Trim();
        if (string.IsNullOrWhiteSpace(stripped))
        {
            stripped = sourceName.Trim();
        }

        var taken = new HashSet<string>(existingNames, StringComparer.OrdinalIgnoreCase);
        for (var n = 1; n < 10_000; n++)
        {
            var tag = n == 1 ? $" ({suffixWord.Trim()})" : $" ({suffixWord.Trim()} {n})";
            var maxBase = Math.Max(1, MaxNameLength - tag.Length);
            var basePart = stripped.Length > maxBase ? stripped[..maxBase].TrimEnd() : stripped;
            var candidate = $"{basePart}{tag}";
            if (!taken.Contains(candidate))
            {
                return candidate;
            }
        }

        return $"{stripped[..Math.Min(stripped.Length, MaxNameLength - 6)].TrimEnd()} ({suffixWord.Trim()})";
    }
}
