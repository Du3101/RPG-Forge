using RpgForge.Domain.Characters;

namespace RpgForge.Application.Commands;

public sealed record SelectSilhouetteCommand(
    Guid CommandId,
    DateTimeOffset TimestampUtc,
    Guid? ActorId,
    Guid TargetProjectId,
    string SilhouetteId) : IAppCommand;

public sealed record EquipGarmentCommand(
    Guid CommandId,
    DateTimeOffset TimestampUtc,
    Guid? ActorId,
    Guid TargetProjectId,
    ModularSlot Slot,
    string AssetId) : IAppCommand;

public sealed record ToggleAccessoryCommand(
    Guid CommandId,
    DateTimeOffset TimestampUtc,
    Guid? ActorId,
    Guid TargetProjectId,
    string AssetId,
    bool IsEquipped) : IAppCommand;
