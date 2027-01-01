using RpgForge.Application.Abstractions;
using RpgForge.Application.Services;
using RpgForge.Domain.Characters;
using RpgForge.Domain.Common;
using RpgForge.Domain.Projects;
using RpgForge.Domain.Scenes;
using RpgForge.Domain.Sessions;
using Xunit;

namespace RpgForge.Application.Tests;

public sealed class SessionGalleryServiceTests
{
    private sealed class FakeClock(DateTimeOffset start) : IClock
    {
        public DateTimeOffset UtcNow { get; set; } = start;
    }

    private sealed class FakeIds : IIdGenerator
    {
        public Guid NewId() => Guid.NewGuid();
    }

    private sealed class FakeWorkspace(string? dir) : IProjectWorkspaceService
    {
        public WorkspaceState CurrentState { get; private set; } = new(
            WorkspaceMode.Gallery,
            ProjectDocument.Create(Guid.NewGuid(), ProjectName.Create("Projeto").Value!, DateTimeOffset.UtcNow, DateTimeOffset.UtcNow, VisualProfile.Clean).Value!,
            dir,
            false,
            Array.Empty<AppWarning>());
        public CharacterDocument? MigratedInMemoryCharacter => null;
        public event EventHandler<WorkspaceState>? StateChanged;
        public Task<Result<OpenProjectResult>> CreateProjectAsync(string rawName, string parentDirectory, CancellationToken cancellationToken = default) => throw new NotImplementedException();
        public Task<Result<OpenProjectResult>> OpenProjectAsync(string directoryPath, CancellationToken cancellationToken = default) => throw new NotImplementedException();
        public void UpdateProjectDocument(ProjectDocument updatedProject) => StateChanged?.Invoke(this, CurrentState);
        public void SetDirtyState(bool isDirty, WorkspaceMode? modeOverride = null) { }
        public void ClearWarnings() { }
        public void AddWarnings(IEnumerable<AppWarning> warnings) { }
        public void CloseProject() { }
    }

    private sealed class FakeSceneRepo(List<SceneDocument> scenes) : ISceneRepository
    {
        public Task<Result<SceneListResult>> ListAsync(string projectDirectory, CancellationToken cancellationToken = default) =>
            Task.FromResult(Result<SceneListResult>.Success(new SceneListResult(scenes, Array.Empty<AppWarning>())));
        public Task<Result<SceneDocument>> LoadAsync(string projectDirectory, Guid sceneId, CancellationToken cancellationToken = default)
        {
            var found = scenes.FirstOrDefault(s => s.Id == sceneId);
            return Task.FromResult(found is null ? Result<SceneDocument>.Failure(ErrorCode.SceneNotFound) : Result<SceneDocument>.Success(found));
        }
        public Task<Result> SaveAsync(string projectDirectory, SceneDocument document, CancellationToken cancellationToken = default) => throw new NotImplementedException();
        public Task<Result> DeleteAsync(string projectDirectory, Guid sceneId, CancellationToken cancellationToken = default) => throw new NotImplementedException();
    }

    private sealed class FakeSessionRepo : ISessionRepository
    {
        public Dictionary<Guid, SessionDocument> Store { get; } = new();
        public List<AppWarning> ListWarnings { get; } = new();
        public IReadOnlyDictionary<Guid, string> AvailableScenes { get; set; } = new Dictionary<Guid, string>();

        public Task<Result<SessionListResult>> ListAsync(string projectDirectory, CancellationToken cancellationToken = default)
        {
            var list = Store.Values.Select(d => d.ToSummary(AvailableScenes)).ToArray();
            return Task.FromResult(Result<SessionListResult>.Success(new SessionListResult(list, ListWarnings.ToArray())));
        }

        public Task<Result<SessionDocument>> LoadAsync(string projectDirectory, Guid sessionId, CancellationToken cancellationToken = default) =>
            Task.FromResult(Store.TryGetValue(sessionId, out var d)
                ? Result<SessionDocument>.Success(d)
                : Result<SessionDocument>.Failure(ErrorCode.SessionNotFound));

        public Task<Result> SaveAsync(string projectDirectory, SessionDocument document, CancellationToken cancellationToken = default)
        {
            Store[document.Id] = document;
            return Task.FromResult(Result.Success());
        }

        public Task<Result> DeleteAsync(string projectDirectory, Guid sessionId, CancellationToken cancellationToken = default) =>
            Task.FromResult(Store.Remove(sessionId) ? Result.Success() : Result.Failure(ErrorCode.SessionNotFound));
    }

    private static SceneDocument MakeScene(string name)
    {
        var floor = FloorDefinition.Create(Guid.NewGuid(), 0, "Térreo", FloorDefinition.DefaultHeightMeters).Value!;
        return SceneDocument.Create(Guid.NewGuid(), name, DateTimeOffset.UtcNow, DateTimeOffset.UtcNow,
            BasePlaneConfig.FromStarter(SceneStarterTemplate.OpenTerrain), AtmosphereConfig.FromPreset(AtmospherePreset.Day), [floor]).Value!;
    }

    [Fact]
    public async Task CreateAsync_WhenNoScenesExist_ReturnsSessionRequiresScene()
    {
        var service = new SessionGalleryService(new FakeWorkspace("C:/proj"), new FakeSessionRepo(), new FakeSceneRepo([]), new FakeClock(DateTimeOffset.UtcNow), new FakeIds());
        var res = await service.CreateAsync("Sessão 01", Guid.NewGuid());
        Assert.False(res.IsSuccess);
        Assert.Equal(ErrorCode.SessionRequiresScene, res.Error!.Code);
    }

    [Fact]
    public async Task CreateDuplicateFilterDelete_AndWarnings_WorkProperly()
    {
        var scene = MakeScene("Taverna");
        var clock = new FakeClock(new DateTimeOffset(2027, 1, 1, 10, 0, 0, TimeSpan.Zero));
        var sessionRepo = new FakeSessionRepo { AvailableScenes = new Dictionary<Guid, string> { [scene.Id] = scene.Name } };
        sessionRepo.ListWarnings.Add(new AppWarning(WarningCode.SomeSessionsCorrupted));

        var service = new SessionGalleryService(new FakeWorkspace("C:/proj"), sessionRepo, new FakeSceneRepo([scene]), clock, new FakeIds());

        var s1 = (await service.CreateAsync("Beta", scene.Id)).Value!;
        clock.UtcNow = clock.UtcNow.AddMinutes(5);
        var s2 = (await service.CreateAsync("Alfa", scene.Id)).Value!;
        var copy = (await service.DuplicateAsync(s2.Id, "Cópia")).Value!;

        Assert.Equal("Alfa (Cópia)", copy.Name);
        Assert.NotEqual(s2.Id, copy.Id);

        var refreshed = await service.RefreshAsync();
        Assert.True(refreshed.IsSuccess);
        Assert.Single(service.ActiveWarnings);
        Assert.Equal(WarningCode.SomeSessionsCorrupted, service.ActiveWarnings[0].Code);
        Assert.Equal("Alfa", service.CurrentSummaries[0].Name);

        Assert.Single(service.Filter("beta"));
        Assert.True((await service.DeleteAsync(s1.Id)).IsSuccess);
        Assert.Equal(2, service.CurrentSummaries.Count);
    }

    [Fact]
    public async Task RefreshAsync_FlagsSessionWithDeletedBaseScene()
    {
        var missingSceneId = Guid.NewGuid();
        var sessionRepo = new FakeSessionRepo { AvailableScenes = new Dictionary<Guid, string>() };
        var session = SessionDocument.Create(Guid.NewGuid(), "Órfã", DateTimeOffset.UtcNow, DateTimeOffset.UtcNow, missingSceneId, "Cripta Antiga").Value!;
        sessionRepo.Store[session.Id] = session;

        var service = new SessionGalleryService(new FakeWorkspace("C:/proj"), sessionRepo, new FakeSceneRepo([]), new FakeClock(DateTimeOffset.UtcNow), new FakeIds());
        var res = await service.RefreshAsync();

        Assert.True(res.IsSuccess);
        var summary = Assert.Single(res.Value!);
        Assert.True(summary.IsActiveSceneMissing);
        Assert.Equal("Cripta Antiga", summary.ActiveSceneName);
    }
}
