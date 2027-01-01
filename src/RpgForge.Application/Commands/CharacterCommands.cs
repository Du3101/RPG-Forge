using RpgForge.Domain.Characters;

namespace RpgForge.Application.Commands;

public sealed record SelectSilhouetteCommand(
    Guid CommandId,
    DateTimeOffset TimestampUtc,
    Guid? ActorId,
    Guid TargetProjectId,
    Guid TargetCharacterId,
    string SilhouetteId) : IAppCommand;

public sealed record SetHeightScaleCommand(
    Guid CommandId,
    DateTimeOffset TimestampUtc,
    Guid? ActorId,
    Guid TargetProjectId,
    Guid TargetCharacterId,
    float HeightScale) : IAppCommand;

public sealed record UpdateFaceCommand(
    Guid CommandId,
    DateTimeOffset TimestampUtc,
    Guid? ActorId,
    Guid TargetProjectId,
    Guid TargetCharacterId,
    string HeadId,
    string EyesId,
    string EyebrowsId,
    string MouthId,
    string? DetailId) : IAppCommand;

public sealed record EquipGarmentCommand(
    Guid CommandId,
    DateTimeOffset TimestampUtc,
    Guid? ActorId,
    Guid TargetProjectId,
    Guid TargetCharacterId,
    ModularSlot Slot,
    string AssetId) : IAppCommand;

public sealed record ToggleAccessoryCommand(
    Guid CommandId,
    DateTimeOffset TimestampUtc,
    Guid? ActorId,
    Guid TargetProjectId,
    Guid TargetCharacterId,
    string AssetId,
    bool IsEquipped) : IAppCommand;

public sealed record SetColorPaletteCommand(
    Guid CommandId,
    DateTimeOffset TimestampUtc,
    Guid? ActorId,
    Guid TargetProjectId,
    Guid TargetCharacterId,
    string? SkinHex = null,
    string? EyesHex = null,
    string? HairHex = null,
    string? UpperHex = null,
    string? LowerHex = null,
    string? HandsHex = null,
    string? FeetHex = null,
    string? AccessoryHex = null) : IAppCommand;

public sealed record ApplyAppearancePresetCommand(
    Guid CommandId,
    DateTimeOffset TimestampUtc,
    Guid? ActorId,
    Guid TargetProjectId,
    Guid TargetCharacterId,
    string PresetId) : IAppCommand;

public sealed record SetCharacterPoseCommand(
    Guid CommandId,
    DateTimeOffset TimestampUtc,
    Guid? ActorId,
    Guid TargetProjectId,
    Guid TargetCharacterId,
    CharacterPose Pose) : IAppCommand;
