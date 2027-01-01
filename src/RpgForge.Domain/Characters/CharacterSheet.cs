using RpgForge.Domain.Common;

namespace RpgForge.Domain.Characters;

public sealed record FreeFieldEntry
{
    public const int MaxKeyLength = 60;
    public const int MaxValueLength = 240;

    public Guid Id { get; }
    public string Key { get; }
    public string Value { get; }

    private FreeFieldEntry(Guid id, string key, string value)
    {
        Id = id;
        Key = key;
        Value = value;
    }

    public static Result<FreeFieldEntry> Create(Guid id, string? rawKey, string? rawValue)
    {
        if (id == Guid.Empty)
        {
            return Result<FreeFieldEntry>.Failure(ErrorCode.CharacterFileCorrupted, "freeField.id");
        }

        if (string.IsNullOrWhiteSpace(rawKey))
        {
            return Result<FreeFieldEntry>.Failure(ErrorCode.FreeFieldKeyEmpty);
        }

        var key = rawKey.Trim();
        if (key.Length > MaxKeyLength)
        {
            return Result<FreeFieldEntry>.Failure(ErrorCode.FreeFieldLimitExceeded, "freeField.key");
        }

        var value = rawValue ?? string.Empty;
        if (value.Length > MaxValueLength)
        {
            return Result<FreeFieldEntry>.Failure(ErrorCode.FreeFieldLimitExceeded, "freeField.value");
        }

        return Result<FreeFieldEntry>.Success(new FreeFieldEntry(id, key, value));
    }

    public Result<FreeFieldEntry> WithUpdated(string? rawKey, string? rawValue) =>
        Create(Id, rawKey, rawValue);
}

public sealed record CharacterSheet
{
    public const int MaxNameLength = 80;
    public const int MaxAgeLength = 40;
    public const int MaxOccupationLength = 80;
    public const int MaxPhysicalDescriptionLength = 1000;
    public const int MaxPersonalityLength = 1000;
    public const int MaxBackstoryLength = 4000;
    public const int MaxEquipmentLength = 2000;
    public const int MaxNotesLength = 4000;
    public const int MaxFreeFieldsCount = 50;

    public string Name { get; }
    public CharacterRole Role { get; }
    public string Age { get; }
    public string Occupation { get; }
    public string PhysicalDescription { get; }
    public string Personality { get; }
    public string Backstory { get; }
    public string Equipment { get; }
    public string Notes { get; }
    public IReadOnlyList<FreeFieldEntry> FreeFields { get; }

    public bool Equals(CharacterSheet? other)
    {
        if (ReferenceEquals(this, other)) return true;
        if (other is null) return false;

        return string.Equals(Name, other.Name, StringComparison.Ordinal) &&
               Role == other.Role &&
               string.Equals(Age, other.Age, StringComparison.Ordinal) &&
               string.Equals(Occupation, other.Occupation, StringComparison.Ordinal) &&
               string.Equals(PhysicalDescription, other.PhysicalDescription, StringComparison.Ordinal) &&
               string.Equals(Personality, other.Personality, StringComparison.Ordinal) &&
               string.Equals(Backstory, other.Backstory, StringComparison.Ordinal) &&
               string.Equals(Equipment, other.Equipment, StringComparison.Ordinal) &&
               string.Equals(Notes, other.Notes, StringComparison.Ordinal) &&
               FreeFields.SequenceEqual(other.FreeFields);
    }

    public override int GetHashCode()
    {
        var hash = new HashCode();
        hash.Add(Name, StringComparer.Ordinal);
        hash.Add(Role);
        hash.Add(Age, StringComparer.Ordinal);
        hash.Add(Occupation, StringComparer.Ordinal);
        hash.Add(PhysicalDescription, StringComparer.Ordinal);
        hash.Add(Personality, StringComparer.Ordinal);
        hash.Add(Backstory, StringComparer.Ordinal);
        hash.Add(Equipment, StringComparer.Ordinal);
        hash.Add(Notes, StringComparer.Ordinal);
        foreach (var field in FreeFields)
        {
            hash.Add(field);
        }

        return hash.ToHashCode();
    }

    private CharacterSheet(
        string name,
        CharacterRole role,
        string age,
        string occupation,
        string physicalDescription,
        string personality,
        string backstory,
        string equipment,
        string notes,
        IReadOnlyList<FreeFieldEntry> freeFields)
    {
        Name = name;
        Role = role;
        Age = age;
        Occupation = occupation;
        PhysicalDescription = physicalDescription;
        Personality = personality;
        Backstory = backstory;
        Equipment = equipment;
        Notes = notes;
        FreeFields = freeFields;
    }

    public static Result<CharacterSheet> Create(
        string? rawName,
        CharacterRole role,
        string? age = "",
        string? occupation = "",
        string? physicalDescription = "",
        string? personality = "",
        string? backstory = "",
        string? equipment = "",
        string? notes = "",
        IEnumerable<FreeFieldEntry>? freeFields = null)
    {
        if (string.IsNullOrWhiteSpace(rawName))
        {
            return Result<CharacterSheet>.Failure(ErrorCode.CharacterNameEmpty);
        }

        var name = rawName.Trim();
        if (name.Length > MaxNameLength)
        {
            return Result<CharacterSheet>.Failure(ErrorCode.CharacterNameTooLong);
        }

        if (!Enum.IsDefined(role))
        {
            return Result<CharacterSheet>.Failure(ErrorCode.CharacterFileCorrupted, "sheet.role");
        }

        var ageText = age ?? string.Empty;
        var occupationText = occupation ?? string.Empty;
        var physicalText = physicalDescription ?? string.Empty;
        var personalityText = personality ?? string.Empty;
        var backstoryText = backstory ?? string.Empty;
        var equipmentText = equipment ?? string.Empty;
        var notesText = notes ?? string.Empty;

        if (ageText.Length > MaxAgeLength ||
            occupationText.Length > MaxOccupationLength ||
            physicalText.Length > MaxPhysicalDescriptionLength ||
            personalityText.Length > MaxPersonalityLength ||
            backstoryText.Length > MaxBackstoryLength ||
            equipmentText.Length > MaxEquipmentLength ||
            notesText.Length > MaxNotesLength)
        {
            return Result<CharacterSheet>.Failure(ErrorCode.CharacterFileCorrupted, "sheet.field_length");
        }

        var fields = freeFields?.ToArray() ?? Array.Empty<FreeFieldEntry>();
        if (fields.Length > MaxFreeFieldsCount)
        {
            return Result<CharacterSheet>.Failure(ErrorCode.FreeFieldLimitExceeded, "sheet.freeFields");
        }

        return Result<CharacterSheet>.Success(new CharacterSheet(
            name,
            role,
            ageText,
            occupationText,
            physicalText,
            personalityText,
            backstoryText,
            equipmentText,
            notesText,
            fields));
    }

    public Result<CharacterSheet> WithFixedFields(
        string? name,
        CharacterRole role,
        string? age,
        string? occupation,
        string? physicalDescription,
        string? personality,
        string? backstory,
        string? equipment,
        string? notes) =>
        Create(name, role, age, occupation, physicalDescription, personality, backstory, equipment, notes, FreeFields);

    public Result<CharacterSheet> WithFreeFields(IEnumerable<FreeFieldEntry> freeFields) =>
        Create(Name, Role, Age, Occupation, PhysicalDescription, Personality, Backstory, Equipment, Notes, freeFields);
}
