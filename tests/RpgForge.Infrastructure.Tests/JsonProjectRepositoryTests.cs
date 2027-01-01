using RpgForge.Domain.Characters;
using RpgForge.Domain.Common;
using RpgForge.Domain.Projects;
using RpgForge.Infrastructure.Persistence;
using Xunit;

namespace RpgForge.Infrastructure.Tests;

public sealed class JsonProjectRepositoryTests : IDisposable
{
    private readonly string _tempDir = Path.Combine(Path.GetTempPath(), $"rpgforge-repo-{Guid.NewGuid():N}");

    public JsonProjectRepositoryTests() => Directory.CreateDirectory(_tempDir);

    private static ProjectDocument CreateSampleDocument(string name = "Mesa Teste")
    {
        var now = new DateTimeOffset(2026, 12, 31, 15, 0, 0, TimeSpan.Zero);
        var character = ModularCharacterConfig.Create(
            Guid.NewGuid(),
            BodySilhouetteId.BodyA,
            "core.m0.upper.jacket",
            "core.m0.lower.jeans",
            ["core.m0.acc.cap"]).Value!;

        return ProjectDocument.Create(
            Guid.NewGuid(),
            ProjectName.Create(name).Value!,
            now,
            now,
            VisualProfile.Clean,
            character).Value!;
    }

    [Fact]
    public async Task CreateAsync_CreatesProjectJsonAndReservedSubfolders_AndRejectsNonEmptyDirectory()
    {
        var repo = new JsonProjectRepository();
        var projectDir = Path.Combine(_tempDir, "mesa-teste");
        var doc = CreateSampleDocument();

        var created = await repo.CreateAsync(doc, projectDir);
        Assert.True(created.IsSuccess);
        Assert.True(File.Exists(Path.Combine(projectDir, "project.json")));
        Assert.True(Directory.Exists(Path.Combine(projectDir, "characters")));
        Assert.True(Directory.Exists(Path.Combine(projectDir, "scenes")));
        Assert.True(Directory.Exists(Path.Combine(projectDir, "sessions")));

        var conflict = await repo.CreateAsync(doc, projectDir);
        Assert.False(conflict.IsSuccess);
        Assert.Equal(ErrorCode.ProjectAlreadyExists, conflict.Error?.Code);
    }

    [Fact]
    public async Task LoadAsync_WhenReservedSubfoldersDeleted_RecreatesThemWithoutError()
    {
        var repo = new JsonProjectRepository();
        var projectDir = Path.Combine(_tempDir, "restore-dirs");
        var doc = CreateSampleDocument();
        await repo.CreateAsync(doc, projectDir);

        Directory.Delete(Path.Combine(projectDir, "scenes"));
        Directory.Delete(Path.Combine(projectDir, "sessions"));

        var loaded = await repo.LoadAsync(projectDir);
        Assert.True(loaded.IsSuccess);
        Assert.True(Directory.Exists(Path.Combine(projectDir, "scenes")));
        Assert.True(Directory.Exists(Path.Combine(projectDir, "sessions")));
        Assert.Empty(loaded.Value!.Warnings);
    }

    [Fact]
    public async Task LoadAsync_WhenCorruptedOrUnsupportedSchema_ReturnsErrorWithoutModifyingFile()
    {
        var repo = new JsonProjectRepository();
        var corruptDir = Path.Combine(_tempDir, "corrupt");
        Directory.CreateDirectory(corruptDir);
        var corruptPath = Path.Combine(corruptDir, "project.json");
        File.WriteAllText(corruptPath, "{ invalid json");

        var corruptResult = await repo.LoadAsync(corruptDir);
        Assert.False(corruptResult.IsSuccess);
        Assert.Equal(ErrorCode.ProjectFileCorrupted, corruptResult.Error?.Code);
        Assert.Equal("{ invalid json", File.ReadAllText(corruptPath));

        var futureDir = Path.Combine(_tempDir, "future");
        Directory.CreateDirectory(futureDir);
        var futureJson = """
        {
          "schemaVersion": 99,
          "id": "11111111-1111-1111-1111-111111111111",
          "name": "Futuro",
          "createdAtUtc": "2026-12-31T12:00:00Z",
          "updatedAtUtc": "2026-12-31T12:00:00Z",
          "visualProfile": "Clean",
          "proofCharacter": {
            "characterId": "22222222-2222-2222-2222-222222222222",
            "silhouetteId": "body_a",
            "upperPartId": "core.m0.upper.jacket",
            "lowerPartId": "core.m0.lower.jeans",
            "activeAccessoryIds": []
          }
        }
        """;
        var futurePath = Path.Combine(futureDir, "project.json");
        File.WriteAllText(futurePath, futureJson);

        var futureResult = await repo.LoadAsync(futureDir);
        Assert.False(futureResult.IsSuccess);
        Assert.Equal(ErrorCode.UnsupportedSchemaVersion, futureResult.Error?.Code);
        Assert.Equal(futureJson, File.ReadAllText(futurePath));
    }

    [Fact]
    public async Task CreateAsync_WhenDirectoryHasUnrelatedFile_RejectsWithoutModifyingFile()
    {
        var repo = new JsonProjectRepository();
        var projectDir = Path.Combine(_tempDir, "non-empty-unrelated");
        Directory.CreateDirectory(projectDir);
        var notesPath = Path.Combine(projectDir, "notes.txt");
        File.WriteAllText(notesPath, "keep");

        var result = await repo.CreateAsync(CreateSampleDocument(), projectDir);

        Assert.False(result.IsSuccess);
        Assert.Equal(ErrorCode.ProjectAlreadyExists, result.Error?.Code);
        Assert.Equal("keep", File.ReadAllText(notesPath));
        Assert.False(File.Exists(Path.Combine(projectDir, "project.json")));
    }

    [Theory]
    [InlineData("{}")]
    [InlineData("""{"schemaVersion": 0}""")]
    [InlineData("""{"schemaVersion": -1}""")]
    public async Task LoadAsync_WhenSchemaVersionMissingOrNonPositive_ReturnsUnsupportedSchemaVersion(string rawJson)
    {
        var repo = new JsonProjectRepository();
        var dir = Path.Combine(_tempDir, $"schema-{Guid.NewGuid():N}");
        Directory.CreateDirectory(dir);
        var filePath = Path.Combine(dir, "project.json");
        File.WriteAllText(filePath, rawJson);

        var result = await repo.LoadAsync(dir);

        Assert.False(result.IsSuccess);
        Assert.Equal(ErrorCode.UnsupportedSchemaVersion, result.Error?.Code);
        Assert.Equal(rawJson, File.ReadAllText(filePath));
    }

    [Fact]
    public async Task LoadAsync_WhenReservedSubfolderCannotBeRecreated_ReturnsProjectSubfoldersReadOnlyWarning()
    {
        var repo = new JsonProjectRepository();
        var projectDir = Path.Combine(_tempDir, "readonly-subfolder-sim");
        await repo.CreateAsync(CreateSampleDocument(), projectDir);

        var scenesPath = Path.Combine(projectDir, "scenes");
        Directory.Delete(scenesPath);
        File.WriteAllText(scenesPath, "blocks directory recreation");

        var loaded = await repo.LoadAsync(projectDir);

        Assert.True(loaded.IsSuccess);
        Assert.Contains(loaded.Value!.Warnings, w => w.Code == WarningCode.ProjectSubfoldersReadOnly);
    }

    public void Dispose()
    {
        if (Directory.Exists(_tempDir))
        {
            Directory.Delete(_tempDir, recursive: true);
        }
    }
}
