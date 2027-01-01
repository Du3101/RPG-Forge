using RpgForge.Application.Abstractions;
using RpgForge.Application.Commands;
using RpgForge.Domain.Common;
using RpgForge.Domain.Projects;
using RpgForge.Domain.Scenes;

namespace RpgForge.Application.Services;

public sealed class SceneEditorService : ISceneEditorService
{
    private readonly IProjectWorkspaceService _workspace;
    private readonly IProjectRepository _projectRepository;
    private readonly ISceneRepository _sceneRepository;
    private readonly IClock _clock;
    private readonly UndoRedoHistory<SceneDocument> _history = new(UndoRedoHistory<SceneDocument>.DefaultMaxSteps);

    private SceneDocument? _currentScene;
    private SceneDocument? _lastSavedScene;
    private ProjectDocument? _currentProject;
    private VisualProfile _currentVisualProfile = VisualProfile.Clean;
    private VisualProfile _lastSavedVisualProfile = VisualProfile.Clean;
    private Guid _activeFloorId;
    private bool _hideUpperFloors;
    private bool _isSaving;
    private List<AppWarning> _warnings = [];
    private AppError? _lastError;

    public SceneEditorState CurrentState => BuildState();
    public event EventHandler<SceneEditorState>? StateChanged;

    public SceneEditorService(
        IProjectWorkspaceService workspace,
        IProjectRepository projectRepository,
        ISceneRepository sceneRepository,
        IClock clock)
    {
        _workspace = workspace;
        _projectRepository = projectRepository;
        _sceneRepository = sceneRepository;
        _clock = clock;
    }

    public void OpenScene(SceneDocument scene, ProjectDocument project, IReadOnlyList<AppWarning>? initialWarnings = null)
    {
        _history.Clear();
        _currentScene = scene;
        _lastSavedScene = scene;
        _currentProject = project;
        _currentVisualProfile = project.VisualProfile;
        _lastSavedVisualProfile = project.VisualProfile;
        _activeFloorId = scene.Floors[0].Id;
        _hideUpperFloors = false;
        _isSaving = false;
        _lastError = null;
        _warnings = initialWarnings?.ToList() ?? [];
        SyncWorkspaceDirty();
        RaiseStateChanged();
    }

    public Result ApplyCommand(IAppCommand command)
    {
        if (_currentScene is null || _currentProject is null)
        {
            return Result.Failure(ErrorCode.NoOpenProject);
        }

        if (command is SetVisualProfileCommand profileCmd)
        {
            if (!Enum.IsDefined(profileCmd.Profile))
            {
                return Result.Failure(ErrorCode.ProjectFileCorrupted, "visualProfile");
            }

            // VisualProfile lives on ProjectDocument outside per-scene Undo/Redo history.
            if (_currentVisualProfile != profileCmd.Profile)
            {
                _currentVisualProfile = profileCmd.Profile;
                _lastError = null;
                SyncWorkspaceDirty();
                RaiseStateChanged();
            }

            return Result.Success();
        }

        var before = _currentScene;
        var applied = ExecuteSceneCommand(before, command);
        if (!applied.IsSuccess)
        {
            _lastError = applied.Error;
            RaiseStateChanged();
            return Result.Failure(applied.Error!);
        }

        var (after, warnings) = applied.Value!;
        if (warnings.Count > 0)
        {
            foreach (var w in warnings)
            {
                if (_warnings.All(existing => existing.Code != w.Code))
                {
                    _warnings.Add(w);
                }
            }
        }

        if (!before.StructurallyEquals(after))
        {
            _currentScene = after;
            _history.Push(command, before, after);
            EnsureActiveFloorValid();
            _lastError = null;
            SyncWorkspaceDirty();
            RaiseStateChanged();
        }
        else if (warnings.Count > 0)
        {
            RaiseStateChanged();
        }

        return Result.Success();
    }

    public void SetActiveFloor(Guid floorId)
    {
        if (_currentScene is null || _currentScene.Floors.All(f => f.Id != floorId))
        {
            return;
        }

        if (_activeFloorId != floorId)
        {
            _activeFloorId = floorId;
            RaiseStateChanged();
        }
    }

    public void SetHideUpperFloors(bool hide)
    {
        if (_hideUpperFloors != hide)
        {
            _hideUpperFloors = hide;
            RaiseStateChanged();
        }
    }

    public bool Undo()
    {
        if (_currentScene is null) return false;
        var entry = _history.Undo();
        if (entry is null) return false;

        _currentScene = entry.Before;
        EnsureActiveFloorValid();
        _lastError = null;
        SyncWorkspaceDirty();
        RaiseStateChanged();
        return true;
    }

    public bool Redo()
    {
        if (_currentScene is null) return false;
        var entry = _history.Redo();
        if (entry is null) return false;

        _currentScene = entry.After;
        EnsureActiveFloorValid();
        _lastError = null;
        SyncWorkspaceDirty();
        RaiseStateChanged();
        return true;
    }

    public async Task<Result> SaveAsync(CancellationToken cancellationToken = default)
    {
        var dir = _workspace.CurrentState.ProjectDirectory;
        if (_currentScene is null || _currentProject is null || string.IsNullOrWhiteSpace(dir))
        {
            return Result.Failure(ErrorCode.NoOpenProject);
        }

        if (_workspace.CurrentState.IsReadOnlyProject)
        {
            var err = new AppError(ErrorCode.SaveFailedPermission);
            _lastError = err;
            RaiseStateChanged();
            return Result.Failure(err);
        }

        var nameCheck = SceneDocument.ValidateName(_currentScene.Name);
        if (!nameCheck.IsSuccess)
        {
            _lastError = nameCheck.Error;
            RaiseStateChanged();
            return Result.Failure(nameCheck.Error!);
        }

        var sceneDirty = _lastSavedScene is null || !_currentScene.StructurallyEquals(_lastSavedScene);
        var profileDirty = _currentVisualProfile != _lastSavedVisualProfile;
        if (!sceneDirty && !profileDirty)
        {
            return Result.Success();
        }

        _isSaving = true;
        _lastError = null;
        RaiseStateChanged();

        try
        {
            var now = _clock.UtcNow;

            // Conditional save: write scene first, then project visual profile independently.
            if (sceneDirty)
            {
                var updatedScene = _currentScene.WithUpdatedTimestamp(now);
                var sceneSave = await _sceneRepository.SaveAsync(dir, updatedScene, cancellationToken);
                if (!sceneSave.IsSuccess)
                {
                    _lastError = sceneSave.Error;
                    return sceneSave;
                }

                _currentScene = updatedScene;
                _lastSavedScene = updatedScene;
            }

            if (profileDirty)
            {
                var updatedProj = _currentProject
                    .WithVisualProfile(_currentVisualProfile)
                    .WithUpdatedTimestamp(now);
                var projSave = await _projectRepository.SaveAsync(updatedProj, dir, cancellationToken);
                if (!projSave.IsSuccess)
                {
                    _lastError = projSave.Error;
                    return projSave;
                }

                _currentProject = updatedProj;
                _lastSavedVisualProfile = _currentVisualProfile;
                _workspace.UpdateProjectDocument(updatedProj);
            }

            return Result.Success();
        }
        finally
        {
            _isSaving = false;
            SyncWorkspaceDirty();
            RaiseStateChanged();
        }
    }

    public void DiscardUnsavedChanges()
    {
        if (_lastSavedScene is null) return;
        _history.Clear();
        _currentScene = _lastSavedScene;
        _currentVisualProfile = _lastSavedVisualProfile;
        EnsureActiveFloorValid();
        _lastError = null;
        SyncWorkspaceDirty();
        RaiseStateChanged();
    }

    public void ClearWarnings()
    {
        _warnings.Clear();
        RaiseStateChanged();
    }

    public void CloseEditor()
    {
        _history.Clear();
        _currentScene = null;
        _lastSavedScene = null;
        _currentProject = null;
        _activeFloorId = Guid.Empty;
        _hideUpperFloors = false;
        _isSaving = false;
        _warnings.Clear();
        _lastError = null;
        _workspace.SetDirtyState(false, WorkspaceMode.Gallery);
        RaiseStateChanged();
    }

    private Result<(SceneDocument Doc, List<AppWarning> Warnings)> ExecuteSceneCommand(SceneDocument doc, IAppCommand cmd)
    {
        var warnings = new List<AppWarning>();

        switch (cmd)
        {
            case RenameSceneCommand c:
            {
                var nameCheck = SceneDocument.ValidateName(c.NewName);
                if (!nameCheck.IsSuccess) return Fail(nameCheck.Error!);
                return Ok(doc.WithName(nameCheck.Value!), warnings);
            }

            case SetBasePlaneCommand c:
            {
                var bpCheck = BasePlaneConfig.Create(c.BasePlane.SizeMeters, c.BasePlane.Surface);
                if (!bpCheck.IsSuccess) return Fail(bpCheck.Error!);
                return Ok(doc.WithBasePlane(bpCheck.Value!), warnings);
            }

            case PlaceSceneObjectCommand c:
            {
                if (doc.Floors.All(f => f.Id != c.SceneObject.FloorId))
                    return Fail(ErrorCode.SceneFloorNotFound);

                var obj = c.SceneObject;
                if (obj.LightEmission is not null)
                {
                    var lightCount = SceneLightingBudget.CountLocalizedLights(doc.Objects, doc.Lights);
                    if (lightCount >= SceneLightingBudget.MaxLocalizedLights)
                        return Fail(ErrorCode.SceneLightLimitExceeded);

                    if (obj.LightEmission.CastShadow &&
                        SceneLightingBudget.CountShadowCastingLights(doc.Objects, doc.Lights) >= SceneLightingBudget.MaxShadowCastingLights)
                    {
                        obj = obj.WithLightEmission(obj.LightEmission.WithCastShadow(false));
                        warnings.Add(new AppWarning(WarningCode.ShadowBudgetAutoDisabled));
                    }
                }

                var objects = doc.Objects.Append(obj).ToArray();
                return Ok(doc.WithSceneGraph(objects: objects), warnings);
            }

            case TransformSceneObjectsCommand c:
            {
                var map = c.Updates.ToDictionary(u => u.ObjectId, u => u.Transform);
                var objects = doc.Objects.Select(o => map.TryGetValue(o.Id, out var tr) ? o.WithTransform(tr) : o).ToArray();
                return Ok(doc.WithSceneGraph(objects: objects), warnings);
            }

            case DuplicateSceneObjectsCommand c:
            {
                var selectedSet = c.SourceObjectIds.ToHashSet();
                var sources = doc.Objects.Where(o => selectedSet.Contains(o.Id)).ToList();
                if (sources.Count == 0) return Ok(doc, warnings);

                var addedLights = sources.Count(o => o.LightEmission is not null);
                var currentLights = SceneLightingBudget.CountLocalizedLights(doc.Objects, doc.Lights);
                if (currentLights + addedLights > SceneLightingBudget.MaxLocalizedLights)
                    return Fail(ErrorCode.SceneLightLimitExceeded);

                var currentShadows = SceneLightingBudget.CountShadowCastingLights(doc.Objects, doc.Lights);
                var newGroups = doc.Groups.ToList();
                var groupIdMap = new Dictionary<Guid, Guid>();

                if (c.NewGroupIdMap is not null)
                {
                    foreach (var grp in doc.Groups)
                    {
                        var members = doc.Objects.Where(o => o.GroupId == grp.Id).ToArray();
                        if (members.Length >= 2 && members.All(m => selectedSet.Contains(m.Id)) &&
                            c.NewGroupIdMap.TryGetValue(grp.Id, out var newGrpId))
                        {
                            groupIdMap[grp.Id] = newGrpId;
                            newGroups.Add(SceneObjectGroup.Create(newGrpId, grp.Name, grp.FloorId, grp.IsVisibleInEditor).Value!);
                        }
                    }
                }

                var objects = doc.Objects.ToList();
                foreach (var src in sources)
                {
                    if (!c.NewObjectIdMap.TryGetValue(src.Id, out var newId) || newId == Guid.Empty)
                        continue;

                    Guid? clonedGrpId = src.GroupId is not null && groupIdMap.TryGetValue(src.GroupId.Value, out var mappedGrp)
                        ? mappedGrp
                        : null;

                    var cloned = src.CloneWithNewId(newId, c.PositionOffset, clonedGrpId);
                    if (cloned.LightEmission?.CastShadow == true)
                    {
                        if (currentShadows >= SceneLightingBudget.MaxShadowCastingLights)
                        {
                            cloned = cloned.WithLightEmission(cloned.LightEmission.WithCastShadow(false));
                            warnings.Add(new AppWarning(WarningCode.ShadowBudgetAutoDisabled));
                        }
                        else
                        {
                            currentShadows++;
                        }
                    }

                    objects.Add(cloned);
                }

                return Ok(doc.WithSceneGraph(objects: objects, groups: newGroups), warnings);
            }

            case RemoveSceneObjectsCommand c:
            {
                var removeSet = c.ObjectIds.ToHashSet();
                var remaining = doc.Objects.Where(o => !removeSet.Contains(o.Id)).ToList();
                var (cleanedObjects, cleanedGroups) = CleanupUndersizedGroups(remaining, doc.Groups.ToList());
                return Ok(doc.WithSceneGraph(objects: cleanedObjects, groups: cleanedGroups), warnings);
            }

            case SetSceneObjectsVisibilityCommand c:
            {
                var objSet = c.ObjectIds.ToHashSet();
                var grpSet = c.GroupIds.ToHashSet();
                var groups = doc.Groups
                    .Select(g => grpSet.Contains(g.Id) ? g.WithVisibility(c.IsVisibleInEditor) : g)
                    .ToArray();
                var objects = doc.Objects
                    .Select(o => (objSet.Contains(o.Id) || (o.GroupId is not null && grpSet.Contains(o.GroupId.Value)))
                        ? o.WithVisibility(c.IsVisibleInEditor)
                        : o)
                    .ToArray();
                return Ok(doc.WithSceneGraph(objects: objects, groups: groups), warnings);
            }

            case SetSceneObjectInteractiveStateCommand c:
            {
                var objects = doc.Objects.Select(o =>
                {
                    if (o.Id != c.ObjectId) return o;
                    var emission = o.LightEmission is not null && c.InteractiveState.DefaultLightOn is not null
                        ? o.LightEmission.WithIsDefaultOn(c.InteractiveState.DefaultLightOn.Value)
                        : o.LightEmission;
                    return o.WithInteractiveState(c.InteractiveState, emission);
                }).ToArray();
                return Ok(doc.WithSceneGraph(objects: objects), warnings);
            }

            case SetSceneObjectLightEmissionCommand c:
            {
                var target = doc.Objects.FirstOrDefault(o => o.Id == c.ObjectId);
                if (target is null) return Ok(doc, warnings);

                if (target.LightEmission is null &&
                    SceneLightingBudget.CountLocalizedLights(doc.Objects, doc.Lights) >= SceneLightingBudget.MaxLocalizedLights)
                {
                    return Fail(ErrorCode.SceneLightLimitExceeded);
                }

                var wasShadow = target.LightEmission?.CastShadow == true;
                if (c.LightEmission.CastShadow && !wasShadow &&
                    SceneLightingBudget.CountShadowCastingLights(doc.Objects, doc.Lights) >= SceneLightingBudget.MaxShadowCastingLights)
                {
                    return Fail(ErrorCode.SceneShadowLightLimitExceeded);
                }

                var objects = doc.Objects
                    .Select(o => o.Id == c.ObjectId ? o.WithLightEmission(c.LightEmission) : o)
                    .ToArray();
                return Ok(doc.WithSceneGraph(objects: objects), warnings);
            }

            case GroupSceneObjectsCommand c:
            {
                var targetIds = c.ObjectIds.Distinct().ToHashSet();
                var members = doc.Objects.Where(o => targetIds.Contains(o.Id)).ToList();
                if (members.Count < 2)
                    return Fail(ErrorCode.GroupRequiresAtLeastTwoObjects);

                var floorId = members[0].FloorId;
                if (members.Any(m => m.FloorId != floorId))
                    return Fail(ErrorCode.GroupRequiresSameFloor);

                // Strictly flat grouping: absorb any members already in existing groups on the same floor.
                var newGroupRes = SceneObjectGroup.Create(c.GroupId, c.GroupName, floorId, true);
                if (!newGroupRes.IsSuccess) return Fail(newGroupRes.Error!);

                var objects = doc.Objects
                    .Select(o => targetIds.Contains(o.Id) ? o.WithGroup(c.GroupId) : o)
                    .ToList();
                var groups = doc.Groups.Append(newGroupRes.Value!).ToList();
                var (cleanedObjects, cleanedGroups) = CleanupUndersizedGroups(objects, groups);
                return Ok(doc.WithSceneGraph(objects: cleanedObjects, groups: cleanedGroups), warnings);
            }

            case UngroupSceneObjectsCommand c:
            {
                if (doc.Groups.All(g => g.Id != c.GroupId))
                    return Ok(doc, warnings);

                var groups = doc.Groups.Where(g => g.Id != c.GroupId).ToArray();
                var objects = doc.Objects
                    .Select(o => o.GroupId == c.GroupId ? o.WithGroup(null) : o)
                    .ToArray();
                return Ok(doc.WithSceneGraph(objects: objects, groups: groups), warnings);
            }

            case MoveSceneItemsToFloorCommand c:
            {
                if (doc.Floors.All(f => f.Id != c.TargetFloorId))
                    return Fail(ErrorCode.SceneFloorNotFound);

                var grpSet = c.GroupIds.ToHashSet();
                var objSet = c.ObjectIds.ToHashSet();
                var lightSet = c.LightIds.ToHashSet();

                // Moving any member of a group moves the whole group atomically to keep floor consistency.
                foreach (var o in doc.Objects)
                {
                    if (objSet.Contains(o.Id) && o.GroupId is not null)
                    {
                        grpSet.Add(o.GroupId.Value);
                    }
                }

                var groups = doc.Groups
                    .Select(g => grpSet.Contains(g.Id) ? g.WithFloor(c.TargetFloorId) : g)
                    .ToArray();
                var objects = doc.Objects
                    .Select(o =>
                    {
                        if (o.GroupId is not null && grpSet.Contains(o.GroupId.Value))
                            return o.WithFloor(c.TargetFloorId, o.GroupId);
                        if (objSet.Contains(o.Id))
                            return o.WithFloor(c.TargetFloorId, null);
                        return o;
                    })
                    .ToArray();
                var lights = doc.Lights
                    .Select(l => lightSet.Contains(l.Id) ? l.WithFloor(c.TargetFloorId) : l)
                    .ToArray();

                return Ok(doc.WithSceneGraph(objects: objects, groups: groups, lights: lights), warnings);
            }

            case AddSceneFloorCommand c:
            {
                if (doc.Floors.Count >= FloorDefinition.MaxFloors)
                    return Fail(ErrorCode.SceneFloorLimitExceeded);

                var floorRes = FloorDefinition.Create(c.FloorId, doc.Floors.Count, c.Name, c.HeightMeters);
                if (!floorRes.IsSuccess) return Fail(floorRes.Error!);

                return Ok(doc.WithSceneGraph(floors: doc.Floors.Append(floorRes.Value!).ToArray()), warnings);
            }

            case RenameSceneFloorCommand c:
            {
                var trimmed = (c.NewName ?? string.Empty).Trim();
                if (trimmed.Length == 0) return Fail(ErrorCode.FloorNameEmpty);
                if (trimmed.Length > FloorDefinition.MaxNameLength) trimmed = trimmed[..FloorDefinition.MaxNameLength].TrimEnd();

                if (doc.Floors.All(f => f.Id != c.FloorId))
                    return Fail(ErrorCode.SceneFloorNotFound);

                var floors = doc.Floors.Select(f => f.Id == c.FloorId ? f.WithName(trimmed) : f).ToArray();
                return Ok(doc.WithSceneGraph(floors: floors), warnings);
            }

            case SetSceneFloorHeightCommand c:
            {
                if (!float.IsFinite(c.HeightMeters) || c.HeightMeters < FloorDefinition.MinHeightMeters || c.HeightMeters > FloorDefinition.MaxHeightMeters)
                    return Fail(ErrorCode.InvalidFloorHeight);

                if (doc.Floors.All(f => f.Id != c.FloorId))
                    return Fail(ErrorCode.SceneFloorNotFound);

                var floors = doc.Floors.Select(f => f.Id == c.FloorId ? f.WithHeight(c.HeightMeters) : f).ToArray();
                return Ok(doc.WithSceneGraph(floors: floors), warnings);
            }

            case RemoveSceneFloorCommand c:
            {
                if (doc.Floors.All(f => f.Id != c.FloorId))
                    return Fail(ErrorCode.SceneFloorNotFound);

                if (doc.Floors.Count <= FloorDefinition.MinFloors)
                    return Fail(ErrorCode.SceneCannotDeleteLastFloor);

                var floors = doc.Floors
                    .Where(f => f.Id != c.FloorId)
                    .OrderBy(f => f.Index)
                    .Select((f, i) => f.WithIndex(i))
                    .ToArray();
                var objects = doc.Objects.Where(o => o.FloorId != c.FloorId).ToArray();
                var groups = doc.Groups.Where(g => g.FloorId != c.FloorId).ToArray();
                var lights = doc.Lights.Where(l => l.FloorId != c.FloorId).ToArray();
                return Ok(doc.WithSceneGraph(floors, objects, groups, lights), warnings);
            }

            case ApplyAtmospherePresetCommand c:
                return Ok(doc.WithAtmosphere(AtmosphereConfig.FromPreset(c.Preset)), warnings);

            case UpdateAtmosphereSettingsCommand c:
                return Ok(doc.WithAtmosphere(c.Atmosphere), warnings);

            case AddSceneLightCommand c:
            {
                if (doc.Floors.All(f => f.Id != c.Light.FloorId))
                    return Fail(ErrorCode.SceneFloorNotFound);

                if (SceneLightingBudget.CountLocalizedLights(doc.Objects, doc.Lights) >= SceneLightingBudget.MaxLocalizedLights)
                    return Fail(ErrorCode.SceneLightLimitExceeded);

                if (c.Light.Emission.CastShadow &&
                    SceneLightingBudget.CountShadowCastingLights(doc.Objects, doc.Lights) >= SceneLightingBudget.MaxShadowCastingLights)
                {
                    return Fail(ErrorCode.SceneShadowLightLimitExceeded);
                }

                return Ok(doc.WithSceneGraph(lights: doc.Lights.Append(c.Light).ToArray()), warnings);
            }

            case UpdateSceneLightCommand c:
            {
                var existing = doc.Lights.FirstOrDefault(l => l.Id == c.LightId);
                if (existing is null) return Ok(doc, warnings);

                if (c.Emission.CastShadow && !existing.Emission.CastShadow &&
                    SceneLightingBudget.CountShadowCastingLights(doc.Objects, doc.Lights) >= SceneLightingBudget.MaxShadowCastingLights)
                {
                    return Fail(ErrorCode.SceneShadowLightLimitExceeded);
                }

                var updatedRes = SceneLight.Create(existing.Id, c.Label, existing.FloorId, existing.Position, c.PitchDeg, c.YawDeg, c.Emission, existing.IsVisibleInEditor);
                if (!updatedRes.IsSuccess) return Fail(updatedRes.Error!);

                var lights = doc.Lights.Select(l => l.Id == c.LightId ? updatedRes.Value! : l).ToArray();
                return Ok(doc.WithSceneGraph(lights: lights), warnings);
            }

            case MoveSceneLightCommand c:
            {
                if (!SceneTransform.IsPositionValid(c.Position))
                    return Fail(ErrorCode.InvalidSceneTransform);

                var lights = doc.Lights.Select(l => l.Id == c.LightId ? l.WithPosition(c.Position) : l).ToArray();
                return Ok(doc.WithSceneGraph(lights: lights), warnings);
            }

            case SetSceneLightVisibilityCommand c:
            {
                var lights = doc.Lights.Select(l => l.Id == c.LightId ? l.WithVisibility(c.IsVisibleInEditor) : l).ToArray();
                return Ok(doc.WithSceneGraph(lights: lights), warnings);
            }

            case RemoveSceneLightCommand c:
            {
                var lights = doc.Lights.Where(l => l.Id != c.LightId).ToArray();
                return Ok(doc.WithSceneGraph(lights: lights), warnings);
            }

            case SetSceneObjectLabelCommand c:
            {
                var objects = doc.Objects.Select(o => o.Id == c.ObjectId ? o.WithLabel(c.Label) : o).ToArray();
                return Ok(doc.WithSceneGraph(objects: objects), warnings);
            }

            default:
                return Fail(new AppError(ErrorCode.IncompatibleAsset, "unknown_command"));
        }
    }

    private static (SceneObject[] Objects, SceneObjectGroup[] Groups) CleanupUndersizedGroups(
        List<SceneObject> objects,
        List<SceneObjectGroup> groups)
    {
        var counts = objects
            .Where(o => o.GroupId is not null)
            .GroupBy(o => o.GroupId!.Value)
            .ToDictionary(g => g.Key, g => g.Count());

        var dissolved = groups
            .Where(g => !counts.TryGetValue(g.Id, out var cnt) || cnt < 2)
            .Select(g => g.Id)
            .ToHashSet();

        if (dissolved.Count == 0)
        {
            return (objects.ToArray(), groups.ToArray());
        }

        var cleanedObjects = objects
            .Select(o => o.GroupId is not null && dissolved.Contains(o.GroupId.Value) ? o.WithGroup(null) : o)
            .ToArray();
        var cleanedGroups = groups
            .Where(g => !dissolved.Contains(g.Id))
            .ToArray();
        return (cleanedObjects, cleanedGroups);
    }

    private void EnsureActiveFloorValid()
    {
        if (_currentScene is not null && _currentScene.Floors.All(f => f.Id != _activeFloorId))
        {
            _activeFloorId = _currentScene.Floors[0].Id;
        }
    }

    private bool ComputeIsDirty() =>
        _currentScene is not null &&
        (_lastSavedScene is null ||
         !_currentScene.StructurallyEquals(_lastSavedScene) ||
         _currentVisualProfile != _lastSavedVisualProfile);

    private void SyncWorkspaceDirty()
    {
        if (_currentScene is null) return;
        _workspace.SetDirtyState(ComputeIsDirty(), _isSaving ? WorkspaceMode.Saving : (ComputeIsDirty() ? WorkspaceMode.EditorDirty : WorkspaceMode.EditorClean));
    }

    private SceneEditorState BuildState()
    {
        if (_currentScene is null)
        {
            return SceneEditorState.Closed();
        }

        return new SceneEditorState(
            _currentScene,
            _currentVisualProfile,
            _activeFloorId,
            _hideUpperFloors,
            ComputeIsDirty(),
            _isSaving,
            _history.CanUndo,
            _history.CanRedo,
            SceneLightingBudget.CountLocalizedLights(_currentScene.Objects, _currentScene.Lights),
            SceneLightingBudget.CountShadowCastingLights(_currentScene.Objects, _currentScene.Lights),
            _warnings.ToArray(),
            _lastError);
    }

    private void RaiseStateChanged() => StateChanged?.Invoke(this, BuildState());

    private static Result<(SceneDocument Doc, List<AppWarning> Warnings)> Ok(SceneDocument doc, List<AppWarning> warnings) =>
        Result<(SceneDocument, List<AppWarning>)>.Success((doc, warnings));

    private static Result<(SceneDocument Doc, List<AppWarning> Warnings)> Fail(ErrorCode code) =>
        Result<(SceneDocument, List<AppWarning>)>.Failure(code);

    private static Result<(SceneDocument Doc, List<AppWarning> Warnings)> Fail(AppError err) =>
        Result<(SceneDocument, List<AppWarning>)>.Failure(err);
}
