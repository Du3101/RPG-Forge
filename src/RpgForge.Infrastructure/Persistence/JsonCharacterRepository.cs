using System.Text.Json;
using System.Text.Json.Serialization;
using RpgForge.Application.Abstractions;
using RpgForge.Domain.Characters;
using RpgForge.Domain.Common;

namespace RpgForge.Infrastructure.Persistence;

public sealed class JsonCharacterRepository : ICharacterRepository
{
    public const string CharactersFolderName = "characters";

    internal static readonly JsonSerializerOptions SerializerOptions = new()
    {
        WriteIndented = true,
        PropertyNamingPolicy = JsonNamingPolicy.CamelCase,
        ReadCommentHandling = JsonCommentHandling.Disallow,
        AllowTrailingCommas = false,
        Converters = { new JsonStringEnumConverter() }
    };

    public Task<Result<CharacterListResult>> ListAsync(string projectDirectory, CancellationToken cancellationToken = default)
    {
        cancellationToken.ThrowIfCancellationRequested();

        if (string.IsNullOrWhiteSpace(projectDirectory))
        {
            return Task.FromResult(Result<CharacterListResult>.Failure(ErrorCode.ProjectDirectoryInvalid));
        }

        var charsDir = Path.Combine(Path.GetFullPath(projectDirectory), CharactersFolderName);
        if (!Directory.Exists(charsDir))
        {
            return Task.FromResult(Result<CharacterListResult>.Success(
                new CharacterListResult(Array.Empty<CharacterDocument>(), Array.Empty<AppWarning>())));
        }

        var loaded = new List<CharacterDocument>();
        var corruptedCount = 0;

        foreach (var file in Directory.EnumerateFiles(charsDir, "*.json", SearchOption.TopDirectoryOnly))
        {
            cancellationToken.ThrowIfCancellationRequested();
            try
            {
                var json = File.ReadAllText(file, AtomicFileWriter.Utf8NoBom);
                var parsed = DeserializeCharacter(json);
                if (!parsed.IsSuccess)
                {
                    corruptedCount++;
                    continue;
                }

                loaded.Add(parsed.Value!);
            }
            catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
            {
                corruptedCount++;
            }
        }

        var warnings = new List<AppWarning>();
        if (corruptedCount > 0)
        {
            warnings.Add(new AppWarning(
                WarningCode.SomeCharactersCorrupted,
                new Dictionary<string, string> { ["count"] = corruptedCount.ToString() }));
        }

        return Task.FromResult(Result<CharacterListResult>.Success(new CharacterListResult(loaded, warnings)));
    }

    public Task<Result<CharacterDocument>> LoadAsync(string projectDirectory, Guid characterId, CancellationToken cancellationToken = default)
    {
        cancellationToken.ThrowIfCancellationRequested();

        if (string.IsNullOrWhiteSpace(projectDirectory))
        {
            return Task.FromResult(Result<CharacterDocument>.Failure(ErrorCode.ProjectDirectoryInvalid));
        }

        if (characterId == Guid.Empty)
        {
            return Task.FromResult(Result<CharacterDocument>.Failure(ErrorCode.CharacterNotFound));
        }

        var path = GetCharacterFilePath(projectDirectory, characterId);
        if (!File.Exists(path))
        {
            return Task.FromResult(Result<CharacterDocument>.Failure(ErrorCode.CharacterNotFound));
        }

        try
        {
            var json = File.ReadAllText(path, AtomicFileWriter.Utf8NoBom);
            return Task.FromResult(DeserializeCharacter(json));
        }
        catch (UnauthorizedAccessException)
        {
            return Task.FromResult(Result<CharacterDocument>.Failure(ErrorCode.SaveFailedPermission));
        }
        catch (IOException)
        {
            return Task.FromResult(Result<CharacterDocument>.Failure(ErrorCode.CharacterFileCorrupted));
        }
    }

    public Task<Result> SaveAsync(string projectDirectory, CharacterDocument document, CancellationToken cancellationToken = default)
    {
        cancellationToken.ThrowIfCancellationRequested();

        if (string.IsNullOrWhiteSpace(projectDirectory))
        {
            return Task.FromResult(Result.Failure(ErrorCode.ProjectDirectoryInvalid));
        }

        try
        {
            var path = GetCharacterFilePath(projectDirectory, document.Id);
            var json = SerializeCharacter(document);
            return Task.FromResult(AtomicFileWriter.WriteTextAtomically(path, json, createBackup: true));
        }
        catch (UnauthorizedAccessException)
        {
            return Task.FromResult(Result.Failure(ErrorCode.SaveFailedPermission));
        }
        catch (IOException)
        {
            return Task.FromResult(Result.Failure(ErrorCode.SaveFailedIo));
        }
    }

    public Task<Result> DeleteAsync(string projectDirectory, Guid characterId, CancellationToken cancellationToken = default)
    {
        cancellationToken.ThrowIfCancellationRequested();

        if (string.IsNullOrWhiteSpace(projectDirectory))
        {
            return Task.FromResult(Result.Failure(ErrorCode.ProjectDirectoryInvalid));
        }

        if (characterId == Guid.Empty)
        {
            return Task.FromResult(Result.Failure(ErrorCode.CharacterNotFound));
        }

        try
        {
            var path = GetCharacterFilePath(projectDirectory, characterId);
            if (!File.Exists(path))
            {
                return Task.FromResult(Result.Failure(ErrorCode.CharacterNotFound));
            }

            if (File.GetAttributes(path).HasFlag(FileAttributes.ReadOnly))
            {
                return Task.FromResult(Result.Failure(ErrorCode.SaveFailedPermission));
            }

            File.Delete(path);
            var bakPath = $"{path}.bak";
            if (File.Exists(bakPath))
            {
                try
                {
                    var attrs = File.GetAttributes(bakPath);
                    if (attrs.HasFlag(FileAttributes.ReadOnly))
                    {
                        File.SetAttributes(bakPath, attrs & ~FileAttributes.ReadOnly);
                    }

                    File.Delete(bakPath);
                }
                catch
                {
                    // Best-effort backup cleanup.
                }
            }

            return Task.FromResult(Result.Success());
        }
        catch (UnauthorizedAccessException)
        {
            return Task.FromResult(Result.Failure(ErrorCode.SaveFailedPermission));
        }
        catch (IOException)
        {
            return Task.FromResult(Result.Failure(ErrorCode.SaveFailedIo));
        }
    }

    internal static string GetCharacterFilePath(string projectDirectory, Guid characterId) =>
        Path.Combine(Path.GetFullPath(projectDirectory), CharactersFolderName, $"{characterId:D}.json");

    internal static string SerializeCharacter(CharacterDocument doc) =>
        JsonSerializer.Serialize(ToDto(doc), SerializerOptions);

    internal static CharacterDto ToDto(CharacterDocument doc) => new()
    {
        SchemaVersion = doc.SchemaVersion,
        Id = doc.Id,
        CreatedAtUtc = doc.CreatedAtUtc.ToUniversalTime(),
        UpdatedAtUtc = doc.UpdatedAtUtc.ToUniversalTime(),
        PreferredPose = doc.PreferredPose.ToString(),
        Appearance = new AppearanceDto
        {
            SilhouetteId = doc.Appearance.SilhouetteId,
            HeightScale = doc.Appearance.HeightScale,
            Face = new FaceDto
            {
                HeadId = doc.Appearance.Face.HeadId,
                EyesId = doc.Appearance.Face.EyesId,
                EyebrowsId = doc.Appearance.Face.EyebrowsId,
                MouthId = doc.Appearance.Face.MouthId,
                DetailId = doc.Appearance.Face.DetailId
            },
            UpperPartId = doc.Appearance.UpperPartId,
            LowerPartId = doc.Appearance.LowerPartId,
            HandsPartId = doc.Appearance.HandsPartId,
            FeetPartId = doc.Appearance.FeetPartId,
            ActiveAccessoryIds = doc.Appearance.ActiveAccessoryIds.ToList(),
            Colors = new ColorPaletteDto
            {
                SkinHex = doc.Appearance.Colors.SkinHex.Value,
                EyesHex = doc.Appearance.Colors.EyesHex.Value,
                HairHex = doc.Appearance.Colors.HairHex.Value,
                UpperHex = doc.Appearance.Colors.UpperHex.Value,
                LowerHex = doc.Appearance.Colors.LowerHex.Value,
                HandsHex = doc.Appearance.Colors.HandsHex.Value,
                FeetHex = doc.Appearance.Colors.FeetHex.Value,
                AccessoryHex = doc.Appearance.Colors.AccessoryHex.Value
            }
        },
        Sheet = new SheetDto
        {
            Name = doc.Sheet.Name,
            Role = doc.Sheet.Role.ToString(),
            Age = doc.Sheet.Age,
            Occupation = doc.Sheet.Occupation,
            PhysicalDescription = doc.Sheet.PhysicalDescription,
            Personality = doc.Sheet.Personality,
            Backstory = doc.Sheet.Backstory,
            Equipment = doc.Sheet.Equipment,
            Notes = doc.Sheet.Notes,
            FreeFields = doc.Sheet.FreeFields
                .Select(f => new FreeFieldDto { Id = f.Id, Key = f.Key, Value = f.Value })
                .ToList()
        }
    };

    internal static Result<CharacterDocument> DeserializeCharacter(string json)
    {
        try
        {
            using var doc = JsonDocument.Parse(json, new JsonDocumentOptions { CommentHandling = JsonCommentHandling.Disallow });
            if (doc.RootElement.ValueKind != JsonValueKind.Object)
            {
                return Result<CharacterDocument>.Failure(ErrorCode.CharacterFileCorrupted);
            }

            if (!HasAllowedPropertiesOnly(doc.RootElement, RootAllowed))
            {
                return Result<CharacterDocument>.Failure(ErrorCode.CharacterFileCorrupted, "unexpected_property");
            }

            return FromElement(doc.RootElement);
        }
        catch (JsonException)
        {
            return Result<CharacterDocument>.Failure(ErrorCode.CharacterFileCorrupted);
        }
    }

    internal static Result<CharacterDocument> FromElement(JsonElement root)
    {
        if (root.ValueKind != JsonValueKind.Object || !HasAllowedPropertiesOnly(root, RootAllowed))
        {
            return Result<CharacterDocument>.Failure(ErrorCode.CharacterFileCorrupted);
        }

        if (!root.TryGetProperty("schemaVersion", out var verProp) ||
            verProp.ValueKind != JsonValueKind.Number ||
            !verProp.TryGetInt32(out var version) ||
            version != CharacterDocument.CurrentSchemaVersion)
        {
            return Result<CharacterDocument>.Failure(ErrorCode.CharacterFileCorrupted, "schemaVersion");
        }

        CharacterDto? dto;
        try
        {
            dto = root.Deserialize<CharacterDto>(SerializerOptions);
        }
        catch (JsonException)
        {
            return Result<CharacterDocument>.Failure(ErrorCode.CharacterFileCorrupted);
        }

        if (dto is null || dto.Id is null || dto.Id == Guid.Empty ||
            dto.CreatedAtUtc is null || dto.UpdatedAtUtc is null ||
            string.IsNullOrWhiteSpace(dto.PreferredPose) ||
            dto.Appearance is null || dto.Appearance.Face is null || dto.Appearance.Colors is null ||
            dto.Appearance.ActiveAccessoryIds is null || dto.Appearance.HeightScale is null ||
            dto.Sheet is null || string.IsNullOrWhiteSpace(dto.Sheet.Role) || dto.Sheet.FreeFields is null)
        {
            return Result<CharacterDocument>.Failure(ErrorCode.CharacterFileCorrupted, "missing_fields");
        }

        if (!Enum.TryParse<CharacterPose>(dto.PreferredPose, ignoreCase: false, out var pose))
        {
            return Result<CharacterDocument>.Failure(ErrorCode.CharacterFileCorrupted, "preferredPose");
        }

        if (!Enum.TryParse<CharacterRole>(dto.Sheet.Role, ignoreCase: false, out var role))
        {
            return Result<CharacterDocument>.Failure(ErrorCode.CharacterFileCorrupted, "sheet.role");
        }

        var faceRes = FaceConfig.Create(
            dto.Appearance.Face.HeadId,
            dto.Appearance.Face.EyesId,
            dto.Appearance.Face.EyebrowsId,
            dto.Appearance.Face.MouthId,
            dto.Appearance.Face.DetailId);
        if (!faceRes.IsSuccess) return Result<CharacterDocument>.Failure(ErrorCode.CharacterFileCorrupted, "face");

        var colorRes = CharacterColorPalette.Create(
            dto.Appearance.Colors.SkinHex,
            dto.Appearance.Colors.EyesHex,
            dto.Appearance.Colors.HairHex,
            dto.Appearance.Colors.UpperHex,
            dto.Appearance.Colors.LowerHex,
            dto.Appearance.Colors.HandsHex,
            dto.Appearance.Colors.FeetHex,
            dto.Appearance.Colors.AccessoryHex);
        if (!colorRes.IsSuccess) return Result<CharacterDocument>.Failure(ErrorCode.CharacterFileCorrupted, "colors");

        var appRes = CharacterAppearance.Create(
            dto.Appearance.SilhouetteId,
            dto.Appearance.HeightScale.Value,
            faceRes.Value!,
            dto.Appearance.UpperPartId,
            dto.Appearance.LowerPartId,
            dto.Appearance.HandsPartId,
            dto.Appearance.FeetPartId,
            dto.Appearance.ActiveAccessoryIds,
            colorRes.Value!);
        if (!appRes.IsSuccess) return Result<CharacterDocument>.Failure(ErrorCode.CharacterFileCorrupted, "appearance");

        var freeFields = new List<FreeFieldEntry>(dto.Sheet.FreeFields.Count);
        foreach (var rawField in dto.Sheet.FreeFields)
        {
            if (rawField is null || rawField.Id is null)
            {
                return Result<CharacterDocument>.Failure(ErrorCode.CharacterFileCorrupted, "freeField");
            }

            var fRes = FreeFieldEntry.Create(rawField.Id.Value, rawField.Key, rawField.Value);
            if (!fRes.IsSuccess)
            {
                return Result<CharacterDocument>.Failure(ErrorCode.CharacterFileCorrupted, "freeField");
            }

            freeFields.Add(fRes.Value!);
        }

        var sheetRes = CharacterSheet.Create(
            dto.Sheet.Name,
            role,
            dto.Sheet.Age,
            dto.Sheet.Occupation,
            dto.Sheet.PhysicalDescription,
            dto.Sheet.Personality,
            dto.Sheet.Backstory,
            dto.Sheet.Equipment,
            dto.Sheet.Notes,
            freeFields);
        if (!sheetRes.IsSuccess) return Result<CharacterDocument>.Failure(ErrorCode.CharacterFileCorrupted, "sheet");

        return CharacterDocument.Create(
            dto.Id.Value,
            dto.CreatedAtUtc.Value,
            dto.UpdatedAtUtc.Value,
            pose,
            appRes.Value!,
            sheetRes.Value!,
            dto.SchemaVersion);
    }

    internal static bool HasAllowedPropertiesOnly(JsonElement obj, HashSet<string> allowed)
    {
        foreach (var prop in obj.EnumerateObject())
        {
            if (!allowed.Contains(prop.Name))
            {
                return false;
            }
        }

        return true;
    }

    private static readonly HashSet<string> RootAllowed = new(StringComparer.Ordinal)
    {
        "schemaVersion", "id", "createdAtUtc", "updatedAtUtc", "preferredPose", "appearance", "sheet"
    };

    internal sealed class CharacterDto
    {
        public int SchemaVersion { get; set; }
        public Guid? Id { get; set; }
        public DateTimeOffset? CreatedAtUtc { get; set; }
        public DateTimeOffset? UpdatedAtUtc { get; set; }
        public string? PreferredPose { get; set; }
        public AppearanceDto? Appearance { get; set; }
        public SheetDto? Sheet { get; set; }
    }

    internal sealed class AppearanceDto
    {
        public string? SilhouetteId { get; set; }
        public float? HeightScale { get; set; }
        public FaceDto? Face { get; set; }
        public string? UpperPartId { get; set; }
        public string? LowerPartId { get; set; }
        public string? HandsPartId { get; set; }
        public string? FeetPartId { get; set; }
        public List<string>? ActiveAccessoryIds { get; set; }
        public ColorPaletteDto? Colors { get; set; }
    }

    internal sealed class FaceDto
    {
        public string? HeadId { get; set; }
        public string? EyesId { get; set; }
        public string? EyebrowsId { get; set; }
        public string? MouthId { get; set; }
        public string? DetailId { get; set; }
    }

    internal sealed class ColorPaletteDto
    {
        public string? SkinHex { get; set; }
        public string? EyesHex { get; set; }
        public string? HairHex { get; set; }
        public string? UpperHex { get; set; }
        public string? LowerHex { get; set; }
        public string? HandsHex { get; set; }
        public string? FeetHex { get; set; }
        public string? AccessoryHex { get; set; }
    }

    internal sealed class SheetDto
    {
        public string? Name { get; set; }
        public string? Role { get; set; }
        public string? Age { get; set; }
        public string? Occupation { get; set; }
        public string? PhysicalDescription { get; set; }
        public string? Personality { get; set; }
        public string? Backstory { get; set; }
        public string? Equipment { get; set; }
        public string? Notes { get; set; }
        public List<FreeFieldDto>? FreeFields { get; set; }
    }

    internal sealed class FreeFieldDto
    {
        public Guid? Id { get; set; }
        public string? Key { get; set; }
        public string? Value { get; set; }
    }
}
