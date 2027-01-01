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
    private static readonly string[] ReservedSubfolders = ["characters", "scenes", "sessions"];

    private static readonly JsonSerializerOptions SerializerOptions = new()
    {
        WriteIndented = true,
        PropertyNamingPolicy = JsonNamingPolicy.CamelCase,
        ReadCommentHandling = JsonCommentHandling.Disallow,
        AllowTrailingCommas = false,
        Converters = { new JsonStringEnumConverter() }
    };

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

    public Task<Result<OpenProjectResult>> LoadAsync(string directoryPath, CancellationToken cancellationToken = default)
    {
        cancellationToken.ThrowIfCancellationRequested();

        if (string.IsNullOrWhiteSpace(directoryPath))
        {
            return Task.FromResult(Result<OpenProjectResult>.Failure(ErrorCode.ProjectDirectoryInvalid));
        }

        string fullDir;
        try
        {
            fullDir = Path.GetFullPath(directoryPath);
        }
        catch (Exception)
        {
            return Task.FromResult(Result<OpenProjectResult>.Failure(ErrorCode.ProjectDirectoryInvalid));
        }

        var projectFile = Path.Combine(fullDir, ProjectFileName);
        if (!Directory.Exists(fullDir) || !File.Exists(projectFile))
        {
            return Task.FromResult(Result<OpenProjectResult>.Failure(ErrorCode.ProjectNotFound));
        }

        string json;
        try
        {
            json = File.ReadAllText(projectFile, AtomicFileWriter.Utf8NoBom);
        }
        catch (UnauthorizedAccessException)
        {
            return Task.FromResult(Result<OpenProjectResult>.Failure(ErrorCode.SaveFailedPermission));
        }
        catch (IOException)
        {
            return Task.FromResult(Result<OpenProjectResult>.Failure(ErrorCode.ProjectFileCorrupted));
        }

        var parsed = Deserialize(json);
        if (!parsed.IsSuccess)
        {
            return Task.FromResult(Result<OpenProjectResult>.Failure(parsed.Error!));
        }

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

        return Task.FromResult(Result<OpenProjectResult>.Success(new OpenProjectResult(parsed.Value!, warnings)));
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

    private static string Serialize(ProjectDocument doc)
    {
        var dto = new ProjectDto
        {
            SchemaVersion = doc.SchemaVersion,
            Id = doc.Id,
            Name = doc.Name.Value,
            CreatedAtUtc = doc.CreatedAtUtc.ToUniversalTime(),
            UpdatedAtUtc = doc.UpdatedAtUtc.ToUniversalTime(),
            VisualProfile = doc.VisualProfile.ToString(),
            ProofCharacter = new ProofCharacterDto
            {
                CharacterId = doc.ProofCharacter.CharacterId,
                SilhouetteId = doc.ProofCharacter.SilhouetteId,
                UpperPartId = doc.ProofCharacter.UpperPartId,
                LowerPartId = doc.ProofCharacter.LowerPartId,
                ActiveAccessoryIds = doc.ProofCharacter.ActiveAccessoryIds.ToList()
            }
        };

        return JsonSerializer.Serialize(dto, SerializerOptions);
    }

    private static Result<ProjectDocument> Deserialize(string json)
    {
        ProjectDto? dto;
        try
        {
            using var docCheck = JsonDocument.Parse(json, new JsonDocumentOptions { CommentHandling = JsonCommentHandling.Disallow });
            if (docCheck.RootElement.ValueKind != JsonValueKind.Object)
            {
                return Result<ProjectDocument>.Failure(ErrorCode.ProjectFileCorrupted);
            }

            if (!docCheck.RootElement.TryGetProperty("schemaVersion", out var versionProp) ||
                versionProp.ValueKind != JsonValueKind.Number ||
                !versionProp.TryGetInt32(out var version))
            {
                return Result<ProjectDocument>.Failure(ErrorCode.UnsupportedSchemaVersion);
            }

            if (version != ProjectDocument.CurrentSchemaVersion)
            {
                return Result<ProjectDocument>.Failure(ErrorCode.UnsupportedSchemaVersion);
            }

            dto = JsonSerializer.Deserialize<ProjectDto>(json, SerializerOptions);
        }
        catch (JsonException)
        {
            return Result<ProjectDocument>.Failure(ErrorCode.ProjectFileCorrupted);
        }

        if (dto is null ||
            dto.Id is null || dto.Id == Guid.Empty ||
            dto.CreatedAtUtc is null || dto.UpdatedAtUtc is null ||
            string.IsNullOrWhiteSpace(dto.VisualProfile) ||
            dto.ProofCharacter is null ||
            dto.ProofCharacter.CharacterId is null ||
            dto.ProofCharacter.ActiveAccessoryIds is null)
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

        var characterResult = ModularCharacterConfig.Create(
            dto.ProofCharacter.CharacterId.Value,
            dto.ProofCharacter.SilhouetteId ?? string.Empty,
            dto.ProofCharacter.UpperPartId ?? string.Empty,
            dto.ProofCharacter.LowerPartId ?? string.Empty,
            dto.ProofCharacter.ActiveAccessoryIds);

        if (!characterResult.IsSuccess)
        {
            return Result<ProjectDocument>.Failure(ErrorCode.ProjectFileCorrupted, "proofCharacter");
        }

        return ProjectDocument.Create(
            dto.Id.Value,
            nameResult.Value!,
            dto.CreatedAtUtc.Value,
            dto.UpdatedAtUtc.Value,
            profile,
            characterResult.Value!,
            dto.SchemaVersion);
    }

    private sealed class ProjectDto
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
