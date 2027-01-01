using RpgForge.Application.Abstractions;
using RpgForge.Application.Commands;
using RpgForge.Application.Services;
using RpgForge.Domain.Characters;
using RpgForge.Domain.Common;
using RpgForge.Domain.Projects;
using RpgForge.Domain.Scenes;
using Xunit;

namespace RpgForge.Application.Tests;

public sealed class SceneEditorServiceTests
{
    private static readonly DateTimeOffset T0 = new(2027, 1, 1, 12, 0, 0, TimeSpan.Zero);

    private sealed class FakeClock : IClock
    {
        public DateTimeOffset UtcNow { get; set; } = T0;
    }

    private sealed class SpyProjectRepo : IProjectRepository
    {
        public int SaveCalls { get; private set; }
        public bool FailSave { get; set; }
        public ProjectDocument? LastSaved { get; private set; }

        public Task<Result> CreateAsync(ProjectDocument document, string directoryPath, CancellationToken cancellationToken = default) => Task.FromResult(Result.Success());
        public Task<Result<OpenProjectResult>> LoadAsync(string directoryPath, CancellationToken cancellationToken = default) => throw new NotSupportedException();
        public Task<Result> SaveAsync(ProjectDocument document, string directoryPath, CancellationToken cancellationToken = default)
        {
            SaveCalls++;
            if (FailSave) return Task.FromResult(Result.Failure(ErrorCode.SaveFailedPermission));
            LastSaved = document;
            return Task.FromResult(Result.Success());
        }
    }

    private sealed class SpySceneRepo : ISceneRepository
    {
        public int SaveCalls { get; private set; }
        public bool FailSave { get; set; }
        public SceneDocument? LastSaved { get; private set; }

        public Task<Result<SceneListResult>> ListAsync(string projectDirectory, CancellationToken cancellationToken = default) => throw new NotSupportedException();
        public Task<Result<SceneDocument>> LoadAsync(string projectDirectory, Guid sceneId, CancellationToken cancellationToken = default) => throw new NotSupportedException();
        public Task<Result> SaveAsync(string projectDirectory, SceneDocument document, CancellationToken cancellationToken = default)
        {
            SaveCalls++;
            if (FailSave) return Task.FromResult(Result.Failure(ErrorCode.SaveFailedIo));
            LastSaved = document;
            return Task.FromResult(Result.Success());
        }
        public Task<Result> DeleteAsync(string projectDirectory, Guid sceneId, CancellationToken cancellationToken = default) => Task.FromResult(Result.Success());
    }

    private sealed class FakeWorkspace : IProjectWorkspaceService
    {
        public WorkspaceState CurrentState { get; private set; }
        public CharacterDocument? MigratedInMemoryCharacter => null;
        public event EventHandler<WorkspaceState>? StateChanged { add { } remove { } }

        public FakeWorkspace(ProjectDocument proj)
        {
            CurrentState = new WorkspaceState(WorkspaceMode.EditorClean, proj, "C:\\proj", false, Array.Empty<AppWarning>());
        }

        public Task<Result<OpenProjectResult>> CreateProjectAsync(string rawName, string parentDirectory, CancellationToken cancellationToken = default) => throw new NotSupportedException();
        public Task<Result<OpenProjectResult>> OpenProjectAsync(string directoryPath, CancellationToken cancellationToken = default) => throw new NotSupportedException();
        public void UpdateProjectDocument(ProjectDocument updatedProject) => CurrentState = CurrentState with { CurrentProject = updatedProject };
        public void SetDirtyState(bool isDirty, WorkspaceMode? modeOverride = null) => CurrentState = CurrentState with { IsDirty = isDirty, Mode = modeOverride ?? CurrentState.Mode };
        public void ClearWarnings() { }
        public void AddWarnings(IEnumerable<AppWarning> warnings) { }
        public void CloseProject() { }
    }

    [Fact]
    public async Task SaveAsync_SavesConditionallyAndHandlesPartialFailure()
    {
        var proj = ProjectDocument.Create(Guid.NewGuid(), ProjectName.Create("Proj").Value!, T0, T0, VisualProfile.Clean).Value!;
        var f0 = FloorDefinition.Create(Guid.NewGuid(), 0, "Térreo").Value!;
        var scene = SceneDocument.Create(Guid.NewGuid(), "Cena", T0, T0, BasePlaneConfig.Default, AtmosphereConfig.FromPreset(AtmospherePreset.Day), [f0]).Value!;

        var projRepo = new SpyProjectRepo { FailSave = true };
        var sceneRepo = new SpySceneRepo();
        var svc = new SceneEditorService(new FakeWorkspace(proj), projRepo, sceneRepo, new FakeClock());
        svc.OpenScene(scene, proj);

        // Edit both scene and visual profile. Profile stays outside Undo/Redo.
        Assert.True(svc.ApplyCommand(new RenameSceneCommand(Guid.NewGuid(), T0, null, proj.Id, scene.Id, "Cena Nova")).IsSuccess);
        Assert.True(svc.ApplyCommand(new SetVisualProfileCommand(Guid.NewGuid(), T0, null, proj.Id, VisualProfile.PsxSoft)).IsSuccess);
        Assert.True(svc.Undo());
        Assert.Equal("Cena", svc.CurrentState.CurrentScene!.Name);
        Assert.Equal(VisualProfile.PsxSoft, svc.CurrentState.CurrentVisualProfile);
        Assert.True(svc.Redo());

        // Partial failure: scene saves, project save fails -> scene checkpoint updated, visual profile remains dirty.
        var firstSave = await svc.SaveAsync();
        Assert.False(firstSave.IsSuccess);
        Assert.Equal(ErrorCode.SaveFailedPermission, firstSave.Error!.Code);
        Assert.Equal(1, sceneRepo.SaveCalls);
        Assert.Equal(1, projRepo.SaveCalls);
        Assert.True(svc.CurrentState.IsDirty);

        // Retry after fixing permission: scene is NOT rewritten unnecessarily, only project is saved.
        projRepo.FailSave = false;
        var secondSave = await svc.SaveAsync();
        Assert.True(secondSave.IsSuccess);
        Assert.Equal(1, sceneRepo.SaveCalls);
        Assert.Equal(2, projRepo.SaveCalls);
        Assert.False(svc.CurrentState.IsDirty);
    }

    [Fact]
    public void DiscardUnsavedChanges_RevertsToLastSavedWithoutDeletingScene()
    {
        var proj = ProjectDocument.Create(Guid.NewGuid(), ProjectName.Create("Proj").Value!, T0, T0, VisualProfile.Clean).Value!;
        var f0 = FloorDefinition.Create(Guid.NewGuid(), 0, "Térreo").Value!;
        var scene = SceneDocument.Create(Guid.NewGuid(), "Recém-Criado", T0, T0, BasePlaneConfig.Default, AtmosphereConfig.FromPreset(AtmospherePreset.Day), [f0]).Value!;

        var svc = new SceneEditorService(new FakeWorkspace(proj), new SpyProjectRepo(), new SpySceneRepo(), new FakeClock());
        svc.OpenScene(scene, proj);

        Assert.True(svc.ApplyCommand(new RenameSceneCommand(Guid.NewGuid(), T0, null, proj.Id, scene.Id, "Alterado")).IsSuccess);
        Assert.True(svc.ApplyCommand(new SetVisualProfileCommand(Guid.NewGuid(), T0, null, proj.Id, VisualProfile.PsxClassic)).IsSuccess);
        Assert.True(svc.CurrentState.IsDirty);

        svc.DiscardUnsavedChanges();
        Assert.NotNull(svc.CurrentState.CurrentScene);
        Assert.Equal("Recém-Criado", svc.CurrentState.CurrentScene!.Name);
        Assert.Equal(VisualProfile.Clean, svc.CurrentState.CurrentVisualProfile);
        Assert.False(svc.CurrentState.IsDirty);
    }
}
