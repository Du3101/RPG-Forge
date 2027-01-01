using System.Text.Json.Serialization;
using RpgForge.Domain.Common;

namespace RpgForge.Domain.Scenes;

public enum SceneAssetSource
{
    InternalCatalog,
    ProjectImport
}

public sealed record SceneObject
{
    public const int MaxAssetIdLength = 120;
    public const int MaxLabelLength = 80;

    public Guid Id { get; }
    public SceneAssetSource AssetSource { get; }
    public string AssetId { get; }
    public string? Label { get; }
    public Guid FloorId { get; }
    public Guid? GroupId { get; }
    public SceneTransform Transform { get; }
    public bool IsVisibleInEditor { get; }
    public ObjectInteractiveState? InteractiveState { get; }
    public LightEmissionConfig? LightEmission { get; }

    [JsonConstructor]
    private SceneObject(
        Guid id,
        SceneAssetSource assetSource,
        string assetId,
        string? label,
        Guid floorId,
        Guid? groupId,
        SceneTransform transform,
        bool isVisibleInEditor,
        ObjectInteractiveState? interactiveState,
        LightEmissionConfig? lightEmission)
    {
        Id = id;
        AssetSource = assetSource;
        AssetId = assetId;
        Label = label;
        FloorId = floorId;
        GroupId = groupId;
        Transform = transform;
        IsVisibleInEditor = isVisibleInEditor;
        InteractiveState = interactiveState;
        LightEmission = lightEmission;
    }

    public static Result<SceneObject> Create(
        Guid id,
        SceneAssetSource assetSource,
        string? assetId,
        string? label,
        Guid floorId,
        Guid? groupId,
        SceneTransform transform,
        bool isVisibleInEditor = true,
        ObjectInteractiveState? interactiveState = null,
        LightEmissionConfig? lightEmission = null)
    {
        if (id == Guid.Empty || floorId == Guid.Empty || !Enum.IsDefined(assetSource))
        {
            return Result<SceneObject>.Failure(ErrorCode.SceneFileCorrupted, "sceneObject");
        }

        var trimmedAssetId = (assetId ?? string.Empty).Trim();
        if (trimmedAssetId.Length == 0 || trimmedAssetId.Length > MaxAssetIdLength)
        {
            return Result<SceneObject>.Failure(ErrorCode.SceneFileCorrupted, "sceneObject.assetId");
        }

        if (groupId == Guid.Empty)
        {
            return Result<SceneObject>.Failure(ErrorCode.SceneFileCorrupted, "sceneObject.groupId");
        }

        string? cleanLabel = null;
        if (!string.IsNullOrWhiteSpace(label))
        {
            cleanLabel = label.Trim();
            if (cleanLabel.Length > MaxLabelLength)
            {
                cleanLabel = cleanLabel[..MaxLabelLength].TrimEnd();
            }
        }

        return Result<SceneObject>.Success(new SceneObject(
            id,
            assetSource,
            trimmedAssetId,
            cleanLabel,
            floorId,
            groupId,
            transform,
            isVisibleInEditor,
            interactiveState,
            lightEmission));
    }

    public SceneObject WithTransform(SceneTransform transform) =>
        new(Id, AssetSource, AssetId, Label, FloorId, GroupId, transform, IsVisibleInEditor, InteractiveState, LightEmission);

    public SceneObject WithVisibility(bool visible) =>
        new(Id, AssetSource, AssetId, Label, FloorId, GroupId, Transform, visible, InteractiveState, LightEmission);

    public SceneObject WithGroup(Guid? groupId) =>
        new(Id, AssetSource, AssetId, Label, FloorId, groupId, Transform, IsVisibleInEditor, InteractiveState, LightEmission);

    public SceneObject WithFloor(Guid floorId, Guid? groupId = null) =>
        new(Id, AssetSource, AssetId, Label, floorId, groupId, Transform, IsVisibleInEditor, InteractiveState, LightEmission);

    public SceneObject WithLabel(string? label)
    {
        var clean = string.IsNullOrWhiteSpace(label) ? null : label.Trim();
        if (clean is not null && clean.Length > MaxLabelLength)
        {
            clean = clean[..MaxLabelLength].TrimEnd();
        }

        return new(Id, AssetSource, AssetId, clean, FloorId, GroupId, Transform, IsVisibleInEditor, InteractiveState, LightEmission);
    }

    public SceneObject WithInteractiveState(ObjectInteractiveState? interactiveState, LightEmissionConfig? lightEmission = null) =>
        new(Id, AssetSource, AssetId, Label, FloorId, GroupId, Transform, IsVisibleInEditor, interactiveState, lightEmission ?? LightEmission);

    public SceneObject WithLightEmission(LightEmissionConfig emission) =>
        new(Id, AssetSource, AssetId, Label, FloorId, GroupId, Transform, IsVisibleInEditor,
            new ObjectInteractiveState(InteractiveState?.DefaultDoorOpen, emission.IsDefaultOn),
            emission);

    public SceneObject CloneWithNewId(Guid newId, Vec3Value positionOffset, Guid? newGroupId)
    {
        var clamped = SceneTransform.ClampPosition(Transform.Position.Add(positionOffset));
        var newTransform = SceneTransform.Create(clamped, Transform.RotationYDeg, Transform.Scale).Value!;
        return new(newId, AssetSource, AssetId, Label, FloorId, newGroupId, newTransform, IsVisibleInEditor, InteractiveState, LightEmission);
    }
}

public sealed record SceneObjectGroup
{
    public const int MinNameLength = 1;
    public const int MaxNameLength = 60;

    public Guid Id { get; }
    public string Name { get; }
    public Guid FloorId { get; }
    public bool IsVisibleInEditor { get; }

    [JsonConstructor]
    private SceneObjectGroup(Guid id, string name, Guid floorId, bool isVisibleInEditor)
    {
        Id = id;
        Name = name;
        FloorId = floorId;
        IsVisibleInEditor = isVisibleInEditor;
    }

    public static Result<SceneObjectGroup> Create(Guid id, string? name, Guid floorId, bool isVisibleInEditor = true)
    {
        if (id == Guid.Empty || floorId == Guid.Empty)
        {
            return Result<SceneObjectGroup>.Failure(ErrorCode.SceneFileCorrupted, "group");
        }

        var trimmed = (name ?? string.Empty).Trim();
        if (trimmed.Length < MinNameLength)
        {
            trimmed = "Grupo";
        }

        if (trimmed.Length > MaxNameLength)
        {
            trimmed = trimmed[..MaxNameLength].TrimEnd();
        }

        return Result<SceneObjectGroup>.Success(new SceneObjectGroup(id, trimmed, floorId, isVisibleInEditor));
    }

    public SceneObjectGroup WithVisibility(bool visible) => new(Id, Name, FloorId, visible);
    public SceneObjectGroup WithFloor(Guid floorId) => new(Id, Name, floorId, IsVisibleInEditor);
    public SceneObjectGroup WithName(string name)
    {
        var trimmed = name.Trim();
        if (trimmed.Length > MaxNameLength)
        {
            trimmed = trimmed[..MaxNameLength].TrimEnd();
        }

        return new(Id, trimmed.Length == 0 ? Name : trimmed, FloorId, IsVisibleInEditor);
    }
}

public sealed record SceneLight
{
    public const int MinLabelLength = 1;
    public const int MaxLabelLength = 60;
    public const float MinPitchDeg = -90.0f;
    public const float MaxPitchDeg = 90.0f;

    public Guid Id { get; }
    public string Label { get; }
    public Guid FloorId { get; }
    public Vec3Value Position { get; }
    public float PitchDeg { get; }
    public float YawDeg { get; }
    public LightEmissionConfig Emission { get; }
    public bool IsVisibleInEditor { get; }

    [JsonConstructor]
    private SceneLight(
        Guid id,
        string label,
        Guid floorId,
        Vec3Value position,
        float pitchDeg,
        float yawDeg,
        LightEmissionConfig emission,
        bool isVisibleInEditor)
    {
        Id = id;
        Label = label;
        FloorId = floorId;
        Position = position;
        PitchDeg = pitchDeg;
        YawDeg = SceneTransform.NormalizeAngle(yawDeg);
        Emission = emission;
        IsVisibleInEditor = isVisibleInEditor;
    }

    public static Result<SceneLight> Create(
        Guid id,
        string? label,
        Guid floorId,
        Vec3Value position,
        float pitchDeg,
        float yawDeg,
        LightEmissionConfig emission,
        bool isVisibleInEditor = true)
    {
        if (id == Guid.Empty || floorId == Guid.Empty)
        {
            return Result<SceneLight>.Failure(ErrorCode.SceneFileCorrupted, "sceneLight");
        }

        if (!SceneTransform.IsPositionValid(position))
        {
            return Result<SceneLight>.Failure(ErrorCode.InvalidSceneTransform, "light.position");
        }

        if (!float.IsFinite(pitchDeg) || pitchDeg < MinPitchDeg || pitchDeg > MaxPitchDeg || !float.IsFinite(yawDeg))
        {
            return Result<SceneLight>.Failure(ErrorCode.InvalidSceneTransform, "light.orientation");
        }

        var trimmed = (label ?? string.Empty).Trim();
        if (trimmed.Length < MinLabelLength)
        {
            return Result<SceneLight>.Failure(ErrorCode.SceneFileCorrupted, "light.label");
        }

        if (trimmed.Length > MaxLabelLength)
        {
            trimmed = trimmed[..MaxLabelLength].TrimEnd();
        }

        return Result<SceneLight>.Success(new SceneLight(id, trimmed, floorId, position, pitchDeg, yawDeg, emission, isVisibleInEditor));
    }

    public SceneLight WithPosition(Vec3Value position) => new(Id, Label, FloorId, position, PitchDeg, YawDeg, Emission, IsVisibleInEditor);
    public SceneLight WithVisibility(bool visible) => new(Id, Label, FloorId, Position, PitchDeg, YawDeg, Emission, visible);
    public SceneLight WithFloor(Guid floorId) => new(Id, Label, floorId, Position, PitchDeg, YawDeg, Emission, IsVisibleInEditor);
    public SceneLight WithDetails(string label, float pitchDeg, float yawDeg, LightEmissionConfig emission) =>
        new(Id, label, FloorId, Position, pitchDeg, yawDeg, emission, IsVisibleInEditor);
}
