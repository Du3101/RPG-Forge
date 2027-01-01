using RpgForge.Domain.Common;

namespace RpgForge.Domain.Characters;

public sealed record CharacterSummary(
    Guid Id,
    string Name,
    CharacterRole Role,
    string Occupation,
    HexColor SkinHex,
    HexColor HairHex,
    HexColor UpperHex,
    HexColor LowerHex,
    DateTimeOffset UpdatedAtUtc);

public sealed record CharacterDocument
{
    public const int CurrentSchemaVersion = 1;

    public int SchemaVersion { get; }
    public Guid Id { get; }
    public DateTimeOffset CreatedAtUtc { get; }
    public DateTimeOffset UpdatedAtUtc { get; }
    public CharacterPose PreferredPose { get; }
    public CharacterAppearance Appearance { get; }
    public CharacterSheet Sheet { get; }

    private CharacterDocument(
        int schemaVersion,
        Guid id,
        DateTimeOffset createdAtUtc,
        DateTimeOffset updatedAtUtc,
        CharacterPose preferredPose,
        CharacterAppearance appearance,
        CharacterSheet sheet)
    {
        SchemaVersion = schemaVersion;
        Id = id;
        CreatedAtUtc = createdAtUtc;
        UpdatedAtUtc = updatedAtUtc;
        PreferredPose = preferredPose;
        Appearance = appearance;
        Sheet = sheet;
    }

    public static Result<CharacterDocument> Create(
        Guid id,
        DateTimeOffset createdAtUtc,
        DateTimeOffset updatedAtUtc,
        CharacterPose preferredPose,
        CharacterAppearance appearance,
        CharacterSheet sheet,
        int schemaVersion = CurrentSchemaVersion)
    {
        if (schemaVersion != CurrentSchemaVersion)
        {
            return Result<CharacterDocument>.Failure(ErrorCode.UnsupportedSchemaVersion);
        }

        if (id == Guid.Empty)
        {
            return Result<CharacterDocument>.Failure(ErrorCode.CharacterFileCorrupted, "id");
        }

        var createdUtc = createdAtUtc.ToUniversalTime();
        var updatedUtc = updatedAtUtc.ToUniversalTime();
        if (updatedUtc < createdUtc)
        {
            return Result<CharacterDocument>.Failure(ErrorCode.CharacterFileCorrupted, "updatedAtUtc");
        }

        if (!Enum.IsDefined(preferredPose))
        {
            return Result<CharacterDocument>.Failure(ErrorCode.CharacterFileCorrupted, "preferredPose");
        }

        return Result<CharacterDocument>.Success(new CharacterDocument(
            schemaVersion,
            id,
            createdUtc,
            updatedUtc,
            preferredPose,
            appearance,
            sheet));
    }

    public CharacterSummary ToSummary() => new(
        Id,
        Sheet.Name,
        Sheet.Role,
        Sheet.Occupation,
        Appearance.Colors.SkinHex,
        Appearance.Colors.HairHex,
        Appearance.Colors.UpperHex,
        Appearance.Colors.LowerHex,
        UpdatedAtUtc);

    public CharacterDocument WithAppearance(CharacterAppearance appearance) =>
        new(SchemaVersion, Id, CreatedAtUtc, UpdatedAtUtc, PreferredPose, appearance, Sheet);

    public CharacterDocument WithPose(CharacterPose pose) =>
        new(SchemaVersion, Id, CreatedAtUtc, UpdatedAtUtc, pose, Appearance, Sheet);

    public CharacterDocument WithSheet(CharacterSheet sheet) =>
        new(SchemaVersion, Id, CreatedAtUtc, UpdatedAtUtc, PreferredPose, Appearance, sheet);

    public CharacterDocument WithUpdatedTimestamp(DateTimeOffset updatedAtUtc)
    {
        var utc = updatedAtUtc.ToUniversalTime();
        var clamped = utc < CreatedAtUtc ? CreatedAtUtc : utc;
        return new(SchemaVersion, Id, CreatedAtUtc, clamped, PreferredPose, Appearance, Sheet);
    }

    public CharacterDocument WithNewIdentity(Guid newId, DateTimeOffset nowUtc, CharacterSheet updatedSheet, IReadOnlyList<FreeFieldEntry> regeneratedFreeFields)
    {
        var sheetWithFields = updatedSheet.WithFreeFields(regeneratedFreeFields);
        var finalSheet = sheetWithFields.IsSuccess ? sheetWithFields.Value! : updatedSheet;
        return new(CurrentSchemaVersion, newId, nowUtc.ToUniversalTime(), nowUtc.ToUniversalTime(), PreferredPose, Appearance, finalSheet);
    }
}
