using RpgForge.Application.Abstractions;
using RpgForge.Domain.Characters;
using RpgForge.Domain.Common;
using RpgForge.Domain.Projects;

namespace RpgForge.Infrastructure.Persistence;

public sealed class ProjectMigrationService : IProjectMigrationService
{
    public const string DefaultMigratedNameFallback = "Personagem Migrado (M0)";

    private readonly ICharacterRepository _characterRepository;
    private readonly IClock _clock;

    public ProjectMigrationService(ICharacterRepository characterRepository, IClock clock)
    {
        _characterRepository = characterRepository;
        _clock = clock;
    }

    public async Task<Result<ProjectMigrationOutcome>> MigrateM0ToM1IfNeededAsync(
        string projectDirectory,
        Guid projectId,
        ProjectName projectName,
        DateTimeOffset createdAtUtc,
        DateTimeOffset updatedAtUtc,
        VisualProfile visualProfile,
        ModularCharacterConfig legacyProofCharacter,
        string defaultCharacterName,
        CancellationToken cancellationToken = default)
    {
        cancellationToken.ThrowIfCancellationRequested();

        var fullDir = Path.GetFullPath(projectDirectory);
        var projectFile = Path.Combine(fullDir, JsonProjectRepository.ProjectFileName);

        var charName = string.IsNullOrWhiteSpace(defaultCharacterName)
            ? DefaultMigratedNameFallback
            : defaultCharacterName.Trim();

        var appearanceRes = CharacterAppearance.Create(
            legacyProofCharacter.SilhouetteId,
            CharacterAppearance.DefaultHeightScale,
            FaceConfig.Default,
            legacyProofCharacter.UpperPartId,
            legacyProofCharacter.LowerPartId,
            CharacterAppearance.DefaultHandsPartId,
            CharacterAppearance.DefaultFeetPartId,
            legacyProofCharacter.ActiveAccessoryIds,
            CharacterColorPalette.Default);
        if (!appearanceRes.IsSuccess)
        {
            return Result<ProjectMigrationOutcome>.Failure(ErrorCode.ProjectFileCorrupted, "proofCharacter");
        }

        var sheetRes = CharacterSheet.Create(charName, CharacterRole.Pc);
        if (!sheetRes.IsSuccess)
        {
            return Result<ProjectMigrationOutcome>.Failure(sheetRes.Error!);
        }

        var migratedCharRes = CharacterDocument.Create(
            legacyProofCharacter.CharacterId,
            createdAtUtc,
            updatedAtUtc,
            CharacterPose.Idle,
            appearanceRes.Value!,
            sheetRes.Value!);
        if (!migratedCharRes.IsSuccess)
        {
            return Result<ProjectMigrationOutcome>.Failure(migratedCharRes.Error!);
        }

        var upgradedProjectRes = ProjectDocument.Create(
            projectId,
            projectName,
            createdAtUtc,
            updatedAtUtc,
            visualProfile,
            ProjectDocument.CurrentSchemaVersion);
        if (!upgradedProjectRes.IsSuccess)
        {
            return Result<ProjectMigrationOutcome>.Failure(upgradedProjectRes.Error!);
        }

        var migratedChar = migratedCharRes.Value!;
        var upgradedProject = upgradedProjectRes.Value!;

        // Guard read-only projects BEFORE creating backup or writing characters/<id>.json.
        var isReadOnly = IsReadOnlyProject(projectFile);
        if (isReadOnly)
        {
            return Result<ProjectMigrationOutcome>.Success(new ProjectMigrationOutcome(
                upgradedProject,
                migratedChar,
                IsReadOnly: true,
                Warnings: [new AppWarning(WarningCode.ProjectMigratedReadOnly)]));
        }

        try
        {
            var stamp = _clock.UtcNow.ToUniversalTime().ToString("yyyyMMddHHmmssfff");
            var backupPath = Path.Combine(fullDir, $"{JsonProjectRepository.ProjectFileName}.m0-backup.{stamp}");
            File.Copy(projectFile, backupPath, overwrite: false);

            var charsDir = Path.Combine(fullDir, JsonCharacterRepository.CharactersFolderName);
            Directory.CreateDirectory(charsDir);

            var saveChar = await _characterRepository.SaveAsync(fullDir, migratedChar, cancellationToken);
            if (!saveChar.IsSuccess)
            {
                if (saveChar.Error?.Code == ErrorCode.SaveFailedPermission)
                {
                    return Result<ProjectMigrationOutcome>.Success(new ProjectMigrationOutcome(
                        upgradedProject,
                        migratedChar,
                        IsReadOnly: true,
                        Warnings: [new AppWarning(WarningCode.ProjectMigratedReadOnly)]));
                }

                return Result<ProjectMigrationOutcome>.Failure(saveChar.Error!);
            }

            var upgradedJson = JsonProjectRepository.Serialize(upgradedProject);
            var saveProj = AtomicFileWriter.WriteTextAtomically(projectFile, upgradedJson, createBackup: true);
            if (!saveProj.IsSuccess)
            {
                if (saveProj.Error?.Code == ErrorCode.SaveFailedPermission)
                {
                    return Result<ProjectMigrationOutcome>.Success(new ProjectMigrationOutcome(
                        upgradedProject,
                        migratedChar,
                        IsReadOnly: true,
                        Warnings: [new AppWarning(WarningCode.ProjectMigratedReadOnly)]));
                }

                return Result<ProjectMigrationOutcome>.Failure(saveProj.Error!);
            }

            return Result<ProjectMigrationOutcome>.Success(new ProjectMigrationOutcome(
                upgradedProject,
                migratedChar,
                IsReadOnly: false,
                Warnings: [new AppWarning(WarningCode.ProjectMigratedFromM0)]));
        }
        catch (Exception ex) when (ex is UnauthorizedAccessException or IOException)
        {
            return Result<ProjectMigrationOutcome>.Success(new ProjectMigrationOutcome(
                upgradedProject,
                migratedChar,
                IsReadOnly: true,
                Warnings: [new AppWarning(WarningCode.ProjectMigratedReadOnly)]));
        }
    }

    private static bool IsReadOnlyProject(string projectFile)
    {
        try
        {
            return File.Exists(projectFile) &&
                   File.GetAttributes(projectFile).HasFlag(FileAttributes.ReadOnly);
        }
        catch
        {
            return true;
        }
    }
}
