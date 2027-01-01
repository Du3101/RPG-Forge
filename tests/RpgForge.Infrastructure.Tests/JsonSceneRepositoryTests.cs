using System.Diagnostics;
using RpgForge.Domain.Scenes;
using RpgForge.Infrastructure.Persistence;
using Xunit;

namespace RpgForge.Infrastructure.Tests;

public sealed class JsonSceneRepositoryTests : IDisposable
{
    private readonly string _tempDir;
    private readonly JsonSceneRepository _repo = new();
    private static readonly DateTimeOffset T0 = new(2027, 1, 1, 12, 0, 0, TimeSpan.Zero);

    public JsonSceneRepositoryTests()
    {
        _tempDir = Path.Combine(Path.GetTempPath(), $"rpgforge_scene_tests_{Guid.NewGuid():N}");
        Directory.CreateDirectory(_tempDir);
    }

    public void Dispose()
    {
        try { Directory.Delete(_tempDir, recursive: true); } catch { }
    }

    [Fact]
    public async Task SaveAndLoad_RoundTripsAllScenePropertiesAtomically()
    {
        var f0 = FloorDefinition.Create(Guid.NewGuid(), 0, "Térreo", 3.0f).Value!;
        var f1 = FloorDefinition.Create(Guid.NewGuid(), 1, "1º Andar", 3.5f).Value!;
        var grp = SceneObjectGroup.Create(Guid.NewGuid(), "Conjunto", f0.Id).Value!;
        var o1 = SceneObject.Create(Guid.NewGuid(), SceneAssetSource.InternalCatalog, "core.m2.door_wall.wood", "Porta", f0.Id, grp.Id, SceneTransform.Create(new Vec3Value(1f, 0f, 2f), 90f, 1.25f).Value!, true, new ObjectInteractiveState(DefaultDoorOpen: true)).Value!;
        var o2 = SceneObject.Create(Guid.NewGuid(), SceneAssetSource.InternalCatalog, "core.m2.light_fixture.torch", null, f0.Id, grp.Id, SceneTransform.Identity, true, new ObjectInteractiveState(DefaultLightOn: true), LightEmissionConfig.DefaultPoint.WithCastShadow(true)).Value!;
        var l1 = SceneLight.Create(Guid.NewGuid(), "Foco", f1.Id, new Vec3Value(2f, 2.5f, -1f), -45f, 180f, LightEmissionConfig.DefaultSpot).Value!;

        var doc = SceneDocument.Create(Guid.NewGuid(), "Taverna Teste", T0, T0.AddMinutes(5), BasePlaneConfig.Create(BasePlaneSize.Large50, BasePlaneSurface.UrbanAsphalt).Value!, AtmosphereConfig.FromPreset(AtmospherePreset.Dusk), [f0, f1], [o1, o2], [grp], [l1]).Value!;

        var save = await _repo.SaveAsync(_tempDir, doc);
        Assert.True(save.IsSuccess);

        var loaded = await _repo.LoadAsync(_tempDir, doc.Id);
        Assert.True(loaded.IsSuccess);
        Assert.True(doc.StructurallyEquals(loaded.Value!));
        Assert.Equal("Taverna Teste", loaded.Value!.Name);
        Assert.Equal(2, loaded.Value.Objects.Count);
        Assert.True(loaded.Value.Objects[0].InteractiveState?.DefaultDoorOpen);
        Assert.True(loaded.Value.Objects[1].LightEmission?.CastShadow);
    }

    [Fact]
    public async Task ListAsync_IsolatesCorruptedAndUnexpectedPropertyFiles()
    {
        var scenesDir = Path.Combine(_tempDir, "scenes");
        Directory.CreateDirectory(scenesDir);

        var valid = CreateSampleScene("Válido", 2);
        Assert.True((await _repo.SaveAsync(_tempDir, valid)).IsSuccess);

        var badJsonPath = Path.Combine(scenesDir, "broken.json");
        await File.WriteAllTextAsync(badJsonPath, "{ invalid json");

        var extraScene = CreateSampleScene("Extra", 1);
        Assert.True((await _repo.SaveAsync(_tempDir, extraScene)).IsSuccess);
        var extraPropPath = Path.Combine(scenesDir, $"{extraScene.Id:D}.json");
        var validJson = await File.ReadAllTextAsync(extraPropPath);
        await File.WriteAllTextAsync(extraPropPath, validJson.Replace("\"schemaVersion\": 1,", "\"schemaVersion\": 1, \"unexpected\": true,"));

        var list = await _repo.ListAsync(_tempDir);
        Assert.True(list.IsSuccess);
        Assert.Single(list.Value!.Scenes);
        Assert.Equal("Válido", list.Value.Scenes[0].Name);
        var warning = Assert.Single(list.Value.Warnings);
        Assert.Equal(Domain.Common.WarningCode.SomeScenesCorrupted, warning.Code);
        Assert.Equal("2", warning.Params!["count"]);
        Assert.True(File.Exists(badJsonPath));
    }

    [Fact]
    public async Task ListAsync_EmptyM0OrM1ProjectWithoutScenesFolder_ReturnsEmptyCleanly()
    {
        var list = await _repo.ListAsync(_tempDir);
        Assert.True(list.IsSuccess);
        Assert.Empty(list.Value!.Scenes);
        Assert.Empty(list.Value.Warnings);
    }

    [Fact]
    public async Task Benchmark_TenScenesAnd500ObjectScene_LoadsUnderThreeSeconds()
    {
        var large = CreateSampleScene("Grande 500", 500);
        Assert.True((await _repo.SaveAsync(_tempDir, large)).IsSuccess);

        for (var i = 0; i < 9; i++)
        {
            Assert.True((await _repo.SaveAsync(_tempDir, CreateSampleScene($"Cenário {i}", 15))).IsSuccess);
        }

        var sw = Stopwatch.StartNew();
        var list = await _repo.ListAsync(_tempDir);
        var reopened = await _repo.LoadAsync(_tempDir, large.Id);
        sw.Stop();

        Assert.True(list.IsSuccess && reopened.IsSuccess);
        Assert.Equal(10, list.Value!.Scenes.Count);
        Assert.Equal(500, reopened.Value!.Objects.Count);
        Assert.True(sw.ElapsedMilliseconds < 3000, $"Expected < 3000ms, got {sw.ElapsedMilliseconds}ms");
    }

    private static SceneDocument CreateSampleScene(string name, int objectCount)
    {
        var floor = FloorDefinition.Create(Guid.NewGuid(), 0, "Térreo").Value!;
        var objects = new List<SceneObject>(objectCount);
        for (var i = 0; i < objectCount; i++)
        {
            var tr = SceneTransform.Create(new Vec3Value((i % 25) * 2 - 24, 0f, (i / 25) * 2 - 20), (i % 4) * 90f, 1.0f).Value!;
            objects.Add(SceneObject.Create(Guid.NewGuid(), SceneAssetSource.InternalCatalog, "core.m2.floor.stone_slab", null, floor.Id, null, tr).Value!);
        }

        return SceneDocument.Create(Guid.NewGuid(), name, T0, T0, BasePlaneConfig.Default, AtmosphereConfig.FromPreset(AtmospherePreset.Day), [floor], objects).Value!;
    }
}
