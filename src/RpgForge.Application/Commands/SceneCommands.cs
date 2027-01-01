using RpgForge.Domain.Scenes;

namespace RpgForge.Application.Commands;

public sealed record SceneObjectTransformUpdate(Guid ObjectId, SceneTransform Transform);

public sealed record RenameSceneCommand(
    Guid CommandId,
    DateTimeOffset TimestampUtc,
    Guid? ActorId,
    Guid TargetProjectId,
    Guid TargetSceneId,
    string NewName) : IAppCommand;

public sealed record SetBasePlaneCommand(
    Guid CommandId,
    DateTimeOffset TimestampUtc,
    Guid? ActorId,
    Guid TargetProjectId,
    Guid TargetSceneId,
    BasePlaneConfig BasePlane) : IAppCommand;

public sealed record PlaceSceneObjectCommand(
    Guid CommandId,
    DateTimeOffset TimestampUtc,
    Guid? ActorId,
    Guid TargetProjectId,
    Guid TargetSceneId,
    SceneObject SceneObject) : IAppCommand;

public sealed record TransformSceneObjectsCommand(
    Guid CommandId,
    DateTimeOffset TimestampUtc,
    Guid? ActorId,
    Guid TargetProjectId,
    Guid TargetSceneId,
    IReadOnlyList<SceneObjectTransformUpdate> Updates) : IAppCommand;

public sealed record DuplicateSceneObjectsCommand(
    Guid CommandId,
    DateTimeOffset TimestampUtc,
    Guid? ActorId,
    Guid TargetProjectId,
    Guid TargetSceneId,
    IReadOnlyList<Guid> SourceObjectIds,
    Vec3Value PositionOffset,
    IReadOnlyDictionary<Guid, Guid> NewObjectIdMap,
    IReadOnlyDictionary<Guid, Guid>? NewGroupIdMap = null) : IAppCommand;

public sealed record RemoveSceneObjectsCommand(
    Guid CommandId,
    DateTimeOffset TimestampUtc,
    Guid? ActorId,
    Guid TargetProjectId,
    Guid TargetSceneId,
    IReadOnlyList<Guid> ObjectIds) : IAppCommand;

public sealed record SetSceneObjectsVisibilityCommand(
    Guid CommandId,
    DateTimeOffset TimestampUtc,
    Guid? ActorId,
    Guid TargetProjectId,
    Guid TargetSceneId,
    IReadOnlyList<Guid> ObjectIds,
    IReadOnlyList<Guid> GroupIds,
    bool IsVisibleInEditor) : IAppCommand;

public sealed record SetSceneObjectInteractiveStateCommand(
    Guid CommandId,
    DateTimeOffset TimestampUtc,
    Guid? ActorId,
    Guid TargetProjectId,
    Guid TargetSceneId,
    Guid ObjectId,
    ObjectInteractiveState InteractiveState) : IAppCommand;

public sealed record SetSceneObjectLightEmissionCommand(
    Guid CommandId,
    DateTimeOffset TimestampUtc,
    Guid? ActorId,
    Guid TargetProjectId,
    Guid TargetSceneId,
    Guid ObjectId,
    LightEmissionConfig LightEmission) : IAppCommand;

public sealed record GroupSceneObjectsCommand(
    Guid CommandId,
    DateTimeOffset TimestampUtc,
    Guid? ActorId,
    Guid TargetProjectId,
    Guid TargetSceneId,
    Guid GroupId,
    string GroupName,
    IReadOnlyList<Guid> ObjectIds) : IAppCommand;

public sealed record UngroupSceneObjectsCommand(
    Guid CommandId,
    DateTimeOffset TimestampUtc,
    Guid? ActorId,
    Guid TargetProjectId,
    Guid TargetSceneId,
    Guid GroupId) : IAppCommand;

public sealed record MoveSceneItemsToFloorCommand(
    Guid CommandId,
    DateTimeOffset TimestampUtc,
    Guid? ActorId,
    Guid TargetProjectId,
    Guid TargetSceneId,
    Guid TargetFloorId,
    IReadOnlyList<Guid> ObjectIds,
    IReadOnlyList<Guid> GroupIds,
    IReadOnlyList<Guid> LightIds) : IAppCommand;

public sealed record AddSceneFloorCommand(
    Guid CommandId,
    DateTimeOffset TimestampUtc,
    Guid? ActorId,
    Guid TargetProjectId,
    Guid TargetSceneId,
    Guid FloorId,
    string Name,
    float HeightMeters) : IAppCommand;

public sealed record RenameSceneFloorCommand(
    Guid CommandId,
    DateTimeOffset TimestampUtc,
    Guid? ActorId,
    Guid TargetProjectId,
    Guid TargetSceneId,
    Guid FloorId,
    string NewName) : IAppCommand;

public sealed record SetSceneFloorHeightCommand(
    Guid CommandId,
    DateTimeOffset TimestampUtc,
    Guid? ActorId,
    Guid TargetProjectId,
    Guid TargetSceneId,
    Guid FloorId,
    float HeightMeters) : IAppCommand;

public sealed record RemoveSceneFloorCommand(
    Guid CommandId,
    DateTimeOffset TimestampUtc,
    Guid? ActorId,
    Guid TargetProjectId,
    Guid TargetSceneId,
    Guid FloorId) : IAppCommand;

public sealed record ApplyAtmospherePresetCommand(
    Guid CommandId,
    DateTimeOffset TimestampUtc,
    Guid? ActorId,
    Guid TargetProjectId,
    Guid TargetSceneId,
    AtmospherePreset Preset) : IAppCommand;

public sealed record UpdateAtmosphereSettingsCommand(
    Guid CommandId,
    DateTimeOffset TimestampUtc,
    Guid? ActorId,
    Guid TargetProjectId,
    Guid TargetSceneId,
    AtmosphereConfig Atmosphere) : IAppCommand;

public sealed record AddSceneLightCommand(
    Guid CommandId,
    DateTimeOffset TimestampUtc,
    Guid? ActorId,
    Guid TargetProjectId,
    Guid TargetSceneId,
    SceneLight Light) : IAppCommand;

public sealed record UpdateSceneLightCommand(
    Guid CommandId,
    DateTimeOffset TimestampUtc,
    Guid? ActorId,
    Guid TargetProjectId,
    Guid TargetSceneId,
    Guid LightId,
    string Label,
    float PitchDeg,
    float YawDeg,
    LightEmissionConfig Emission) : IAppCommand;

public sealed record MoveSceneLightCommand(
    Guid CommandId,
    DateTimeOffset TimestampUtc,
    Guid? ActorId,
    Guid TargetProjectId,
    Guid TargetSceneId,
    Guid LightId,
    Vec3Value Position) : IAppCommand;

public sealed record SetSceneLightVisibilityCommand(
    Guid CommandId,
    DateTimeOffset TimestampUtc,
    Guid? ActorId,
    Guid TargetProjectId,
    Guid TargetSceneId,
    Guid LightId,
    bool IsVisibleInEditor) : IAppCommand;

public sealed record RemoveSceneLightCommand(
    Guid CommandId,
    DateTimeOffset TimestampUtc,
    Guid? ActorId,
    Guid TargetProjectId,
    Guid TargetSceneId,
    Guid LightId) : IAppCommand;

public sealed record SetSceneObjectLabelCommand(
    Guid CommandId,
    DateTimeOffset TimestampUtc,
    Guid? ActorId,
    Guid TargetProjectId,
    Guid TargetSceneId,
    Guid ObjectId,
    string? Label) : IAppCommand;
