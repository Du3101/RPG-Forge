using RpgForge.Application.Abstractions;
using RpgForge.Domain.Characters;
using RpgForge.Domain.Common;
using RpgForge.Domain.Projects;
using RpgForge.Infrastructure.Persistence;
using Xunit;

namespace RpgForge.Infrastructure.Tests;

public sealed class ProjectMigrationTests : IDisposable
{
    private sealed class FixedClock : IClock
    {
        public DateTimeOffset UtcNow => new(2027, 1, 1, 15, 30, 0, TimeSpan.Zero);
    }

    private readonly string _tempDir = Path.Combine(Path.GetTempPath(), $"rpgforge-mig-{Guid.NewGuid():N}");

    public ProjectMigrationTests() => Directory.CreateDirectory(_tempDir);

    private static string WriteM0Project(string dir, Guid projectId, Guid charId, bool readOnly = false)
    {
        Directory.CreateDirectory(dir);
        var json = $$"""
        {
          "schemaVersion": 1,
          "id": "{{projectId:D}}",
          "name": "Campanha M0",
          "createdAtUtc": "2026-12-31T12:00:00Z",
          "updatedAtUtc": "2026-12-31T13:00:00Z",
          "visualProfile": "PsxSoft",
          "proofCharacter": {
            "characterId": "{{charId:D}}",
            "silhouetteId": "body_b",
            "upperPartId": "core.m0.upper.tactical",
            "lowerPartId": "core.m0.lower.tactical",
            "activeAccessoryIds": ["core.m0.acc.cap", "core.m0.acc.backpack"]
          }
        }
        """;
        var path = Path.Combine(dir, "project.json");
        File.WriteAllText(path, json);
        if (readOnly)
        {
            File.SetAttributes(path, File.GetAttributes(path) | FileAttributes.ReadOnly);
        }

        return path;
    }

    [Fact]
    public async Task LoadAsync_M0V1Project_CreatesBackupMigratesCharacterAndUpgradesToV2()
    {
        var dir = Path.Combine(_tempDir, "m0-rw");
        var projectId = Guid.NewGuid();
        var charId = Guid.NewGuid();
        WriteM0Project(dir, projectId, charId);

        var charRepo = new JsonCharacterRepository();
        var migrator = new ProjectMigrationService(charRepo, new FixedClock());
        var projRepo = new JsonProjectRepository(migrator, () => "Personagem Migrado (M0)");

        var loaded = await projRepo.LoadAsync(dir);

        Assert.True(loaded.IsSuccess);
        Assert.Equal(2, loaded.Value!.Document.SchemaVersion);
        Assert.Equal(VisualProfile.PsxSoft, loaded.Value.Document.VisualProfile);
        Assert.Contains(loaded.Value.Warnings, w => w.Code == WarningCode.ProjectMigratedFromM0);
        Assert.Null(loaded.Value.MigratedInMemoryCharacter);

        var backups = Directory.GetFiles(dir, "project.json.m0-backup.*");
        Assert.Single(backups);
        Assert.Contains("\"schemaVersion\": 1", File.ReadAllText(backups[0]));
        Assert.Contains("\"schemaVersion\": 2", File.ReadAllText(Path.Combine(dir, "project.json")));

        var charLoaded = await charRepo.LoadAsync(dir, charId);
        Assert.True(charLoaded.IsSuccess);
        Assert.Equal("Personagem Migrado (M0)", charLoaded.Value!.Sheet.Name);
        Assert.Equal(CharacterRole.Pc, charLoaded.Value.Sheet.Role);
        Assert.Equal(BodySilhouetteId.BodyB, charLoaded.Value.Appearance.SilhouetteId);
        Assert.Equal("core.m0.upper.tactical", charLoaded.Value.Appearance.UpperPartId);
        Assert.Equal("core.m0.lower.tactical", charLoaded.Value.Appearance.LowerPartId);
        Assert.Equal(CharacterAppearance.DefaultHandsPartId, charLoaded.Value.Appearance.HandsPartId);
        Assert.Equal(CharacterAppearance.DefaultFeetPartId, charLoaded.Value.Appearance.FeetPartId);
        Assert.Equal(FaceConfig.Default, charLoaded.Value.Appearance.Face);
        Assert.Equal(["core.m0.acc.backpack", "core.m0.acc.cap"], charLoaded.Value.Appearance.ActiveAccessoryIds);
    }

    [Fact]
    public async Task LoadAsync_M0V1ReadOnly_MigratesInMemoryWithoutModifyingDisk()
    {
        var dir = Path.Combine(_tempDir, "m0-ro");
        var projectId = Guid.NewGuid();
        var charId = Guid.NewGuid();
        var projPath = WriteM0Project(dir, projectId, charId, readOnly: true);

        try
        {
            var charRepo = new JsonCharacterRepository();
            var migrator = new ProjectMigrationService(charRepo, new FixedClock());
            var projRepo = new JsonProjectRepository(migrator, () => "Personagem Migrado (M0)");

            var loaded = await projRepo.LoadAsync(dir);

            Assert.True(loaded.IsSuccess);
            Assert.Contains(loaded.Value!.Warnings, w => w.Code == WarningCode.ProjectMigratedReadOnly);
            Assert.NotNull(loaded.Value.MigratedInMemoryCharacter);
            Assert.Equal(charId, loaded.Value.MigratedInMemoryCharacter!.Id);
            Assert.Empty(Directory.GetFiles(dir, "project.json.m0-backup.*"));
            Assert.False(Directory.Exists(Path.Combine(dir, "characters")));
            Assert.Contains("\"schemaVersion\": 1", File.ReadAllText(projPath));
        }
        finally
        {
            File.SetAttributes(projPath, File.GetAttributes(projPath) & ~FileAttributes.ReadOnly);
        }
    }

    public void Dispose()
    {
        if (Directory.Exists(_tempDir))
        {
            Directory.Delete(_tempDir, recursive: true);
        }
    }
}
