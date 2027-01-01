using System.Text.Json;
using RpgForge.Application.Abstractions;
using RpgForge.Application.Services;
using RpgForge.Domain.Characters;
using RpgForge.Domain.Common;

namespace RpgForge.Infrastructure.Persistence;

public sealed class JsonCharacterTransferService : ICharacterTransferService
{
    public const long MaxImportFileSizeBytes = 512 * 1024; // 512 KB defensive cap

    private static readonly HashSet<string> PackageAllowed = new(StringComparer.Ordinal)
    {
        "schemaVersion", "format", "exportedAtUtc", "character"
    };

    private readonly ICharacterRepository _characterRepository;
    private readonly IAssetCatalog _catalog;
    private readonly IClock _clock;
    private readonly IIdGenerator _idGenerator;

    public JsonCharacterTransferService(
        ICharacterRepository characterRepository,
        IAssetCatalog catalog,
        IClock clock,
        IIdGenerator idGenerator)
    {
        _characterRepository = characterRepository;
        _catalog = catalog;
        _clock = clock;
        _idGenerator = idGenerator;
    }

    public Task<Result> ExportAsync(CharacterDocument document, string targetFilePath, CancellationToken cancellationToken = default)
    {
        cancellationToken.ThrowIfCancellationRequested();

        if (string.IsNullOrWhiteSpace(targetFilePath))
        {
            return Task.FromResult(Result.Failure(ErrorCode.ExportFailedIo));
        }

        try
        {
            var package = CharacterExportPackage.Create(document, _clock.UtcNow);
            if (!package.IsSuccess)
            {
                return Task.FromResult(Result.Failure(ErrorCode.ExportFailedIo));
            }

            var dto = new ExportPackageDto
            {
                SchemaVersion = package.Value!.SchemaVersion,
                Format = package.Value.Format,
                ExportedAtUtc = package.Value.ExportedAtUtc,
                Character = JsonCharacterRepository.ToDto(package.Value.Character)
            };

            var json = JsonSerializer.Serialize(dto, JsonCharacterRepository.SerializerOptions);
            var writeRes = AtomicFileWriter.WriteTextAtomically(targetFilePath, json, createBackup: false);
            return Task.FromResult(writeRes.IsSuccess
                ? Result.Success()
                : Result.Failure(ErrorCode.ExportFailedIo, writeRes.Error?.ContextKey));
        }
        catch (Exception ex) when (ex is UnauthorizedAccessException or IOException or ArgumentException)
        {
            return Task.FromResult(Result.Failure(ErrorCode.ExportFailedIo));
        }
    }

    public async Task<Result<ImportedCharacterResult>> ImportAsync(
        string sourceFilePath,
        string projectDirectory,
        IReadOnlyList<string> existingCharacterNames,
        string importedSuffixWord,
        CancellationToken cancellationToken = default)
    {
        cancellationToken.ThrowIfCancellationRequested();

        if (string.IsNullOrWhiteSpace(sourceFilePath) || !File.Exists(sourceFilePath))
        {
            return Result<ImportedCharacterResult>.Failure(ErrorCode.ImportFileInvalid, "file_missing");
        }

        try
        {
            var info = new FileInfo(sourceFilePath);
            if (info.Length <= 0 || info.Length > MaxImportFileSizeBytes)
            {
                return Result<ImportedCharacterResult>.Failure(ErrorCode.ImportFileInvalid, "file_size");
            }
        }
        catch (Exception)
        {
            return Result<ImportedCharacterResult>.Failure(ErrorCode.ImportFileInvalid, "file_stat");
        }

        string json;
        try
        {
            json = File.ReadAllText(sourceFilePath, AtomicFileWriter.Utf8NoBom);
        }
        catch (Exception)
        {
            return Result<ImportedCharacterResult>.Failure(ErrorCode.ImportFileInvalid, "file_read");
        }

        CharacterDocument parsedCharacter;
        try
        {
            using var doc = JsonDocument.Parse(json, new JsonDocumentOptions { CommentHandling = JsonCommentHandling.Disallow });
            var root = doc.RootElement;
            if (root.ValueKind != JsonValueKind.Object || !JsonCharacterRepository.HasAllowedPropertiesOnly(root, PackageAllowed))
            {
                return Result<ImportedCharacterResult>.Failure(ErrorCode.ImportFileInvalid, "package_root");
            }

            if (!root.TryGetProperty("schemaVersion", out var verProp) ||
                verProp.ValueKind != JsonValueKind.Number ||
                !verProp.TryGetInt32(out var version) ||
                version != CharacterExportPackage.CurrentSchemaVersion)
            {
                return Result<ImportedCharacterResult>.Failure(ErrorCode.ImportFileInvalid, "schema_version");
            }

            if (!root.TryGetProperty("format", out var formatProp) ||
                formatProp.ValueKind != JsonValueKind.String ||
                !string.Equals(formatProp.GetString(), CharacterExportPackage.ExpectedFormat, StringComparison.Ordinal))
            {
                return Result<ImportedCharacterResult>.Failure(ErrorCode.ImportFileInvalid, "format");
            }

            if (!root.TryGetProperty("exportedAtUtc", out var dateProp) ||
                dateProp.ValueKind != JsonValueKind.String ||
                !DateTimeOffset.TryParse(dateProp.GetString(), out _))
            {
                return Result<ImportedCharacterResult>.Failure(ErrorCode.ImportFileInvalid, "exported_at");
            }

            if (!root.TryGetProperty("character", out var charElem))
            {
                return Result<ImportedCharacterResult>.Failure(ErrorCode.ImportFileInvalid, "character_missing");
            }

            var charRes = JsonCharacterRepository.FromElement(charElem);
            if (!charRes.IsSuccess)
            {
                return Result<ImportedCharacterResult>.Failure(ErrorCode.ImportFileInvalid, charRes.Error?.ContextKey);
            }

            parsedCharacter = charRes.Value!;
        }
        catch (JsonException)
        {
            return Result<ImportedCharacterResult>.Failure(ErrorCode.ImportFileInvalid, "invalid_json");
        }

        // Apply deterministic fallback BEFORE writing the new character copy (source file is never touched).
        var warnings = new List<AppWarning>();
        var (resolvedAppearance, hadFallback, fallbackWarning) = CharacterFallbackResolver.Resolve(parsedCharacter.Appearance, _catalog);
        if (hadFallback && fallbackWarning is not null)
        {
            warnings.Add(fallbackWarning);
        }

        var name = parsedCharacter.Sheet.Name;
        var hasCollision = existingCharacterNames.Any(n => string.Equals(n, name, StringComparison.OrdinalIgnoreCase));
        if (hasCollision)
        {
            var suffix = string.IsNullOrWhiteSpace(importedSuffixWord) ? "Importado" : importedSuffixWord.Trim();
            name = CharacterGalleryService.BuildSuffixedName(name, suffix, existingCharacterNames, normalizePriorSuffix: false);
        }

        var regeneratedFields = parsedCharacter.Sheet.FreeFields
            .Select(f => FreeFieldEntry.Create(_idGenerator.NewId(), f.Key, f.Value).Value!)
            .ToArray();

        var newSheetRes = parsedCharacter.Sheet.WithFixedFields(
            name,
            parsedCharacter.Sheet.Role,
            parsedCharacter.Sheet.Age,
            parsedCharacter.Sheet.Occupation,
            parsedCharacter.Sheet.PhysicalDescription,
            parsedCharacter.Sheet.Personality,
            parsedCharacter.Sheet.Backstory,
            parsedCharacter.Sheet.Equipment,
            parsedCharacter.Sheet.Notes);

        var importedDoc = parsedCharacter
            .WithAppearance(resolvedAppearance)
            .WithNewIdentity(_idGenerator.NewId(), _clock.UtcNow, newSheetRes.Value!, regeneratedFields);

        var saveRes = await _characterRepository.SaveAsync(projectDirectory, importedDoc, cancellationToken);
        if (!saveRes.IsSuccess)
        {
            return Result<ImportedCharacterResult>.Failure(saveRes.Error!);
        }

        return Result<ImportedCharacterResult>.Success(new ImportedCharacterResult(importedDoc, warnings));
    }

    private sealed class ExportPackageDto
    {
        public int SchemaVersion { get; set; }
        public string? Format { get; set; }
        public DateTimeOffset ExportedAtUtc { get; set; }
        public JsonCharacterRepository.CharacterDto? Character { get; set; }
    }
}
