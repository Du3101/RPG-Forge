using System.Text.Json;
using System.Text.Json.Serialization;
using RpgForge.Application.Abstractions;
using RpgForge.Domain.Characters;
using RpgForge.Domain.Common;
using RpgForge.Domain.Projects;

namespace RpgForge.Infrastructure.Persistence;

public sealed class JsonProjectRepository : IProjectRepository
{
    public const string ProjectFileName = "project.json";
    private const int LegacyM0SchemaVersion = 1;
    private static readonly string[] ReservedSubfolders = ["characters", "scenes", "sessions", "imports"];

    private static readonly JsonSerializerOptions SerializerOptions = new()
    {
        WriteIndented = true,
        PropertyNamingPolicy = JsonNamingPolicy.CamelCase,
        ReadCommentHandling = JsonCommentHandling.Disallow,
        AllowTrailingCommas = false,
        Converters = { new JsonStringEnumConverter() }
    };

    private readonly IProjectMigrationService? _migrationService;
    private readonly Func<string>? _defaultMigratedCharacterNameProvider;

    public JsonProjectRepository(
        IProjectMigrationService? migrationService = null,
        Func<string>? defaultMigratedCharacterNameProvider = null)
    {
        _migrationService = migrationService;
        _defaultMigratedCharacterNameProvider = defaultMigratedCharacterNameProvider;
    }

    public Task<Result> CreateAsync(ProjectDocument document, string directoryPath, CancellationToken cancellationToken = default)
    {
        cancellationToken.ThrowIfCancellationRequested();

        if (string.IsNullOrWhiteSpace(directoryPath))
        {
            return Task.FromResult(Result.Failure(ErrorCode.ProjectDirectoryInvalid));
        }

        try
        {
            var fullDir = Path.GetFullPath(directoryPath);
            var projectFile = Path.Combine(fullDir, ProjectFileName);

            if (File.Exists(projectFile))
            {
                return Task.FromResult(Result.Failure(ErrorCode.ProjectAlreadyExists));
            }

            if (Directory.Exists(fullDir) && Directory.EnumerateFileSystemEntries(fullDir).Any())
            {
                return Task.FromResult(Result.Failure(ErrorCode.ProjectAlreadyExists));
            }

            Directory.CreateDirectory(fullDir);
            foreach (var subfolder in ReservedSubfolders)
            {
                Directory.CreateDirectory(Path.Combine(fullDir, subfolder));
            }

            var json = Serialize(document);
            return Task.FromResult(AtomicFileWriter.WriteTextAtomically(projectFile, json, createBackup: false));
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

    public async Task<Result<OpenProjectResult>> LoadAsync(string directoryPath, CancellationToken cancellationToken = default)
    {
        cancellationToken.ThrowIfCancellationRequested();

        if (string.IsNullOrWhiteSpace(directoryPath))
        {
            return Result<OpenProjectResult>.Failure(ErrorCode.ProjectDirectoryInvalid);
        }

        string fullDir;
        try
        {
            fullDir = Path.GetFullPath(directoryPath);
        }
        catch (Exception)
        {
            return Result<OpenProjectResult>.Failure(ErrorCode.ProjectDirectoryInvalid);
        }

        var projectFile = Path.Combine(fullDir, ProjectFileName);
        if (!Directory.Exists(fullDir) || !File.Exists(projectFile))
        {
            return Result<OpenProjectResult>.Failure(ErrorCode.ProjectNotFound);
        }

        string json;
        try
        {
            json = File.ReadAllText(projectFile, AtomicFileWriter.Utf8NoBom);
        }
        catch (UnauthorizedAccessException)
        {
            return Result<OpenProjectResult>.Failure(ErrorCode.SaveFailedPermission);
        }
        catch (IOException)
        {
            return Result<OpenProjectResult>.Failure(ErrorCode.ProjectFileCorrupted);
        }

        int version;
        try
        {
            using var docCheck = JsonDocument.Parse(json, new JsonDocumentOptions { CommentHandling = JsonCommentHandling.Disallow });
            if (docCheck.RootElement.ValueKind != JsonValueKind.Object)
            {
                return Result<OpenProjectResult>.Failure(ErrorCode.ProjectFileCorrupted);
            }

            if (!docCheck.RootElement.TryGetProperty("schemaVersion", out var versionProp) ||
                versionProp.ValueKind != JsonValueKind.Number ||
                !versionProp.TryGetInt32(out version))
            {
                return Result<OpenProjectResult>.Failure(ErrorCode.UnsupportedSchemaVersion);
            }
        }
        catch (JsonException)
        {
            return Result<OpenProjectResult>.Failure(ErrorCode.ProjectFileCorrupted);
        }

        if (version == LegacyM0SchemaVersion)
        {
            return await HandleLegacyM0Async(fullDir, json, cancellationToken);
        }

        if (version != ProjectDocument.CurrentSchemaVersion)
        {
            return Result<OpenProjectResult>.Failure(ErrorCode.UnsupportedSchemaVersion);
        }

        var parsed = DeserializeV2(json);
        if (!parsed.IsSuccess)
        {
            return Result<OpenProjectResult>.Failure(parsed.Error!);
        }

        var warnings = EnsureReservedSubfolders(fullDir);
        return Result<OpenProjectResult>.Success(new OpenProjectResult(parsed.Value!, warnings));
    }

    public Task<Result> SaveAsync(ProjectDocument document, string directoryPath, CancellationToken cancellationToken = default)
    {
        cancellationToken.ThrowIfCancellationRequested();

        if (string.IsNullOrWhiteSpace(directoryPath))
        {
            return Task.FromResult(Result.Failure(ErrorCode.ProjectDirectoryInvalid));
        }

        try
        {
            var fullDir = Path.GetFullPath(directoryPath);
            if (!Directory.Exists(fullDir))
            {
                return Task.FromResult(Result.Failure(ErrorCode.ProjectNotFound));
            }

            var projectFile = Path.Combine(fullDir, ProjectFileName);
            var json = Serialize(document);
            return Task.FromResult(AtomicFileWriter.WriteTextAtomically(projectFile, json, createBackup: true));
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

    internal static string Serialize(ProjectDocument doc)
    {
        var dto = new ProjectDtoV2
        {
            SchemaVersion = doc.SchemaVersion,
            Id = doc.Id,
            Name = doc.Name.Value,
            CreatedAtUtc = doc.CreatedAtUtc.ToUniversalTime(),
            UpdatedAtUtc = doc.UpdatedAtUtc.ToUniversalTime(),
            VisualProfile = doc.VisualProfile.ToString()
        };

        return JsonSerializer.Serialize(dto, SerializerOptions);
    }

    private async Task<Result<OpenProjectResult>> HandleLegacyM0Async(string fullDir, string json, CancellationToken cancellationToken)
    {
        var legacyParsed = DeserializeLegacyV1(json);
        if (!legacyParsed.IsSuccess)
        {
            return Result<OpenProjectResult>.Failure(legacyParsed.Error!);
        }

        if (_migrationService is null)
        {
            return Result<OpenProjectResult>.Failure(ErrorCode.UnsupportedSchemaVersion, "migration_service_missing");
        }

        var l = legacyParsed.Value!;
        var defaultName = _defaultMigratedCharacterNameProvider?.Invoke() ?? ProjectMigrationService.DefaultMigratedNameFallback;

        var migrated = await _migrationService.MigrateM0ToM1IfNeededAsync(
            fullDir,
            l.Id,
            l.Name,
            l.CreatedAtUtc,
            l.UpdatedAtUtc,
            l.VisualProfile,
            l.ProofCharacter,
            defaultName,
            cancellationToken);

        if (!migrated.IsSuccess)
        {
            return Result<OpenProjectResult>.Failure(migrated.Error!);
        }

        var outcome = migrated.Value!;
        var warnings = outcome.Warnings.ToList();
        if (!outcome.IsReadOnly)
        {
            warnings.AddRange(EnsureReservedSubfolders(fullDir));
        }

        return Result<OpenProjectResult>.Success(new OpenProjectResult(
            outcome.UpgradedProject,
            warnings,
            outcome.IsReadOnly ? outcome.MigratedCharacter : null));
    }

    private static List<AppWarning> EnsureReservedSubfolders(string fullDir)
    {
        var warnings = new List<AppWarning>();
        foreach (var subfolder in ReservedSubfolders)
        {
            var subPath = Path.Combine(fullDir, subfolder);
            if (!Directory.Exists(subPath))
            {
                try
                {
                    Directory.CreateDirectory(subPath);
                }
                catch (Exception ex) when (ex is UnauthorizedAccessException or IOException)
                {
                    if (warnings.All(w => w.Code != WarningCode.ProjectSubfoldersReadOnly))
                    {
                        warnings.Add(new AppWarning(WarningCode.ProjectSubfoldersReadOnly));
                    }
                }
            }
        }

        return warnings;
    }

    private static Result<ProjectDocument> DeserializeV2(string json)
    {
        ProjectDtoV2? dto;
        try
        {
            using var doc = JsonDocument.Parse(json, new JsonDocumentOptions { CommentHandling = JsonCommentHandling.Disallow });
            if (!JsonCharacterRepository.HasAllowedPropertiesOnly(doc.RootElement, ProjectV2Allowed))
            {
                return Result<ProjectDocument>.Failure(ErrorCode.ProjectFileCorrupted, "unexpected_property");
            }

            dto = JsonSerializer.Deserialize<ProjectDtoV2>(json, SerializerOptions);
        }
        catch (JsonException)
        {
            return Result<ProjectDocument>.Failure(ErrorCode.ProjectFileCorrupted);
        }

        if (dto is null ||
            dto.Id is null || dto.Id == Guid.Empty ||
            dto.CreatedAtUtc is null || dto.UpdatedAtUtc is null ||
            string.IsNullOrWhiteSpace(dto.VisualProfile))
        {
            return Result<ProjectDocument>.Failure(ErrorCode.ProjectFileCorrupted);
        }

        var nameResult = ProjectName.Create(dto.Name);
        if (!nameResult.IsSuccess)
        {
            return Result<ProjectDocument>.Failure(ErrorCode.ProjectFileCorrupted, "name");
        }

        if (!Enum.TryParse<VisualProfile>(dto.VisualProfile, ignoreCase: false, out var profile))
        {
            return Result<ProjectDocument>.Failure(ErrorCode.ProjectFileCorrupted, "visualProfile");
        }

        return ProjectDocument.Create(
            dto.Id.Value,
            nameResult.Value!,
            dto.CreatedAtUtc.Value,
            dto.UpdatedAtUtc.Value,
            profile,
            dto.SchemaVersion);
    }

    private static Result<LegacyProjectV1> DeserializeLegacyV1(string json)
    {
        ProjectDtoV1? dto;
        try
        {
            dto = JsonSerializer.Deserialize<ProjectDtoV1>(json, SerializerOptions);
        }
        catch (JsonException)
        {
            return Result<LegacyProjectV1>.Failure(ErrorCode.ProjectFileCorrupted);
        }

        if (dto is null ||
            dto.Id is null || dto.Id == Guid.Empty ||
            dto.CreatedAtUtc is null || dto.UpdatedAtUtc is null ||
            string.IsNullOrWhiteSpace(dto.VisualProfile) ||
            dto.ProofCharacter is null ||
            dto.ProofCharacter.CharacterId is null ||
            dto.ProofCharacter.ActiveAccessoryIds is null)
        {
            return Result<LegacyProjectV1>.Failure(ErrorCode.ProjectFileCorrupted);
        }

        var nameResult = ProjectName.Create(dto.Name);
        if (!nameResult.IsSuccess)
        {
            return Result<LegacyProjectV1>.Failure(ErrorCode.ProjectFileCorrupted, "name");
        }

        if (!Enum.TryParse<VisualProfile>(dto.VisualProfile, ignoreCase: false, out var profile))
        {
            return Result<LegacyProjectV1>.Failure(ErrorCode.ProjectFileCorrupted, "visualProfile");
        }

        var characterResult = ModularCharacterConfig.Create(
            dto.ProofCharacter.CharacterId.Value,
            dto.ProofCharacter.SilhouetteId ?? string.Empty,
            dto.ProofCharacter.UpperPartId ?? string.Empty,
            dto.ProofCharacter.LowerPartId ?? string.Empty,
            dto.ProofCharacter.ActiveAccessoryIds);

        if (!characterResult.IsSuccess)
        {
            return Result<LegacyProjectV1>.Failure(ErrorCode.ProjectFileCorrupted, "proofCharacter");
        }

        return Result<LegacyProjectV1>.Success(new LegacyProjectV1(
            dto.Id.Value,
            nameResult.Value!,
            dto.CreatedAtUtc.Value,
            dto.UpdatedAtUtc.Value,
            profile,
            characterResult.Value!));
    }

    private static readonly HashSet<string> ProjectV2Allowed = new(StringComparer.Ordinal)
    {
        "schemaVersion", "id", "name", "createdAtUtc", "updatedAtUtc", "visualProfile"
    };

    private sealed record LegacyProjectV1(
        Guid Id,
        ProjectName Name,
        DateTimeOffset CreatedAtUtc,
        DateTimeOffset UpdatedAtUtc,
        VisualProfile VisualProfile,
        ModularCharacterConfig ProofCharacter);

    private sealed class ProjectDtoV2
    {
        public int SchemaVersion { get; set; }
        public Guid? Id { get; set; }
        public string? Name { get; set; }
        public DateTimeOffset? CreatedAtUtc { get; set; }
        public DateTimeOffset? UpdatedAtUtc { get; set; }
        public string? VisualProfile { get; set; }
    }

    private sealed class ProjectDtoV1
    {
        public int SchemaVersion { get; set; }
        public Guid? Id { get; set; }
        public string? Name { get; set; }
        public DateTimeOffset? CreatedAtUtc { get; set; }
        public DateTimeOffset? UpdatedAtUtc { get; set; }
        public string? VisualProfile { get; set; }
        public ProofCharacterDto? ProofCharacter { get; set; }
    }

    private sealed class ProofCharacterDto
    {
        public Guid? CharacterId { get; set; }
        public string? SilhouetteId { get; set; }
        public string? UpperPartId { get; set; }
        public string? LowerPartId { get; set; }
        public List<string>? ActiveAccessoryIds { get; set; }
    }
}
