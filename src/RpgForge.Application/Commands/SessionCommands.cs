using RpgForge.Domain.Characters;
using RpgForge.Domain.Scenes;
using RpgForge.Domain.Sessions;

namespace RpgForge.Application.Commands;

public sealed record RenameSessionCommand(
    Guid CommandId,
    DateTimeOffset TimestampUtc,
    Guid? ActorId,
    Guid TargetProjectId,
    string NewName) : IAppCommand;

public sealed record AddTokenCommand(
    Guid CommandId,
    DateTimeOffset TimestampUtc,
    Guid? ActorId,
    Guid TargetProjectId,
    SessionToken Token) : IAppCommand;

public sealed record MoveTokenCommand(
    Guid CommandId,
    DateTimeOffset TimestampUtc,
    Guid? ActorId,
    Guid TargetProjectId,
    Guid TokenId,
    Vec3Value Position) : IAppCommand;

public sealed record RotateTokenCommand(
    Guid CommandId,
    DateTimeOffset TimestampUtc,
    Guid? ActorId,
    Guid TargetProjectId,
    Guid TokenId,
    float RotationYDeg) : IAppCommand;

public sealed record UpdateTokenDetailsCommand(
    Guid CommandId,
    DateTimeOffset TimestampUtc,
    Guid? ActorId,
    Guid TargetProjectId,
    Guid TokenId,
    string DisplayName,
    float Scale,
    HexColor? TintColorHex,
    string Notes) : IAppCommand;

public sealed record SetTokenPoseCommand(
    Guid CommandId,
    DateTimeOffset TimestampUtc,
    Guid? ActorId,
    Guid TargetProjectId,
    Guid TokenId,
    CharacterPose Pose) : IAppCommand;

public sealed record SetTokenFloorCommand(
    Guid CommandId,
    DateTimeOffset TimestampUtc,
    Guid? ActorId,
    Guid TargetProjectId,
    Guid TokenId,
    Guid FloorId,
    Vec3Value Position) : IAppCommand;

public sealed record DuplicateTokenCommand(
    Guid CommandId,
    DateTimeOffset TimestampUtc,
    Guid? ActorId,
    Guid TargetProjectId,
    Guid SourceTokenId,
    Guid NewTokenId,
    string CopyWord,
    IReadOnlyList<Guid>? NewBarIds = null) : IAppCommand;

public sealed record SetTokenVisibilityCommand(
    Guid CommandId,
    DateTimeOffset TimestampUtc,
    Guid? ActorId,
    Guid TargetProjectId,
    Guid TokenId,
    bool IsVisible) : IAppCommand;

public sealed record RemoveTokenCommand(
    Guid CommandId,
    DateTimeOffset TimestampUtc,
    Guid? ActorId,
    Guid TargetProjectId,
    Guid TokenId) : IAppCommand;

public sealed record UpdateTokenTrackersCommand(
    Guid CommandId,
    DateTimeOffset TimestampUtc,
    Guid? ActorId,
    Guid TargetProjectId,
    Guid TokenId,
    IReadOnlyList<TokenTrackerBar> TrackerBars) : IAppCommand;

public sealed record UpdateTokenConditionsCommand(
    Guid CommandId,
    DateTimeOffset TimestampUtc,
    Guid? ActorId,
    Guid TargetProjectId,
    Guid TokenId,
    IReadOnlyList<string> Conditions) : IAppCommand;

public sealed record ToggleInteractiveObjectCommand(
    Guid CommandId,
    DateTimeOffset TimestampUtc,
    Guid? ActorId,
    Guid TargetProjectId,
    Guid TargetId,
    bool IsLight,
    bool NewState) : IAppCommand;

public sealed record SetSceneElementSessionVisibilityCommand(
    Guid CommandId,
    DateTimeOffset TimestampUtc,
    Guid? ActorId,
    Guid TargetProjectId,
    Guid? TargetId,
    bool IsGroup,
    bool IsVisible,
    bool RestoreAll = false) : IAppCommand;

public sealed record UpdateSessionAtmosphereCommand(
    Guid CommandId,
    DateTimeOffset TimestampUtc,
    Guid? ActorId,
    Guid TargetProjectId,
    AtmosphereConfig? AtmosphereOverride) : IAppCommand;

public sealed record SwitchSessionSceneCommand(
    Guid CommandId,
    DateTimeOffset TimestampUtc,
    Guid? ActorId,
    Guid TargetProjectId,
    Guid NewSceneId,
    string NewSceneName,
    SceneSwitchTokenPolicy TokenPolicy) : IAppCommand;

public sealed record UpdateTacticalGridCommand(
    Guid CommandId,
    DateTimeOffset TimestampUtc,
    Guid? ActorId,
    Guid TargetProjectId,
    TacticalGridConfig Grid,
    TokenHudDensityMode? HudDensityMode = null) : IAppCommand;

public sealed record AddInitiativeEntryCommand(
    Guid CommandId,
    DateTimeOffset TimestampUtc,
    Guid? ActorId,
    Guid TargetProjectId,
    InitiativeEntry Entry) : IAppCommand;

public sealed record UpdateInitiativeEntryCommand(
    Guid CommandId,
    DateTimeOffset TimestampUtc,
    Guid? ActorId,
    Guid TargetProjectId,
    Guid EntryId,
    string DisplayName,
    int? NumericValue,
    string? OrderLabel) : IAppCommand;

public sealed record RemoveInitiativeEntryCommand(
    Guid CommandId,
    DateTimeOffset TimestampUtc,
    Guid? ActorId,
    Guid TargetProjectId,
    Guid EntryId) : IAppCommand;

public sealed record ReorderInitiativeCommand(
    Guid CommandId,
    DateTimeOffset TimestampUtc,
    Guid? ActorId,
    Guid TargetProjectId,
    InitiativeMutationKind Kind,
    Guid? EntryId = null) : IAppCommand;

public sealed record AdvanceInitiativeTurnCommand(
    Guid CommandId,
    DateTimeOffset TimestampUtc,
    Guid? ActorId,
    Guid TargetProjectId,
    TurnAdvanceDirection Direction) : IAppCommand;

public sealed record ResetInitiativeCommand(
    Guid CommandId,
    DateTimeOffset TimestampUtc,
    Guid? ActorId,
    Guid TargetProjectId) : IAppCommand;

public sealed record RollDiceCommand(
    Guid CommandId,
    DateTimeOffset TimestampUtc,
    Guid? ActorId,
    Guid TargetProjectId,
    string RawExpression) : IAppCommand;

public sealed record ClearDiceHistoryCommand(
    Guid CommandId,
    DateTimeOffset TimestampUtc,
    Guid? ActorId,
    Guid TargetProjectId) : IAppCommand;
