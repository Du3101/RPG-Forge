using RpgForge.Domain.Common;

namespace RpgForge.Domain.Characters;

public sealed record CharacterExportPackage
{
    public const int CurrentSchemaVersion = 1;
    public const string ExpectedFormat = "rpgforge-character-export";

    public int SchemaVersion { get; }
    public string Format { get; }
    public DateTimeOffset ExportedAtUtc { get; }
    public CharacterDocument Character { get; }

    private CharacterExportPackage(
        int schemaVersion,
        string format,
        DateTimeOffset exportedAtUtc,
        CharacterDocument character)
    {
        SchemaVersion = schemaVersion;
        Format = format;
        ExportedAtUtc = exportedAtUtc;
        Character = character;
    }

    public static Result<CharacterExportPackage> Create(
        CharacterDocument character,
        DateTimeOffset exportedAtUtc,
        int schemaVersion = CurrentSchemaVersion,
        string? format = ExpectedFormat)
    {
        if (schemaVersion != CurrentSchemaVersion ||
            !string.Equals(format, ExpectedFormat, StringComparison.Ordinal))
        {
            return Result<CharacterExportPackage>.Failure(ErrorCode.ImportFileInvalid, "format_or_version");
        }

        return Result<CharacterExportPackage>.Success(new CharacterExportPackage(
            schemaVersion,
            format!,
            exportedAtUtc.ToUniversalTime(),
            character));
    }
}
