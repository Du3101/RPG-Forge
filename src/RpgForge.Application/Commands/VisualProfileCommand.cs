using RpgForge.Domain.Projects;

namespace RpgForge.Application.Commands;

public sealed record SetVisualProfileCommand(
    Guid CommandId,
    DateTimeOffset TimestampUtc,
    Guid? ActorId,
    Guid TargetProjectId,
    VisualProfile Profile) : IAppCommand;
