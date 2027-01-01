using RpgForge.Application.Abstractions;

namespace RpgForge.Infrastructure.System;

public sealed class GuidGenerator : IIdGenerator
{
    public Guid NewId() => Guid.NewGuid();
}
