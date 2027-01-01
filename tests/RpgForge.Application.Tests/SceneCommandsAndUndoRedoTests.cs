using System.Text.Json;
using RpgForge.Application.Abstractions;
using RpgForge.Application.Commands;
using RpgForge.Application.Services;
using RpgForge.Domain.Assets;
using RpgForge.Domain.Characters;
using RpgForge.Domain.Common;
using RpgForge.Domain.Projects;
using RpgForge.Domain.Scenes;
using Xunit;

namespace RpgForge.Application.Tests;

public sealed class SceneCommandsAndUndoRedoTests
{
    private static readonly DateTimeOffset T0 = new(2027, 1, 1, 12, 0, 0, TimeSpan.Zero);

    private sealed class FakeClock : IClock
    {
        public DateTimeOffset UtcNow { get; set; } = T0;
    }

    private sealed class NoopProjRepo : IProjectRepository
    {
        public Task<Result> CreateAsync(ProjectDocument document, string directoryPath, CancellationToken cancellationToken = default) => Task.FromResult(Result.Success());
        public Task<Result<OpenProjectResult>> LoadAsync(string directoryPath, CancellationToken cancellationToken = default) => throw new NotSupportedException();
        public Task<Result> SaveAsync(ProjectDocument document, string directoryPath, CancellationToken cancellationToken = default) => Task.FromResult(Result.Success());
    }

    private sealed class NoopSceneRepo : ISceneRepository
    {
        public Task<Result<SceneListResult>> ListAsync(string projectDirectory, CancellationToken cancellationToken = default) => throw new NotSupportedException();
        public Task<Result<SceneDocument>> LoadAsync(string projectDirectory, Guid sceneId, CancellationToken cancellationToken = default) => throw new NotSupportedException();
        public Task<Result> SaveAsync(string projectDirectory, SceneDocument document, CancellationToken cancellationToken = default) => Task.FromResult(Result.Success());
        public Task<Result> DeleteAsync(string projectDirectory, Guid sceneId, CancellationToken cancellationToken = default) => Task.FromResult(Result.Success());
    }

    private sealed class FakeWorkspace : IProjectWorkspaceService
    {
        public WorkspaceState CurrentState { get; private set; }
        public CharacterDocument? MigratedInMemoryCharacter => null;
        public event EventHandler<WorkspaceState>? StateChanged { add { } remove { } }

        public FakeWorkspace(ProjectDocument project)
        {
            CurrentState = new WorkspaceState(WorkspaceMode.EditorClean, project, "C:\\proj", false, Array.Empty<AppWarning>());
        }

        public Task<Result<OpenProjectResult>> CreateProjectAsync(string rawName, string parentDirectory, CancellationToken cancellationToken = default) => throw new NotSupportedException();
        public Task<Result<OpenProjectResult>> OpenProjectAsync(string directoryPath, CancellationToken cancellationToken = default) => throw new NotSupportedException();
        public void UpdateProjectDocument(ProjectDocument updatedProject) => CurrentState = CurrentState with { CurrentProject = updatedProject };
        public void SetDirtyState(bool isDirty, WorkspaceMode? modeOverride = null) => CurrentState = CurrentState with { IsDirty = isDirty, Mode = modeOverride ?? CurrentState.Mode };
        public void ClearWarnings() { }
        public void AddWarnings(IEnumerable<AppWarning> warnings) { }
        public void CloseProject() { }
    }

    private static (SceneEditorService Svc, ProjectDocument Proj, SceneDocument Scene, Guid GroundFloorId) CreateEditor()
    {
        var proj = ProjectDocument.Create(Guid.NewGuid(), ProjectName.Create("Campanha").Value!, T0, T0, VisualProfile.Clean).Value!;
        var f0 = FloorDefinition.Create(Guid.NewGuid(), 0, "Térreo").Value!;
        var scene = SceneDocument.Create(Guid.NewGuid(), "Cena Base", T0, T0, BasePlaneConfig.Default, AtmosphereConfig.FromPreset(AtmospherePreset.Day), [f0]).Value!;
        var svc = new SceneEditorService(new FakeWorkspace(proj), new NoopProjRepo(), new NoopSceneRepo(), new FakeClock());
        svc.OpenScene(scene, proj);
        return (svc, proj, scene, f0.Id);
    }

    [Fact]
    public void All24SceneCommands_RoundTripPolymorphicallyThroughJson()
    {
        var pid = Guid.NewGuid();
        var sid = Guid.NewGuid();
        var fid = Guid.NewGuid();
        var oid1 = Guid.NewGuid();
        var oid2 = Guid.NewGuid();
        var gid = Guid.NewGuid();
        var lid = Guid.NewGuid();

        var sampleObj = SceneObject.Create(oid1, SceneAssetSource.InternalCatalog, "core.m2.prop.crate", "Caixa", fid, null, SceneTransform.Identity).Value!;
        var sampleLight = SceneLight.Create(lid, "Luz", fid, new Vec3Value(0, 2, 0), -45, 0, LightEmissionConfig.DefaultPoint).Value!;

        IAppCommand[] commands =
        [
            new RenameSceneCommand(Guid.NewGuid(), T0, null, pid, sid, "Nova"),
            new SetBasePlaneCommand(Guid.NewGuid(), T0, null, pid, sid, BasePlaneConfig.FromStarter(SceneStarterTemplate.CleanIndoorBase)),
            new PlaceSceneObjectCommand(Guid.NewGuid(), T0, null, pid, sid, sampleObj),
            new TransformSceneObjectsCommand(Guid.NewGuid(), T0, null, pid, sid, [new SceneObjectTransformUpdate(oid1, SceneTransform.Identity)]),
            new DuplicateSceneObjectsCommand(Guid.NewGuid(), T0, null, pid, sid, [oid1], new Vec3Value(1, 0, 0), new Dictionary<Guid, Guid> { [oid1] = oid2 }),
            new RemoveSceneObjectsCommand(Guid.NewGuid(), T0, null, pid, sid, [oid2]),
            new SetSceneObjectsVisibilityCommand(Guid.NewGuid(), T0, null, pid, sid, [oid1], [], false),
            new SetSceneObjectInteractiveStateCommand(Guid.NewGuid(), T0, null, pid, sid, oid1, new ObjectInteractiveState(DefaultDoorOpen: true)),
            new SetSceneObjectLightEmissionCommand(Guid.NewGuid(), T0, null, pid, sid, oid1, LightEmissionConfig.DefaultPoint),
            new GroupSceneObjectsCommand(Guid.NewGuid(), T0, null, pid, sid, gid, "Grupo", [oid1, oid2]),
            new UngroupSceneObjectsCommand(Guid.NewGuid(), T0, null, pid, sid, gid),
            new MoveSceneItemsToFloorCommand(Guid.NewGuid(), T0, null, pid, sid, fid, [oid1], [], []),
            new AddSceneFloorCommand(Guid.NewGuid(), T0, null, pid, sid, Guid.NewGuid(), "1º Andar", 3.5f),
            new RenameSceneFloorCommand(Guid.NewGuid(), T0, null, pid, sid, fid, "Solo"),
            new SetSceneFloorHeightCommand(Guid.NewGuid(), T0, null, pid, sid, fid, 4.0f),
            new RemoveSceneFloorCommand(Guid.NewGuid(), T0, null, pid, sid, fid),
            new ApplyAtmospherePresetCommand(Guid.NewGuid(), T0, null, pid, sid, AtmospherePreset.Dusk),
            new UpdateAtmosphereSettingsCommand(Guid.NewGuid(), T0, null, pid, sid, AtmosphereConfig.FromPreset(AtmospherePreset.Night)),
            new AddSceneLightCommand(Guid.NewGuid(), T0, null, pid, sid, sampleLight),
            new UpdateSceneLightCommand(Guid.NewGuid(), T0, null, pid, sid, lid, "Foco", -30, 90, LightEmissionConfig.DefaultSpot),
            new MoveSceneLightCommand(Guid.NewGuid(), T0, null, pid, sid, lid, new Vec3Value(2, 3, -1)),
            new SetSceneLightVisibilityCommand(Guid.NewGuid(), T0, null, pid, sid, lid, false),
            new RemoveSceneLightCommand(Guid.NewGuid(), T0, null, pid, sid, lid),
            new SetSceneObjectLabelCommand(Guid.NewGuid(), T0, null, pid, sid, oid1, "Baú")
        ];

        Assert.Equal(24, commands.Length);
        foreach (var cmd in commands)
        {
            var json = JsonSerializer.Serialize<IAppCommand>(cmd);
            Assert.Contains("\"$type\":", json);
            var back = JsonSerializer.Deserialize<IAppCommand>(json);
            Assert.NotNull(back);
            Assert.Equal(cmd.GetType(), back!.GetType());
            Assert.Equal(cmd.CommandId, back.CommandId);
        }
    }

    [Fact]
    public void FlatGrouping_MergesExistingGroupsAndAutoDissolvesUndersizedGroups()
    {
        var (svc, proj, scene, f0) = CreateEditor();
        var ids = Enumerable.Range(0, 3).Select(_ => Guid.NewGuid()).ToArray();
        foreach (var id in ids)
        {
            var o = SceneObject.Create(id, SceneAssetSource.InternalCatalog, "core.m2.prop.crate", null, f0, null, SceneTransform.Identity).Value!;
            Assert.True(svc.ApplyCommand(new PlaceSceneObjectCommand(Guid.NewGuid(), T0, null, proj.Id, scene.Id, o)).IsSuccess);
        }

        Assert.Equal(ErrorCode.GroupRequiresAtLeastTwoObjects,
            svc.ApplyCommand(new GroupSceneObjectsCommand(Guid.NewGuid(), T0, null, proj.Id, scene.Id, Guid.NewGuid(), "Solo", [ids[0]])).Error!.Code);

        var g1 = Guid.NewGuid();
        Assert.True(svc.ApplyCommand(new GroupSceneObjectsCommand(Guid.NewGuid(), T0, null, proj.Id, scene.Id, g1, "G1", [ids[0], ids[1]])).IsSuccess);

        var g2 = Guid.NewGuid();
        // Merging ids[1] (from g1) and ids[2] into g2 leaves g1 with 1 member -> g1 dissolves automatically.
        Assert.True(svc.ApplyCommand(new GroupSceneObjectsCommand(Guid.NewGuid(), T0, null, proj.Id, scene.Id, g2, "G2", [ids[1], ids[2]])).IsSuccess);
        Assert.Single(svc.CurrentState.CurrentScene!.Groups);
        Assert.Equal(g2, svc.CurrentState.CurrentScene.Groups[0].Id);
        Assert.Null(svc.CurrentState.CurrentScene.Objects.Single(o => o.Id == ids[0]).GroupId);

        // Removing ids[2] leaves g2 with 1 member -> auto-dissolve.
        Assert.True(svc.ApplyCommand(new RemoveSceneObjectsCommand(Guid.NewGuid(), T0, null, proj.Id, scene.Id, [ids[2]])).IsSuccess);
        Assert.Empty(svc.CurrentState.CurrentScene.Groups);
    }

    [Fact]
    public void UndoRedo_Supports60ConsecutiveStepsAndKeepsDirtyFlagInSync()
    {
        var (svc, proj, scene, f0) = CreateEditor();
        for (var i = 0; i < 60; i++)
        {
            var o = SceneObject.Create(Guid.NewGuid(), SceneAssetSource.InternalCatalog, "core.m2.prop.crate", $"Obj {i}", f0, null, SceneTransform.Identity).Value!;
            Assert.True(svc.ApplyCommand(new PlaceSceneObjectCommand(Guid.NewGuid(), T0, null, proj.Id, scene.Id, o)).IsSuccess);
        }

        Assert.True(svc.CurrentState.IsDirty);
        Assert.Equal(60, svc.CurrentState.CurrentScene!.Objects.Count);

        for (var i = 0; i < 60; i++)
        {
            Assert.True(svc.Undo());
        }

        Assert.False(svc.CurrentState.IsDirty);
        Assert.Empty(svc.CurrentState.CurrentScene!.Objects);
        Assert.True(svc.Redo());
        Assert.True(svc.CurrentState.IsDirty);
        Assert.Single(svc.CurrentState.CurrentScene.Objects);
    }

    [Fact]
    public void FloorsAndLightingBudget_EnforceLimitsDowngradeAndUndoRestore()
    {
        var (svc, proj, scene, f0) = CreateEditor();
        Assert.Equal(ErrorCode.SceneCannotDeleteLastFloor,
            svc.ApplyCommand(new RemoveSceneFloorCommand(Guid.NewGuid(), T0, null, proj.Id, scene.Id, f0)).Error!.Code);

        var addedFloorIds = new List<Guid>();
        for (var i = 1; i < 10; i++)
        {
            var fid = Guid.NewGuid();
            addedFloorIds.Add(fid);
            Assert.True(svc.ApplyCommand(new AddSceneFloorCommand(Guid.NewGuid(), T0, null, proj.Id, scene.Id, fid, $"Andar {i}", 3.0f)).IsSuccess);
        }

        Assert.Equal(ErrorCode.SceneFloorLimitExceeded,
            svc.ApplyCommand(new AddSceneFloorCommand(Guid.NewGuid(), T0, null, proj.Id, scene.Id, Guid.NewGuid(), "Extra", 3.0f)).Error!.Code);

        // Populate top floor and remove it, then undo to verify full restoration.
        var topFloor = addedFloorIds[^1];
        var objOnTop = SceneObject.Create(Guid.NewGuid(), SceneAssetSource.InternalCatalog, "core.m2.prop.crate", null, topFloor, null, SceneTransform.Identity).Value!;
        Assert.True(svc.ApplyCommand(new PlaceSceneObjectCommand(Guid.NewGuid(), T0, null, proj.Id, scene.Id, objOnTop)).IsSuccess);
        Assert.True(svc.ApplyCommand(new RemoveSceneFloorCommand(Guid.NewGuid(), T0, null, proj.Id, scene.Id, topFloor)).IsSuccess);
        Assert.Empty(svc.CurrentState.CurrentScene!.Objects);
        Assert.True(svc.Undo());
        Assert.Single(svc.CurrentState.CurrentScene!.Objects);

        // Place 8 shadow-casting lamps; 9th auto-downgrades castShadow=false with warning.
        for (var i = 0; i < 9; i++)
        {
            var lamp = SceneObject.Create(Guid.NewGuid(), SceneAssetSource.InternalCatalog, "core.m2.light_fixture.torch", null, f0, null, SceneTransform.Identity, lightEmission: LightEmissionConfig.DefaultPoint.WithCastShadow(true)).Value!;
            Assert.True(svc.ApplyCommand(new PlaceSceneObjectCommand(Guid.NewGuid(), T0, null, proj.Id, scene.Id, lamp)).IsSuccess);
        }

        Assert.Equal(8, svc.CurrentState.ShadowLightCount);
        Assert.Contains(svc.CurrentState.ActiveWarnings, w => w.Code == WarningCode.ShadowBudgetAutoDisabled);

        // Manually enabling shadow on the 9th lamp must fail with SceneShadowLightLimitExceeded.
        var ninth = svc.CurrentState.CurrentScene.Objects.Last();
        Assert.Equal(ErrorCode.SceneShadowLightLimitExceeded,
            svc.ApplyCommand(new SetSceneObjectLightEmissionCommand(Guid.NewGuid(), T0, null, proj.Id, scene.Id, ninth.Id, ninth.LightEmission!.WithCastShadow(true))).Error!.Code);

        // Fill up to 32 localized lights; 33rd must fail.
        for (var i = 9; i < 32; i++)
        {
            var l = SceneLight.Create(Guid.NewGuid(), $"L{i}", f0, Vec3Value.Zero, 0, 0, LightEmissionConfig.DefaultPoint).Value!;
            Assert.True(svc.ApplyCommand(new AddSceneLightCommand(Guid.NewGuid(), T0, null, proj.Id, scene.Id, l)).IsSuccess);
        }

        var extra = SceneLight.Create(Guid.NewGuid(), "L33", f0, Vec3Value.Zero, 0, 0, LightEmissionConfig.DefaultPoint).Value!;
        Assert.Equal(ErrorCode.SceneLightLimitExceeded,
            svc.ApplyCommand(new AddSceneLightCommand(Guid.NewGuid(), T0, null, proj.Id, scene.Id, extra)).Error!.Code);
    }
}
