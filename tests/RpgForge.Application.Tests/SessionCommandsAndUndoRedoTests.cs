using System.Text.Json;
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

public sealed class SessionCommandsAndUndoRedoTests
{
    private static readonly DateTimeOffset Now = new(2027, 1, 1, 12, 0, 0, TimeSpan.Zero);

    private sealed class FixedClock : IClock
    {
        public DateTimeOffset UtcNow { get; set; } = Now;
    }

    private sealed class SimpleIds : IIdGenerator
    {
        public Guid NewId() => Guid.NewGuid();
    }

    private sealed class FixedDiceRng : IDiceRandomSource
    {
        public int RollDie(int faces) => Math.Min(faces, 12);
    }

    private sealed class FakeWorkspace(string dir) : IProjectWorkspaceService
    {
        public WorkspaceState CurrentState { get; private set; } = new(
            WorkspaceMode.EditorClean,
            ProjectDocument.Create(Guid.NewGuid(), ProjectName.Create("Campanha").Value!, Now, Now, VisualProfile.Clean).Value!,
            dir,
            false,
            Array.Empty<AppWarning>());
        public CharacterDocument? MigratedInMemoryCharacter => null;
        public event EventHandler<WorkspaceState>? StateChanged;
        public Task<Result<OpenProjectResult>> CreateProjectAsync(string rawName, string parentDirectory, CancellationToken cancellationToken = default) => throw new NotImplementedException();
        public Task<Result<OpenProjectResult>> OpenProjectAsync(string directoryPath, CancellationToken cancellationToken = default) => throw new NotImplementedException();
        public void UpdateProjectDocument(ProjectDocument updatedProject) => StateChanged?.Invoke(this, CurrentState);
        public void SetDirtyState(bool isDirty, WorkspaceMode? modeOverride = null) => CurrentState = CurrentState with { IsDirty = isDirty, Mode = modeOverride ?? CurrentState.Mode };
        public void ClearWarnings() { }
        public void AddWarnings(IEnumerable<AppWarning> warnings) { }
        public void CloseProject() { }
    }

    private sealed class NoOpProjectRepo : IProjectRepository
    {
        public Task<Result> CreateAsync(ProjectDocument document, string directoryPath, CancellationToken cancellationToken = default) => Task.FromResult(Result.Success());
        public Task<Result<OpenProjectResult>> LoadAsync(string directoryPath, CancellationToken cancellationToken = default) => throw new NotImplementedException();
        public Task<Result> SaveAsync(ProjectDocument document, string directoryPath, CancellationToken cancellationToken = default) => Task.FromResult(Result.Success());
    }

    private sealed class MemorySessionRepo : ISessionRepository
    {
        public SessionDocument? Saved { get; private set; }
        public Task<Result<SessionListResult>> ListAsync(string projectDirectory, CancellationToken cancellationToken = default) => throw new NotImplementedException();
        public Task<Result<SessionDocument>> LoadAsync(string projectDirectory, Guid sessionId, CancellationToken cancellationToken = default) => throw new NotImplementedException();
        public Task<Result> SaveAsync(string projectDirectory, SessionDocument document, CancellationToken cancellationToken = default)
        {
            Saved = document;
            return Task.FromResult(Result.Success());
        }
        public Task<Result> DeleteAsync(string projectDirectory, Guid sessionId, CancellationToken cancellationToken = default) => Task.FromResult(Result.Success());
    }

    private static (SessionModeService Service, ProjectDocument Project, SceneDocument SceneA, SceneDocument SceneB, Guid PcId, Guid EnemyId) CreateHarness()
    {
        var pcId = Guid.NewGuid();
        var enemyId = Guid.NewGuid();
        var floorA = FloorDefinition.Create(Guid.NewGuid(), 0, "Térreo", 3.0f).Value!;
        var floorA2 = FloorDefinition.Create(Guid.NewGuid(), 1, "1º Andar", 3.0f).Value!;
        var sceneA = SceneDocument.Create(Guid.NewGuid(), "Cena A", Now, Now, BasePlaneConfig.FromStarter(SceneStarterTemplate.OpenTerrain), AtmosphereConfig.FromPreset(AtmospherePreset.Day), [floorA, floorA2]).Value!;
        var floorB = FloorDefinition.Create(Guid.NewGuid(), 0, "Térreo B", 3.0f).Value!;
        var sceneB = SceneDocument.Create(Guid.NewGuid(), "Cena B", Now, Now, BasePlaneConfig.FromStarter(SceneStarterTemplate.CleanIndoorBase), AtmosphereConfig.FromPreset(AtmospherePreset.Night), [floorB]).Value!;
        var project = ProjectDocument.Create(Guid.NewGuid(), ProjectName.Create("Campanha").Value!, Now, Now, VisualProfile.Clean).Value!;
        var session = SessionDocument.Create(Guid.NewGuid(), "Sessão 1", Now, Now, sceneA.Id, sceneA.Name).Value!;

        var dice = new DiceRollerService(new FixedDiceRng(), new FixedClock(), new SimpleIds());
        var svc = new SessionModeService(
            new FakeWorkspace("C:/proj"),
            new NoOpProjectRepo(),
            new MemorySessionRepo(),
            dice,
            new FixedClock(),
            new SimpleIds(),
            id => id == pcId ? CharacterRole.Pc : (id == enemyId ? CharacterRole.Enemy : null));
        svc.OpenSession(session, sceneA, project);
        svc.CacheScene(sceneB);
        return (svc, project, sceneA, sceneB, pcId, enemyId);
    }

    [Fact]
    public void All25SessionCommands_SerializeRoundTripViaJsonPolymorphic()
    {
        var projId = Guid.NewGuid();
        var token = SessionToken.Create(Guid.NewGuid(), SessionTokenSourceKind.InternalCreature, "goblin", "Goblin", Guid.NewGuid(), new Vec3Value(0, 0, 0)).Value!;
        var bar = TokenTrackerBar.Create(Guid.NewGuid(), "PV", 10, 10, true).Value!;
        var entry = InitiativeEntry.Create(Guid.NewGuid(), token.Id, "Goblin", 15, "A").Value!;

        IAppCommand[] commands =
        [
            new RenameSessionCommand(Guid.NewGuid(), Now, null, projId, "Nova"),
            new AddTokenCommand(Guid.NewGuid(), Now, null, projId, token),
            new MoveTokenCommand(Guid.NewGuid(), Now, null, projId, token.Id, new Vec3Value(1, 0, 2)),
            new RotateTokenCommand(Guid.NewGuid(), Now, null, projId, token.Id, 90f),
            new UpdateTokenDetailsCommand(Guid.NewGuid(), Now, null, projId, token.Id, "Goblin Chefe", 1.2f, null, "Nota"),
            new SetTokenPoseCommand(Guid.NewGuid(), Now, null, projId, token.Id, CharacterPose.Combat),
            new SetTokenFloorCommand(Guid.NewGuid(), Now, null, projId, token.Id, Guid.NewGuid(), new Vec3Value(0, 0, 0)),
            new DuplicateTokenCommand(Guid.NewGuid(), Now, null, projId, token.Id, Guid.NewGuid(), "Cópia", [Guid.NewGuid()]),
            new SetTokenVisibilityCommand(Guid.NewGuid(), Now, null, projId, token.Id, false),
            new RemoveTokenCommand(Guid.NewGuid(), Now, null, projId, token.Id),
            new UpdateTokenTrackersCommand(Guid.NewGuid(), Now, null, projId, token.Id, [bar]),
            new UpdateTokenConditionsCommand(Guid.NewGuid(), Now, null, projId, token.Id, ["Caído"]),
            new ToggleInteractiveObjectCommand(Guid.NewGuid(), Now, null, projId, Guid.NewGuid(), true, false),
            new SetSceneElementSessionVisibilityCommand(Guid.NewGuid(), Now, null, projId, Guid.NewGuid(), false, false),
            new UpdateSessionAtmosphereCommand(Guid.NewGuid(), Now, null, projId, AtmosphereConfig.FromPreset(AtmospherePreset.Dusk)),
            new SwitchSessionSceneCommand(Guid.NewGuid(), Now, null, projId, Guid.NewGuid(), "Cena B", SceneSwitchTokenPolicy.KeepPcsOnly),
            new UpdateTacticalGridCommand(Guid.NewGuid(), Now, null, projId, TacticalGridConfig.Default, TokenHudDensityMode.SelectedOrActiveTurn),
            new AddInitiativeEntryCommand(Guid.NewGuid(), Now, null, projId, entry),
            new UpdateInitiativeEntryCommand(Guid.NewGuid(), Now, null, projId, entry.Id, "Goblin 2", 18, "B"),
            new RemoveInitiativeEntryCommand(Guid.NewGuid(), Now, null, projId, entry.Id),
            new ReorderInitiativeCommand(Guid.NewGuid(), Now, null, projId, InitiativeMutationKind.SortByNumericDescending),
            new AdvanceInitiativeTurnCommand(Guid.NewGuid(), Now, null, projId, TurnAdvanceDirection.Next),
            new ResetInitiativeCommand(Guid.NewGuid(), Now, null, projId),
            new RollDiceCommand(Guid.NewGuid(), Now, null, projId, "1d20 + 5 Teste"),
            new ClearDiceHistoryCommand(Guid.NewGuid(), Now, null, projId)
        ];

        Assert.Equal(25, commands.Length);
        var opts = new JsonSerializerOptions { PropertyNamingPolicy = JsonNamingPolicy.CamelCase };
        foreach (var cmd in commands)
        {
            var json = JsonSerializer.Serialize<IAppCommand>(cmd, opts);
            Assert.Contains("\"$type\"", json);
            var restored = JsonSerializer.Deserialize<IAppCommand>(json, opts);
            Assert.NotNull(restored);
            Assert.Equal(cmd.GetType(), restored!.GetType());
        }
    }

    [Fact]
    public void MultiInstanceHumanoidTokens_RemainIndependent()
    {
        var (svc, proj, sceneA, _, pcId, _) = CreateHarness();
        var t1 = SessionToken.Create(Guid.NewGuid(), SessionTokenSourceKind.ProjectCharacter, pcId.ToString("D"), "Guarda", sceneA.Floors[0].Id, new Vec3Value(0, 0, 0)).Value!;
        var t2 = SessionToken.Create(Guid.NewGuid(), SessionTokenSourceKind.ProjectCharacter, pcId.ToString("D"), "Guarda 2", sceneA.Floors[0].Id, new Vec3Value(2, 0, 0)).Value!;

        Assert.True(svc.ApplyCommand(new AddTokenCommand(Guid.NewGuid(), Now, null, proj.Id, t1)).IsSuccess);
        Assert.True(svc.ApplyCommand(new AddTokenCommand(Guid.NewGuid(), Now, null, proj.Id, t2)).IsSuccess);
        Assert.True(svc.ApplyCommand(new SetTokenPoseCommand(Guid.NewGuid(), Now, null, proj.Id, t1.Id, CharacterPose.Prone)).IsSuccess);

        var s = svc.CurrentState.CurrentSession!;
        Assert.Equal(2, s.Tokens.Count);
        Assert.Equal(CharacterPose.Prone, s.Tokens.First(t => t.Id == t1.Id).Pose);
        Assert.Equal(CharacterPose.Idle, s.Tokens.First(t => t.Id == t2.Id).Pose);
    }

    [Fact]
    public void SwitchScenePolicies_RearrangeKeptTokensSyncInitiativeResetOverridesAndUndoInOneStep()
    {
        var (svc, proj, sceneA, sceneB, pcId, enemyId) = CreateHarness();
        var pcToken = SessionToken.Create(Guid.NewGuid(), SessionTokenSourceKind.ProjectCharacter, pcId.ToString("D"), "Herói", sceneA.Floors[0].Id, new Vec3Value(5, 0, 5)).Value!;
        var enemyToken = SessionToken.Create(Guid.NewGuid(), SessionTokenSourceKind.ProjectCharacter, enemyId.ToString("D"), "Vilão", sceneA.Floors[0].Id, new Vec3Value(-5, 0, -5)).Value!;
        svc.ApplyCommand(new AddTokenCommand(Guid.NewGuid(), Now, null, proj.Id, pcToken));
        svc.ApplyCommand(new AddTokenCommand(Guid.NewGuid(), Now, null, proj.Id, enemyToken));
        svc.ApplyCommand(new AddInitiativeEntryCommand(Guid.NewGuid(), Now, null, proj.Id, InitiativeEntry.Create(Guid.NewGuid(), pcToken.Id, "Herói", 14).Value!));
        svc.ApplyCommand(new AddInitiativeEntryCommand(Guid.NewGuid(), Now, null, proj.Id, InitiativeEntry.Create(Guid.NewGuid(), enemyToken.Id, "Vilão", 10).Value!));
        svc.ApplyCommand(new ToggleInteractiveObjectCommand(Guid.NewGuid(), Now, null, proj.Id, Guid.NewGuid(), false, true));

        Assert.True(svc.ApplyCommand(new SwitchSessionSceneCommand(Guid.NewGuid(), Now, null, proj.Id, sceneB.Id, sceneB.Name, SceneSwitchTokenPolicy.KeepPcsOnly)).IsSuccess);

        var switched = svc.CurrentState.CurrentSession!;
        Assert.Equal(sceneB.Id, switched.ActiveSceneId);
        Assert.Single(switched.Tokens);
        Assert.Equal(pcToken.Id, switched.Tokens[0].Id);
        Assert.Equal(sceneB.Floors[0].Id, switched.Tokens[0].FloorId);
        Assert.Equal(0.0f, switched.Tokens[0].Position.X);
        Assert.Single(switched.Initiative.Entries);
        Assert.Empty(switched.SceneOverrides.DoorStates);

        // Single-step Undo restores previous scene, both tokens, both initiative entries and overrides.
        Assert.True(svc.Undo());
        var reverted = svc.CurrentState.CurrentSession!;
        Assert.Equal(sceneA.Id, reverted.ActiveSceneId);
        Assert.Equal(2, reverted.Tokens.Count);
        Assert.Equal(2, reverted.Initiative.Entries.Count);
        Assert.Single(reverted.SceneOverrides.DoorStates);

        // Redo reapplies KeepAll and ClearAll checks.
        Assert.True(svc.Redo());
        Assert.True(svc.ApplyCommand(new SwitchSessionSceneCommand(Guid.NewGuid(), Now, null, proj.Id, sceneA.Id, sceneA.Name, SceneSwitchTokenPolicy.ClearAll)).IsSuccess);
        Assert.Empty(svc.CurrentState.CurrentSession!.Tokens);
    }

    [Fact]
    public void DiceHistory_IsStrictlyIsolatedFromUndoAndRedo()
    {
        var (svc, proj, _, _, _, _) = CreateHarness();
        svc.ApplyCommand(new RenameSessionCommand(Guid.NewGuid(), Now, null, proj.Id, "Sessão Renomeada"));
        var roll = svc.RollDice("1d20 + 4 Percepção");
        Assert.True(roll.IsSuccess);
        Assert.Single(svc.CurrentState.CurrentSession!.DiceHistory);
        Assert.True(svc.CurrentState.IsDirty);

        Assert.True(svc.Undo());
        Assert.Equal("Sessão 1", svc.CurrentState.CurrentSession!.Name);
        Assert.Single(svc.CurrentState.CurrentSession.DiceHistory);

        Assert.True(svc.Redo());
        Assert.Equal("Sessão Renomeada", svc.CurrentState.CurrentSession!.Name);
        Assert.Single(svc.CurrentState.CurrentSession.DiceHistory);
    }

    [Fact]
    public void FiftyPlusConsecutiveUndoRedoSteps_AndTrackersWorkProperly()
    {
        var (svc, proj, sceneA, _, pcId, _) = CreateHarness();
        var tok = SessionToken.Create(Guid.NewGuid(), SessionTokenSourceKind.ProjectCharacter, pcId.ToString("D"), "Herói", sceneA.Floors[0].Id, new Vec3Value(0, 0, 0)).Value!;
        svc.ApplyCommand(new AddTokenCommand(Guid.NewGuid(), Now, null, proj.Id, tok));

        for (var i = 1; i <= 55; i++)
        {
            Assert.True(svc.ApplyCommand(new MoveTokenCommand(Guid.NewGuid(), Now, null, proj.Id, tok.Id, new Vec3Value(i * 0.5f, 0, 0))).IsSuccess);
        }

        Assert.Equal(27.5f, svc.CurrentState.CurrentSession!.Tokens[0].Position.X);
        for (var i = 0; i < 55; i++) Assert.True(svc.Undo());
        Assert.Equal(0.0f, svc.CurrentState.CurrentSession!.Tokens[0].Position.X);
        for (var i = 0; i < 55; i++) Assert.True(svc.Redo());
        Assert.Equal(27.5f, svc.CurrentState.CurrentSession!.Tokens[0].Position.X);

        var bar = TokenTrackerBar.Create(Guid.NewGuid(), "PV", 24, 30, true).Value!;
        Assert.True(svc.ApplyCommand(new UpdateTokenTrackersCommand(Guid.NewGuid(), Now, null, proj.Id, tok.Id, [bar])).IsSuccess);
        Assert.True(svc.ApplyCommand(new UpdateTokenConditionsCommand(Guid.NewGuid(), Now, null, proj.Id, tok.Id, ["Caído", "Ferido"])).IsSuccess);
        Assert.True(svc.ApplyCommand(new UpdateTacticalGridCommand(Guid.NewGuid(), Now, null, proj.Id, TacticalGridConfig.Default, TokenHudDensityMode.Hidden)).IsSuccess);
        Assert.Equal(TokenHudDensityMode.Hidden, svc.CurrentState.CurrentSession!.HudDensityMode);
    }
}
