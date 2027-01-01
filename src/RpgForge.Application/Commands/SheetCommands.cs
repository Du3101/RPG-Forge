using RpgForge.Domain.Characters;

namespace RpgForge.Application.Commands;

public sealed record UpdateSheetFieldsCommand(
    Guid CommandId,
    DateTimeOffset TimestampUtc,
    Guid? ActorId,
    Guid TargetProjectId,
    Guid TargetCharacterId,
    string? Name = null,
    CharacterRole? Role = null,
    string? Age = null,
    string? Occupation = null,
    string? PhysicalDescription = null,
    string? Personality = null,
    string? Backstory = null,
    string? Equipment = null,
    string? Notes = null) : IAppCommand;

public sealed record AddFreeFieldCommand(
    Guid CommandId,
    DateTimeOffset TimestampUtc,
    Guid? ActorId,
    Guid TargetProjectId,
    Guid TargetCharacterId,
    Guid FieldId,
    string Key,
    string Value) : IAppCommand;

public sealed record UpdateFreeFieldCommand(
    Guid CommandId,
    DateTimeOffset TimestampUtc,
    Guid? ActorId,
    Guid TargetProjectId,
    Guid TargetCharacterId,
    Guid FieldId,
    string Key,
    string Value) : IAppCommand;

public sealed record RemoveFreeFieldCommand(
    Guid CommandId,
    DateTimeOffset TimestampUtc,
    Guid? ActorId,
    Guid TargetProjectId,
    Guid TargetCharacterId,
    Guid FieldId) : IAppCommand;

public sealed record ReorderFreeFieldCommand(
    Guid CommandId,
    DateTimeOffset TimestampUtc,
    Guid? ActorId,
    Guid TargetProjectId,
    Guid TargetCharacterId,
    Guid FieldId,
    int NewIndex) : IAppCommand;
