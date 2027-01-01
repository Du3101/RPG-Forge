using RpgForge.Application.Abstractions;
using RpgForge.Application.Services;
using RpgForge.Domain.Assets;
using RpgForge.Domain.Characters;
using RpgForge.Domain.Common;
using RpgForge.Domain.Projects;
using RpgForge.Domain.Scenes;
using Xunit;

namespace RpgForge.Application.Tests;

public sealed class SceneGalleryServiceTests
{
    private sealed class FakeClock : IClock
    {
        public DateTimeOffset UtcNow { get; set; } = new(2027, 1, 1, 12, 0, 0, TimeSpan.Zero);
    }

    private sealed class FakeIds : IIdGenerator
    {
        public Guid NewId() => Guid.NewGuid();
    }

    private sealed class InMemorySceneRepo : ISceneRepository
    {
        public Dictionary<Guid, SceneDocument> Store { get; } = [];
        public bool FailWrites { get; set; }

        public Task<Result<SceneListResult>> ListAsync(string projectDirectory, CancellationToken cancellationToken = default) =>
            Task.FromResult(Result<SceneListResult>.Success(new SceneListResult(Store.Values.ToArray(), Array.Empty<AppWarning>())));

        public Task<Result<SceneDocument>> LoadAsync(string projectDirectory, Guid sceneId, CancellationToken cancellationToken = default) =>
            Task.FromResult(Store.TryGetValue(sceneId, out var d)
                ? Result<SceneDocument>.Success(d)
                : Result<SceneDocument>.Failure(ErrorCode.SceneNotFound));

        public Task<Result> SaveAsync(string projectDirectory, SceneDocument document, CancellationToken cancellationToken = default)
        {
            if (FailWrites) return Task.FromResult(Result.Failure(ErrorCode.SaveFailedPermission));
            Store[document.Id] = document;
            return Task.FromResult(Result.Success());
        }

        public Task<Result> DeleteAsync(string projectDirectory, Guid sceneId, CancellationToken cancellationToken = default)
        {
            if (FailWrites) return Task.FromResult(Result.Failure(ErrorCode.SaveFailedPermission));
            return Task.FromResult(Store.Remove(sceneId) ? Result.Success() : Result.Failure(ErrorCode.SceneNotFound));
        }
    }

    private sealed class FakeWorkspace : IProjectWorkspaceService
    {
        public WorkspaceState CurrentState { get; set; }
        public CharacterDocument? MigratedInMemoryCharacter => null;
        public event EventHandler<WorkspaceState>? StateChanged { add { } remove { } }

        public FakeWorkspace(bool readOnly = false)
        {
            var proj = ProjectDocument.Create(Guid.NewGuid(), ProjectName.Create("Projeto").Value!, DateTimeOffset.UtcNow, DateTimeOffset.UtcNow, VisualProfile.Clean).Value!;
            CurrentState = new WorkspaceState(WorkspaceMode.Gallery, proj, "C:\\proj", false, Array.Empty<AppWarning>(), null, readOnly);
        }

        public Task<Result<OpenProjectResult>> CreateProjectAsync(string rawName, string parentDirectory, CancellationToken cancellationToken = default) => throw new NotSupportedException();
        public Task<Result<OpenProjectResult>> OpenProjectAsync(string directoryPath, CancellationToken cancellationToken = default) => throw new NotSupportedException();
        public void UpdateProjectDocument(ProjectDocument updatedProject) { }
        public void SetDirtyState(bool isDirty, WorkspaceMode? modeOverride = null) { }
        public void ClearWarnings() { }
        public void AddWarnings(IEnumerable<AppWarning> warnings) { }
        public void CloseProject() { }
    }

    private sealed class FakeCatalog : IAssetCatalog
    {
        private readonly bool _hasStoneFloor;
        public FakeCatalog(bool hasStoneFloor) => _hasStoneFloor = hasStoneFloor;

        public AssetDefinition? FindById(string assetId) =>
            _hasStoneFloor && assetId == BasePlaneConfig.CleanIndoorFloorAssetId
                ? new AssetDefinition(assetId, "k", AssetCategory.SceneStructure, ["medieval"], "floor", [], null, "models/x.glb", null, "CC0-1.0", "Forge")
                : null;

        public IReadOnlyList<AssetDefinition> GetSilhouettes() => [];
        public IReadOnlyList<AssetDefinition> GetHeads(string silhouetteId) => [];
        public IReadOnlyList<AssetDefinition> GetFaceLayers(FaceLayerCategory category) => [];
        public IReadOnlyList<AssetDefinition> GetSegments(ModularSlot slot, string silhouetteId) => [];
        public IReadOnlyList<AssetDefinition> GetAccessories(string silhouetteId, AccessorySlot? slot = null) => [];
        public IReadOnlyList<AppearancePresetDefinition> GetPresets() => [];
        public IReadOnlyList<AssetDefinition> SearchAssets(AssetCategory? category = null, string? slot = null, string? silhouetteId = null, IReadOnlyCollection<string>? settingTags = null, string? query = null, Func<string, string>? labelResolver = null) => [];
        public string? ResolveModelPath(string assetId, string silhouetteId) => null;
        public string? ResolveTexturePath(string assetId) => null;
        public string? ResolvePackRoot(string assetId) => null;
    }

    [Fact]
    public async Task Create_OpenTerrainAndCleanIndoorBase_UseExpectedTemplatesAndFallback()
    {
        var clock = new FakeClock();
        var repo = new InMemorySceneRepo();
        var svc = new SceneGalleryService(new FakeWorkspace(), repo, new FakeCatalog(hasStoneFloor: true), clock, new FakeIds());

        var open = await svc.CreateAsync("Estrada", SceneStarterTemplate.OpenTerrain);
        Assert.True(open.IsSuccess);
        Assert.Equal(BasePlaneSurface.Grass, open.Value!.BasePlane.Surface);
        Assert.Empty(open.Value.Objects);

        clock.UtcNow = clock.UtcNow.AddMinutes(2);
        var indoor = await svc.CreateAsync("Taverna", SceneStarterTemplate.CleanIndoorBase);
        Assert.True(indoor.IsSuccess);
        Assert.Equal(BasePlaneSurface.NeutralGrid, indoor.Value!.BasePlane.Surface);
        Assert.Equal(AtmospherePreset.DarkInterior, indoor.Value.Atmosphere.Preset);
        Assert.Equal(9, indoor.Value.Objects.Count);

        var svcNoAsset = new SceneGalleryService(new FakeWorkspace(), repo, new FakeCatalog(hasStoneFloor: false), clock, new FakeIds());
        var fallbackIndoor = await svcNoAsset.CreateAsync("Vazio Interno", SceneStarterTemplate.CleanIndoorBase);
        Assert.True(fallbackIndoor.IsSuccess);
        Assert.Empty(fallbackIndoor.Value!.Objects);
    }

    [Fact]
    public async Task OrderingSearchDuplicateAndDelete_WorkAsSpecified()
    {
        var clock = new FakeClock();
        var repo = new InMemorySceneRepo();
        var svc = new SceneGalleryService(new FakeWorkspace(), repo, new FakeCatalog(true), clock, new FakeIds());

        var s1 = (await svc.CreateAsync("Alpha", SceneStarterTemplate.OpenTerrain)).Value!;
        clock.UtcNow = clock.UtcNow.AddMinutes(1);
        var s2 = (await svc.CreateAsync("Beta", SceneStarterTemplate.OpenTerrain)).Value!;
        Assert.Equal(["Beta", "Alpha"], svc.CurrentSummaries.Select(s => s.Name).ToArray());

        Assert.Single(svc.Filter("alp"));
        Assert.Equal(2, svc.Filter("").Count);

        clock.UtcNow = clock.UtcNow.AddMinutes(1);
        var dup1 = await svc.DuplicateAsync(s1.Id, "Cópia");
        Assert.True(dup1.IsSuccess);
        Assert.Equal("Alpha (Cópia)", dup1.Value!.Name);
        Assert.NotEqual(s1.Id, dup1.Value.Id);

        var dup2 = await svc.DuplicateAsync(dup1.Value.Id, "Cópia");
        Assert.True(dup2.IsSuccess);
        Assert.Equal("Alpha (Cópia 2)", dup2.Value!.Name);

        Assert.True((await svc.DeleteAsync(s2.Id)).IsSuccess);
        Assert.Equal(3, svc.CurrentSummaries.Count);
    }

    [Fact]
    public async Task ValidationAndReadOnlyProject_ReturnExpectedErrors()
    {
        var svc = new SceneGalleryService(new FakeWorkspace(readOnly: false), new InMemorySceneRepo(), new FakeCatalog(true), new FakeClock(), new FakeIds());
        Assert.Equal(ErrorCode.SceneNameEmpty, (await svc.CreateAsync("   ", SceneStarterTemplate.OpenTerrain)).Error!.Code);
        Assert.Equal(ErrorCode.SceneNameTooLong, (await svc.CreateAsync(new string('X', 81), SceneStarterTemplate.OpenTerrain)).Error!.Code);

        var roSvc = new SceneGalleryService(new FakeWorkspace(readOnly: true), new InMemorySceneRepo(), new FakeCatalog(true), new FakeClock(), new FakeIds());
        Assert.Equal(ErrorCode.SaveFailedPermission, (await roSvc.CreateAsync("Ok", SceneStarterTemplate.OpenTerrain)).Error!.Code);
    }
}
