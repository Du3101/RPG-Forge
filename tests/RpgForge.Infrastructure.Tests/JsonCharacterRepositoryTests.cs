using RpgForge.Domain.Characters;
using RpgForge.Domain.Common;
using RpgForge.Infrastructure.Persistence;
using Xunit;

namespace RpgForge.Infrastructure.Tests;

public sealed class JsonCharacterRepositoryTests : IDisposable
{
    private readonly string _tempDir = Path.Combine(Path.GetTempPath(), $"rpgforge-chars-{Guid.NewGuid():N}");

    public JsonCharacterRepositoryTests() => Directory.CreateDirectory(_tempDir);

    private static CharacterDocument CreateSample(string name, CharacterRole role = CharacterRole.Pc)
    {
        var now = new DateTimeOffset(2027, 1, 1, 12, 0, 0, TimeSpan.Zero);
        var field = FreeFieldEntry.Create(Guid.NewGuid(), "PV", "24/30").Value!;
        var sheet = CharacterSheet.Create(name, role, occupation: "Investigador", freeFields: [field]).Value!;
        return CharacterDocument.Create(Guid.NewGuid(), now, now, CharacterPose.Combat, CharacterAppearance.Default, sheet).Value!;
    }

    [Fact]
    public async Task SaveLoadListDelete_PersistsIndividualCharactersAtomically()
    {
        var repo = new JsonCharacterRepository();
        var doc = CreateSample("Helena");

        var save = await repo.SaveAsync(_tempDir, doc);
        Assert.True(save.IsSuccess);

        var filePath = Path.Combine(_tempDir, "characters", $"{doc.Id:D}.json");
        Assert.True(File.Exists(filePath));

        var loaded = await repo.LoadAsync(_tempDir, doc.Id);
        Assert.True(loaded.IsSuccess);
        Assert.Equal(doc, loaded.Value);

        var listed = await repo.ListAsync(_tempDir);
        Assert.True(listed.IsSuccess);
        Assert.Single(listed.Value!.Characters);
        Assert.Empty(listed.Value.Warnings);

        var deleted = await repo.DeleteAsync(_tempDir, doc.Id);
        Assert.True(deleted.IsSuccess);
        Assert.False(File.Exists(filePath));
    }

    [Fact]
    public async Task ListAsync_IsolatesCorruptedFileWithoutModifyingIt_AndReportsCount()
    {
        var repo = new JsonCharacterRepository();
        var valid = CreateSample("Marcus");
        await repo.SaveAsync(_tempDir, valid);

        var badPath = Path.Combine(_tempDir, "characters", "bad.json");
        File.WriteAllText(badPath, "{ broken json");

        var listed = await repo.ListAsync(_tempDir);
        Assert.True(listed.IsSuccess);
        Assert.Single(listed.Value!.Characters);
        Assert.Equal("Marcus", listed.Value.Characters[0].Sheet.Name);
        Assert.Contains(listed.Value.Warnings, w => w.Code == WarningCode.SomeCharactersCorrupted && w.Params?["count"] == "1");
        Assert.Equal("{ broken json", File.ReadAllText(badPath));
    }

    public void Dispose()
    {
        if (Directory.Exists(_tempDir))
        {
            Directory.Delete(_tempDir, recursive: true);
        }
    }
}
