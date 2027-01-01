using System.Diagnostics;
using RpgForge.Domain.Common;
using RpgForge.Domain.Dice;
using RpgForge.Domain.Projects;
using RpgForge.Domain.Scenes;
using RpgForge.Domain.Sessions;
using RpgForge.Infrastructure.Persistence;
using Xunit;

namespace RpgForge.Infrastructure.Tests;

public sealed class JsonSessionRepositoryTests : IDisposable
{
    private readonly string _tempDir;
    private readonly JsonSessionRepository _sessionRepo = new();
    private readonly JsonSceneRepository _sceneRepo = new();
    private static readonly DateTimeOffset Now = new(2027, 1, 1, 10, 0, 0, TimeSpan.Zero);

    public JsonSessionRepositoryTests()
    {
        _tempDir = Path.Combine(Path.GetTempPath(), $"rpgforge_m3_test_{Guid.NewGuid():N}");
        Directory.CreateDirectory(_tempDir);
    }

    public void Dispose()
    {
        if (Directory.Exists(_tempDir))
        {
            Directory.Delete(_tempDir, recursive: true);
        }
    }

    [Fact]
    public async Task SaveLoadBackupAndSceneNonMutation_RemainByteIdentical()
    {
        var floor = FloorDefinition.Create(Guid.NewGuid(), 0, "Térreo", 3.0f).Value!;
        var scene = SceneDocument.Create(Guid.NewGuid(), "Taverna", Now, Now, BasePlaneConfig.FromStarter(SceneStarterTemplate.OpenTerrain), AtmosphereConfig.FromPreset(AtmospherePreset.Day), [floor]).Value!;
        Assert.True((await _sceneRepo.SaveAsync(_tempDir, scene)).IsSuccess);
        var scenePath = Path.Combine(_tempDir, "scenes", $"{scene.Id:D}.json");
        var originalSceneBytes = await File.ReadAllBytesAsync(scenePath);

        var bar = TokenTrackerBar.Create(Guid.NewGuid(), "PV", 22, 30, true).Value!;
        var tok = SessionToken.Create(Guid.NewGuid(), SessionTokenSourceKind.InternalCreature, "goblin", "Goblin", floor.Id, new Vec3Value(1.5f, 0, -2.5f), 90f, 1.1f, trackerBars: [bar], conditions: ["Ferido"]).Value!;
        var ov = SessionSceneOverrides.Empty
            .WithDoorState(Guid.NewGuid(), true)
            .WithAtmosphereOverride(AtmosphereConfig.FromPreset(AtmospherePreset.Night));
        var roll = new DiceRollResult(Guid.NewGuid(), Now, null, "1d20 + 5 Ataque", "1d20 + 5", "Ataque",
            [new DiceGroupRollResult("1d20", 1, 20, DiceSelectionMode.None, 0, [new IndividualDieRoll(0, 17, 20, true, false, false)], 17)], 22, "[17] + 5");

        var session = SessionDocument.Create(Guid.NewGuid(), "Sessão 01", Now, Now, scene.Id, scene.Name, [tok], ov,
            TacticalGridConfig.Create(true, 1.5f, 0.5f, true).Value!, TokenHudDensityMode.SelectedOrActiveTurn,
            InitiativeTrackerState.Empty.AddEntry(InitiativeEntry.Create(Guid.NewGuid(), tok.Id, "Goblin", 12, "Alta").Value!),
            [roll]).Value!;

        Assert.True((await _sessionRepo.SaveAsync(_tempDir, session)).IsSuccess);
        Assert.True((await _sessionRepo.SaveAsync(_tempDir, session.WithName("Sessão 01 Atualizada"))).IsSuccess);
        Assert.True(File.Exists(Path.Combine(_tempDir, "sessions", $"{session.Id:D}.json.bak")));

        var loaded = await _sessionRepo.LoadAsync(_tempDir, session.Id);
        Assert.True(loaded.IsSuccess);
        Assert.Equal("Sessão 01 Atualizada", loaded.Value!.Name);
        Assert.Single(loaded.Value.Tokens);
        Assert.Single(loaded.Value.DiceHistory);
        Assert.Equal(TokenHudDensityMode.SelectedOrActiveTurn, loaded.Value.HudDensityMode);
        Assert.Equal(AtmospherePreset.Night, loaded.Value.SceneOverrides.AtmosphereOverride!.Preset);

        var afterSceneBytes = await File.ReadAllBytesAsync(scenePath);
        Assert.Equal(originalSceneBytes, afterSceneBytes);
    }

    [Fact]
    public async Task ListAsync_IsolatesCorruptedFiles_AndSupportsM0ToM2ProjectsWithoutSessionsFolder()
    {
        var emptyList = await _sessionRepo.ListAsync(_tempDir);
        Assert.True(emptyList.IsSuccess);
        Assert.Empty(emptyList.Value!.Sessions);

        var floor = FloorDefinition.Create(Guid.NewGuid(), 0, "Térreo", 3.0f).Value!;
        var scene = SceneDocument.Create(Guid.NewGuid(), "Cena", Now, Now, BasePlaneConfig.FromStarter(SceneStarterTemplate.OpenTerrain), AtmosphereConfig.FromPreset(AtmospherePreset.Day), [floor]).Value!;
        var valid = SessionDocument.Create(Guid.NewGuid(), "Válida", Now, Now, scene.Id, scene.Name).Value!;
        await _sessionRepo.SaveAsync(_tempDir, valid);
        await File.WriteAllTextAsync(Path.Combine(_tempDir, "sessions", $"{Guid.NewGuid():D}.json"), "{corrompido");

        var list = await _sessionRepo.ListAsync(_tempDir);
        Assert.True(list.IsSuccess);
        Assert.Single(list.Value!.Sessions);
        Assert.Contains(list.Value.Warnings, w => w.Code == WarningCode.SomeSessionsCorrupted);
    }

    [Fact]
    public async Task PerformanceBenchmark_10SessionsPlus500Objects20Tokens_LoadsUnder3Seconds()
    {
        var floor = FloorDefinition.Create(Guid.NewGuid(), 0, "Térreo", 3.0f).Value!;
        var objects = Enumerable.Range(0, 500)
            .Select(i => SceneObject.Create(
                Guid.NewGuid(),
                SceneAssetSource.InternalCatalog,
                "core.m2.urban.wall_1",
                null,
                floor.Id,
                null,
                SceneTransform.Create(new Vec3Value((i % 25) - 12, 0, (i / 25) - 10), 0, 1).Value!).Value!)
            .ToArray();
        var bigScene = SceneDocument.Create(Guid.NewGuid(), "Grande", Now, Now, BasePlaneConfig.FromStarter(SceneStarterTemplate.OpenTerrain), AtmosphereConfig.FromPreset(AtmospherePreset.Day), [floor], objects).Value!;
        await _sceneRepo.SaveAsync(_tempDir, bigScene);

        SessionDocument? heavySession = null;
        for (var s = 0; s < 10; s++)
        {
            var tokens = Enumerable.Range(0, 20)
                .Select(i => SessionToken.Create(Guid.NewGuid(), SessionTokenSourceKind.InternalCreature, "creature.goblin", $"T{i}", floor.Id, new Vec3Value((i % 5) * 1.5f, 0, (i / 5) * 1.5f)).Value!)
                .ToArray();
            var doc = SessionDocument.Create(Guid.NewGuid(), $"Sessão {s}", Now, Now.AddMinutes(s), bigScene.Id, bigScene.Name, tokens).Value!;
            await _sessionRepo.SaveAsync(_tempDir, doc);
            heavySession = doc;
        }

        var sw = Stopwatch.StartNew();
        var list = await _sessionRepo.ListAsync(_tempDir);
        var loadedScene = await _sceneRepo.LoadAsync(_tempDir, bigScene.Id);
        var loadedSession = await _sessionRepo.LoadAsync(_tempDir, heavySession!.Id);
        sw.Stop();

        Assert.True(list.IsSuccess);
        Assert.Equal(10, list.Value!.Sessions.Count);
        Assert.True(loadedScene.IsSuccess);
        Assert.Equal(500, loadedScene.Value!.Objects.Count);
        Assert.True(loadedSession.IsSuccess);
        Assert.Equal(20, loadedSession.Value!.Tokens.Count);
        Assert.True(sw.Elapsed < TimeSpan.FromSeconds(3), $"Expected < 3s, got {sw.Elapsed.TotalMilliseconds:0} ms");
    }
}
