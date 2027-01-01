using RpgForge.Application.Abstractions;
using RpgForge.Application.Commands;
using RpgForge.Application.Services;
using RpgForge.Domain.Characters;
using RpgForge.Domain.Common;
using RpgForge.Domain.Dice;
using RpgForge.Domain.Projects;
using RpgForge.Domain.Scenes;
using RpgForge.Domain.Sessions;
using Xunit;

namespace RpgForge.Application.Tests;

public sealed class SessionModeServiceTests
{
    private static readonly DateTimeOffset Now = new(2027, 1, 1, 14, 0, 0, TimeSpan.Zero);

    private sealed class FixedClock : IClock { public DateTimeOffset UtcNow { get; set; } = Now; }
    private sealed class SimpleIds : IIdGenerator { public Guid NewId() => Guid.NewGuid(); }
    private sealed class FixedRng : IDiceRandomSource { public int RollDie(int faces) => 10; }

    private sealed class FakeWorkspace : IProjectWorkspaceService
    {
        public WorkspaceState CurrentState { get; private set; } = new(
            WorkspaceMode.EditorClean,
            ProjectDocument.Create(Guid.NewGuid(), ProjectName.Create("Proj").Value!, Now, Now, VisualProfile.Clean).Value!,
            "C:/proj",
            false,
            Array.Empty<AppWarning>());
        public CharacterDocument? MigratedInMemoryCharacter => null;
        public event EventHandler<WorkspaceState>? StateChanged;
        public Task<Result<OpenProjectResult>> CreateProjectAsync(string rawName, string parentDirectory, CancellationToken cancellationToken = default) => throw new NotImplementedException();
        public Task<Result<OpenProjectResult>> OpenProjectAsync(string directoryPath, CancellationToken cancellationToken = default) => throw new NotImplementedException();
        public void UpdateProjectDocument(ProjectDocument updatedProject) { CurrentState = CurrentState with { CurrentProject = updatedProject }; StateChanged?.Invoke(this, CurrentState); }
        public void SetDirtyState(bool isDirty, WorkspaceMode? modeOverride = null) => CurrentState = CurrentState with { IsDirty = isDirty, Mode = modeOverride ?? CurrentState.Mode };
        public void ClearWarnings() { }
        public void AddWarnings(IEnumerable<AppWarning> warnings) { }
        public void CloseProject() { }
    }

    private sealed class ControllableProjectRepo : IProjectRepository
    {
        public bool FailNextSave { get; set; }
        public int SaveCalls { get; private set; }
        public Task<Result> CreateAsync(ProjectDocument document, string directoryPath, CancellationToken cancellationToken = default) => Task.FromResult(Result.Success());
        public Task<Result<OpenProjectResult>> LoadAsync(string directoryPath, CancellationToken cancellationToken = default) => throw new NotImplementedException();
        public Task<Result> SaveAsync(ProjectDocument document, string directoryPath, CancellationToken cancellationToken = default)
        {
            SaveCalls++;
            return Task.FromResult(FailNextSave ? Result.Failure(ErrorCode.SaveFailedIo) : Result.Success());
        }
    }

    private sealed class ControllableSessionRepo : ISessionRepository
    {
        public int SaveCalls { get; private set; }
        public SessionDocument? LastSaved { get; private set; }
        public Task<Result<SessionListResult>> ListAsync(string projectDirectory, CancellationToken cancellationToken = default) => throw new NotImplementedException();
        public Task<Result<SessionDocument>> LoadAsync(string projectDirectory, Guid sessionId, CancellationToken cancellationToken = default) => throw new NotImplementedException();
        public Task<Result> SaveAsync(string projectDirectory, SessionDocument document, CancellationToken cancellationToken = default)
        {
            SaveCalls++;
            LastSaved = document;
            return Task.FromResult(Result.Success());
        }
        public Task<Result> DeleteAsync(string projectDirectory, Guid sessionId, CancellationToken cancellationToken = default) => Task.FromResult(Result.Success());
    }

    [Fact]
    public void OpenSession_WithMissingBaseScene_EmitsWarningWithoutCrashing()
    {
        var proj = ProjectDocument.Create(Guid.NewGuid(), ProjectName.Create("Proj").Value!, Now, Now, VisualProfile.Clean).Value!;
        var session = SessionDocument.Create(Guid.NewGuid(), "Órfã", Now, Now, Guid.NewGuid(), "Sumiu").Value!;
        var svc = new SessionModeService(new FakeWorkspace(), new ControllableProjectRepo(), new ControllableSessionRepo(), new DiceRollerService(new FixedRng(), new FixedClock(), new SimpleIds()), new FixedClock(), new SimpleIds());

        svc.OpenSession(session, activeScene: null, proj);
        Assert.True(svc.CurrentState.IsActiveSceneMissing);
        Assert.Contains(svc.CurrentState.ActiveWarnings, w => w.Code == WarningCode.MissingSessionBaseScene);
    }

    [Fact]
    public void OpenSession_WithRemovedFloorToken_MovesToGroundFloorAndEmitsWarning()
    {
        var ground = FloorDefinition.Create(Guid.NewGuid(), 0, "Térreo", 3.0f).Value!;
        var scene = SceneDocument.Create(Guid.NewGuid(), "Cena", Now, Now, BasePlaneConfig.FromStarter(SceneStarterTemplate.OpenTerrain), AtmosphereConfig.FromPreset(AtmospherePreset.Day), [ground]).Value!;
        var removedFloorId = Guid.NewGuid();
        var tok = SessionToken.Create(Guid.NewGuid(), SessionTokenSourceKind.InternalCreature, "goblin", "Goblin", removedFloorId, new Vec3Value(3, 0, -2)).Value!;
        var session = SessionDocument.Create(Guid.NewGuid(), "Sessão", Now, Now, scene.Id, scene.Name, [tok]).Value!;
        var proj = ProjectDocument.Create(Guid.NewGuid(), ProjectName.Create("Proj").Value!, Now, Now, VisualProfile.Clean).Value!;

        var svc = new SessionModeService(new FakeWorkspace(), new ControllableProjectRepo(), new ControllableSessionRepo(), new DiceRollerService(new FixedRng(), new FixedClock(), new SimpleIds()), new FixedClock(), new SimpleIds());
        svc.OpenSession(session, scene, proj);

        Assert.Equal(ground.Id, svc.CurrentState.CurrentSession!.Tokens[0].FloorId);
        Assert.Contains(svc.CurrentState.ActiveWarnings, w => w.Code == WarningCode.SessionTokenFloorFallbackApplied);
    }

    [Fact]
    public async Task ConditionalSave_PartialFailureOnVisualProfile_PreservesSavedSessionState()
    {
        var ground = FloorDefinition.Create(Guid.NewGuid(), 0, "Térreo", 3.0f).Value!;
        var scene = SceneDocument.Create(Guid.NewGuid(), "Cena", Now, Now, BasePlaneConfig.FromStarter(SceneStarterTemplate.OpenTerrain), AtmosphereConfig.FromPreset(AtmospherePreset.Day), [ground]).Value!;
        var session = SessionDocument.Create(Guid.NewGuid(), "Sessão", Now, Now, scene.Id, scene.Name).Value!;
        var proj = ProjectDocument.Create(Guid.NewGuid(), ProjectName.Create("Proj").Value!, Now, Now, VisualProfile.Clean).Value!;

        var projRepo = new ControllableProjectRepo { FailNextSave = true };
        var sessionRepo = new ControllableSessionRepo();
        var svc = new SessionModeService(new FakeWorkspace(), projRepo, sessionRepo, new DiceRollerService(new FixedRng(), new FixedClock(), new SimpleIds()), new FixedClock(), new SimpleIds());
        svc.OpenSession(session, scene, proj);

        svc.ApplyCommand(new RenameSessionCommand(Guid.NewGuid(), Now, null, proj.Id, "Sessão Salva"));
        svc.ApplyCommand(new SetVisualProfileCommand(Guid.NewGuid(), Now, null, proj.Id, VisualProfile.PsxClassic));

        var firstSave = await svc.SaveAsync();
        Assert.False(firstSave.IsSuccess);
        Assert.Equal(1, sessionRepo.SaveCalls);
        Assert.Equal("Sessão Salva", sessionRepo.LastSaved!.Name);
        Assert.True(svc.CurrentState.IsDirty);

        // Retry only saves the failed visual profile, not the already-persisted session.
        projRepo.FailNextSave = false;
        var secondSave = await svc.SaveAsync();
        Assert.True(secondSave.IsSuccess);
        Assert.Equal(1, sessionRepo.SaveCalls);
        Assert.Equal(2, projRepo.SaveCalls);
        Assert.False(svc.CurrentState.IsDirty);
    }

    [Fact]
    public void SyncCharacterRename_UpdatesMatchingNamesPreservesCustomAndWarnsWhenShared()
    {
        var charId = Guid.NewGuid();
        var ground = FloorDefinition.Create(Guid.NewGuid(), 0, "Térreo", 3.0f).Value!;
        var scene = SceneDocument.Create(Guid.NewGuid(), "Cena", Now, Now, BasePlaneConfig.FromStarter(SceneStarterTemplate.OpenTerrain), AtmosphereConfig.FromPreset(AtmospherePreset.Day), [ground]).Value!;
        var t1 = SessionToken.Create(Guid.NewGuid(), SessionTokenSourceKind.ProjectCharacter, charId.ToString("D"), "Guarda", ground.Id, new Vec3Value(0, 0, 0)).Value!;
        var t2 = SessionToken.Create(Guid.NewGuid(), SessionTokenSourceKind.ProjectCharacter, charId.ToString("D"), "Guarda da Ponte", ground.Id, new Vec3Value(2, 0, 0)).Value!;
        var session = SessionDocument.Create(Guid.NewGuid(), "Sessão", Now, Now, scene.Id, scene.Name, [t1, t2]).Value!;
        var proj = ProjectDocument.Create(Guid.NewGuid(), ProjectName.Create("Proj").Value!, Now, Now, VisualProfile.Clean).Value!;

        var svc = new SessionModeService(new FakeWorkspace(), new ControllableProjectRepo(), new ControllableSessionRepo(), new DiceRollerService(new FixedRng(), new FixedClock(), new SimpleIds()), new FixedClock(), new SimpleIds());
        svc.OpenSession(session, scene, proj);

        svc.SyncCharacterRename(charId, "Guarda", "Sentinela");
        Assert.Equal("Sentinela", svc.CurrentState.CurrentSession!.Tokens[0].DisplayName);
        Assert.Equal("Guarda da Ponte", svc.CurrentState.CurrentSession.Tokens[1].DisplayName);
        Assert.Contains(svc.CurrentState.ActiveWarnings, w => w.Code == WarningCode.QuickSheetSharedByMultipleTokens);
    }
}
