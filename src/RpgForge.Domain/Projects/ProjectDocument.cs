using RpgForge.Domain.Characters;
using RpgForge.Domain.Common;

namespace RpgForge.Domain.Projects;

public sealed record ProjectDocument
{
    public const int CurrentSchemaVersion = 1;

    public int SchemaVersion { get; }
    public Guid Id { get; }
    public ProjectName Name { get; }
    public DateTimeOffset CreatedAtUtc { get; }
    public DateTimeOffset UpdatedAtUtc { get; }
    public VisualProfile VisualProfile { get; }
    public ModularCharacterConfig ProofCharacter { get; }

    public bool Equals(ProjectDocument? other)
    {
        if (ReferenceEquals(this, other)) return true;
        if (other is null) return false;

        return SchemaVersion == other.SchemaVersion &&
               Id == other.Id &&
               Name == other.Name &&
               CreatedAtUtc == other.CreatedAtUtc &&
               UpdatedAtUtc == other.UpdatedAtUtc &&
               VisualProfile == other.VisualProfile &&
               ProofCharacter == other.ProofCharacter;
    }

    public override int GetHashCode() =>
        HashCode.Combine(SchemaVersion, Id, Name, CreatedAtUtc, UpdatedAtUtc, VisualProfile, ProofCharacter);

    private ProjectDocument(
        int schemaVersion,
        Guid id,
        ProjectName name,
        DateTimeOffset createdAtUtc,
        DateTimeOffset updatedAtUtc,
        VisualProfile visualProfile,
        ModularCharacterConfig proofCharacter)
    {
        SchemaVersion = schemaVersion;
        Id = id;
        Name = name;
        CreatedAtUtc = createdAtUtc;
        UpdatedAtUtc = updatedAtUtc;
        VisualProfile = visualProfile;
        ProofCharacter = proofCharacter;
    }

    public static Result<ProjectDocument> Create(
        Guid id,
        ProjectName name,
        DateTimeOffset createdAtUtc,
        DateTimeOffset updatedAtUtc,
        VisualProfile visualProfile,
        ModularCharacterConfig proofCharacter,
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
                visualProfile,
                proofCharacter));
    }

    public ProjectDocument WithVisualProfile(VisualProfile profile) =>
        new(SchemaVersion, Id, Name, CreatedAtUtc, UpdatedAtUtc, profile, ProofCharacter);

    public ProjectDocument WithProofCharacter(ModularCharacterConfig character) =>
        new(SchemaVersion, Id, Name, CreatedAtUtc, UpdatedAtUtc, VisualProfile, character);

    public ProjectDocument WithUpdatedTimestamp(DateTimeOffset updatedAtUtc)
    {
        var utc = updatedAtUtc.ToUniversalTime();
        var clamped = utc < CreatedAtUtc ? CreatedAtUtc : utc;
        return new(SchemaVersion, Id, Name, CreatedAtUtc, clamped, VisualProfile, ProofCharacter);
    }
}
