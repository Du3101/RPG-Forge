using RpgForge.Domain.Common;

namespace RpgForge.Domain.Projects;

public sealed record ProjectDocument
{
    public const int CurrentSchemaVersion = 2;

    public int SchemaVersion { get; }
    public Guid Id { get; }
    public ProjectName Name { get; }
    public DateTimeOffset CreatedAtUtc { get; }
    public DateTimeOffset UpdatedAtUtc { get; }
    public VisualProfile VisualProfile { get; }

    private ProjectDocument(
        int schemaVersion,
        Guid id,
        ProjectName name,
        DateTimeOffset createdAtUtc,
        DateTimeOffset updatedAtUtc,
        VisualProfile visualProfile)
    {
        SchemaVersion = schemaVersion;
        Id = id;
        Name = name;
        CreatedAtUtc = createdAtUtc;
        UpdatedAtUtc = updatedAtUtc;
        VisualProfile = visualProfile;
    }

    public static Result<ProjectDocument> Create(
        Guid id,
        ProjectName name,
        DateTimeOffset createdAtUtc,
        DateTimeOffset updatedAtUtc,
        VisualProfile visualProfile,
        int schemaVersion = CurrentSchemaVersion)
    {
        if (schemaVersion != CurrentSchemaVersion)
        {
            return Result<ProjectDocument>.Failure(ErrorCode.UnsupportedSchemaVersion);
        }

        if (id == Guid.Empty)
        {
            return Result<ProjectDocument>.Failure(ErrorCode.ProjectFileCorrupted, "id");
        }

        if (updatedAtUtc < createdAtUtc)
        {
            return Result<ProjectDocument>.Failure(ErrorCode.ProjectFileCorrupted, "updatedAtUtc");
        }

        if (!Enum.IsDefined(visualProfile))
        {
            return Result<ProjectDocument>.Failure(ErrorCode.ProjectFileCorrupted, "visualProfile");
        }

        return Result<ProjectDocument>.Success(
            new ProjectDocument(
                schemaVersion,
                id,
                name,
                createdAtUtc.ToUniversalTime(),
                updatedAtUtc.ToUniversalTime(),
                visualProfile));
    }

    public ProjectDocument WithVisualProfile(VisualProfile profile) =>
        new(SchemaVersion, Id, Name, CreatedAtUtc, UpdatedAtUtc, profile);

    public ProjectDocument WithUpdatedTimestamp(DateTimeOffset updatedAtUtc)
    {
        var utc = updatedAtUtc.ToUniversalTime();
        var clamped = utc < CreatedAtUtc ? CreatedAtUtc : utc;
        return new(SchemaVersion, Id, Name, CreatedAtUtc, clamped, VisualProfile);
    }
}
