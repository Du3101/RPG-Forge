using RpgForge.Application.Abstractions;
using RpgForge.Application.Commands;
using RpgForge.Domain.Characters;
using RpgForge.Domain.Common;
using RpgForge.Domain.Dice;
using RpgForge.Domain.Projects;
using RpgForge.Domain.Scenes;
using RpgForge.Domain.Sessions;

namespace RpgForge.Application.Services;

public sealed class SessionModeService : ISessionModeService
{
    private readonly IProjectWorkspaceService _workspace;
    private readonly IProjectRepository _projectRepository;
    private readonly ISessionRepository _sessionRepository;
    private readonly IDiceRollerService _diceRoller;
    private readonly IClock _clock;
    private readonly IIdGenerator _ids;
    private readonly Func<Guid, CharacterRole?>? _characterRoleResolver;
    private readonly UndoRedoHistory<SessionDocument> _history = new(UndoRedoHistory<SessionDocument>.DefaultMaxSteps);
    private readonly Dictionary<Guid, SceneDocument> _knownScenes = new();

    private SessionDocument? _currentSession;
    private SessionDocument? _lastSavedSession;
    private SceneDocument? _activeScene;
    private bool _isActiveSceneMissing;
    private ProjectDocument? _currentProject;
    private VisualProfile _currentVisualProfile = VisualProfile.Clean;
    private VisualProfile _lastSavedVisualProfile = VisualProfile.Clean;
    private Guid _activeFloorId;
    private bool _hideUpperFloors;
    private bool _isSaving;
    private List<AppWarning> _warnings = [];
    private AppError? _lastError;

    public SessionModeState CurrentState => BuildState();
    public event EventHandler<SessionModeState>? StateChanged;

    public SessionModeService(
        IProjectWorkspaceService workspace,
        IProjectRepository projectRepository,
        ISessionRepository sessionRepository,
        IDiceRollerService diceRoller,
        IClock clock,
        IIdGenerator ids,
        Func<Guid, CharacterRole?>? characterRoleResolver = null)
    {
        _workspace = workspace ?? throw new ArgumentNullException(nameof(workspace));
        _projectRepository = projectRepository ?? throw new ArgumentNullException(nameof(projectRepository));
        _sessionRepository = sessionRepository ?? throw new ArgumentNullException(nameof(sessionRepository));
        _diceRoller = diceRoller ?? throw new ArgumentNullException(nameof(diceRoller));
        _clock = clock ?? throw new ArgumentNullException(nameof(clock));
        _ids = ids ?? throw new ArgumentNullException(nameof(ids));
        _characterRoleResolver = characterRoleResolver;
    }

    public void CacheScene(SceneDocument scene)
    {
        ArgumentNullException.ThrowIfNull(scene);
        _knownScenes[scene.Id] = scene;
    }

    public void OpenSession(
        SessionDocument session,
        SceneDocument? activeScene,
        ProjectDocument project,
        IReadOnlyList<AppWarning>? initialWarnings = null)
    {
        _history.Clear();
        _knownScenes.Clear();
        _warnings = initialWarnings?.ToList() ?? [];
        _currentProject = project;
        _currentVisualProfile = project.VisualProfile;
        _lastSavedVisualProfile = project.VisualProfile;
        _isSaving = false;
        _lastError = null;
        _hideUpperFloors = false;

        if (activeScene is not null)
        {
            _knownScenes[activeScene.Id] = activeScene;
            _activeScene = activeScene;
            _isActiveSceneMissing = false;
            _activeFloorId = GetGroundFloorId(activeScene);
            var (reconciled, movedAny) = ReconcileTokenFloors(session, activeScene);
            _currentSession = reconciled;
            _lastSavedSession = session;
            if (movedAny)
            {
                AddWarningUnique(WarningCode.SessionTokenFloorFallbackApplied);
            }
        }
        else
        {
            _activeScene = null;
            _isActiveSceneMissing = true;
            _activeFloorId = session.Tokens.FirstOrDefault()?.FloorId ?? Guid.Empty;
            _currentSession = session;
            _lastSavedSession = session;
            AddWarningUnique(WarningCode.MissingSessionBaseScene);
        }

        SyncWorkspaceDirty();
        RaiseStateChanged();
    }

    public Result ApplyCommand(IAppCommand command)
    {
        if (_currentSession is null || _currentProject is null)
        {
            return Result.Failure(ErrorCode.NoOpenProject);
        }

        if (command is SetVisualProfileCommand profileCmd)
        {
            if (!Enum.IsDefined(profileCmd.Profile))
            {
                return Result.Failure(ErrorCode.ProjectFileCorrupted, "visualProfile");
            }

            if (_currentVisualProfile != profileCmd.Profile)
            {
                _currentVisualProfile = profileCmd.Profile;
                _lastError = null;
                SyncWorkspaceDirty();
                RaiseStateChanged();
            }

            return Result.Success();
        }

        if (command is RollDiceCommand rollCmd)
        {
            var rollRes = RollDice(rollCmd.RawExpression, rollCmd.ActorId);
            return rollRes.IsSuccess ? Result.Success() : Result.Failure(rollRes.Error!);
        }

        if (command is ClearDiceHistoryCommand)
        {
            if (_currentSession.DiceHistory.Count > 0)
            {
                _currentSession = _currentSession.WithClearedDiceHistory();
                _lastError = null;
                SyncWorkspaceDirty();
                RaiseStateChanged();
            }

            return Result.Success();
        }

        var before = _currentSession;
        var applied = ExecuteSessionCommand(before, command);
        if (!applied.IsSuccess)
        {
            _lastError = applied.Error;
            RaiseStateChanged();
            return Result.Failure(applied.Error!);
        }

        var after = applied.Value!;
        if (!before.StructurallyEquals(after, includeDiceHistory: false))
        {
            _currentSession = after.WithDiceHistory(before.DiceHistory);
            _history.Push(command, before, _currentSession);
            SyncActiveSceneFromCurrentSession();
            EnsureActiveFloorValid();
            _lastError = null;
            SyncWorkspaceDirty();
            RaiseStateChanged();
        }

        return Result.Success();
    }

    public Result<DiceRollResult> RollDice(string rawExpression, Guid? actorId = null)
    {
        if (_currentSession is null || _currentProject is null)
        {
            return Result<DiceRollResult>.Failure(ErrorCode.NoOpenProject);
        }

        var evalRes = _diceRoller.Evaluate(rawExpression, actorId);
        if (!evalRes.IsSuccess)
        {
            _lastError = evalRes.Error;
            RaiseStateChanged();
            return evalRes;
        }

        _currentSession = _currentSession.WithDiceRollAdded(evalRes.Value!);
        _lastError = null;
        SyncWorkspaceDirty();
        RaiseStateChanged();
        return evalRes;
    }

    public void SetActiveFloor(Guid floorId)
    {
        if (_activeScene is null || _activeScene.Floors.All(f => f.Id != floorId))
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

    public void SetHudDensityMode(TokenHudDensityMode mode)
    {
        if (_currentSession is null || _currentProject is null || !Enum.IsDefined(mode))
        {
            return;
        }

        var cmd = new UpdateTacticalGridCommand(
            _ids.NewId(),
            _clock.UtcNow,
            null,
            _currentProject.Id,
            _currentSession.TacticalGrid,
            mode);
        ApplyCommand(cmd);
    }

    public void UpdateActiveSceneContext(SceneDocument? scene, bool isMissing)
    {
        if (scene is not null)
        {
            _knownScenes[scene.Id] = scene;
        }

        _activeScene = isMissing ? null : scene;
        _isActiveSceneMissing = isMissing;

        if (_activeScene is not null)
        {
            if (_currentSession is not null)
            {
                var (reconciled, movedAny) = ReconcileTokenFloors(_currentSession, _activeScene);
                _currentSession = reconciled;
                if (movedAny)
                {
                    AddWarningUnique(WarningCode.SessionTokenFloorFallbackApplied);
                }
            }

            if (_activeScene.Floors.All(f => f.Id != _activeFloorId))
            {
                _activeFloorId = GetGroundFloorId(_activeScene);
            }
        }
        else if (isMissing && _currentSession is not null)
        {
            _knownScenes.Remove(_currentSession.ActiveSceneId);
            AddWarningUnique(WarningCode.MissingSessionBaseScene);
        }

        RaiseStateChanged();
    }

    public void SyncCharacterRename(Guid characterId, string previousName, string newName)
    {
        if (_currentSession is null || string.IsNullOrWhiteSpace(newName))
        {
            return;
        }

        var idWire = characterId.ToString("D");
        var matchingCount = 0;
        var changed = false;
        var updatedTokens = _currentSession.Tokens.Select(t =>
        {
            if (t.SourceKind == SessionTokenSourceKind.ProjectCharacter &&
                string.Equals(t.SourceId, idWire, StringComparison.OrdinalIgnoreCase))
            {
                matchingCount++;
                if (string.Equals(t.DisplayName, previousName, StringComparison.Ordinal))
                {
                    changed = true;
                    return t.WithDisplayName(newName.Trim());
                }
            }

            return t;
        }).ToArray();

        if (matchingCount > 1)
        {
            AddWarningUnique(WarningCode.QuickSheetSharedByMultipleTokens);
        }

        if (changed)
        {
            _currentSession = _currentSession.WithTokens(updatedTokens);
            SyncWorkspaceDirty();
        }

        RaiseStateChanged();
    }

    public bool Undo()
    {
        if (_currentSession is null) return false;
        var entry = _history.Undo();
        if (entry is null) return false;

        var liveDice = _currentSession.DiceHistory;
        _currentSession = entry.Before.WithDiceHistory(liveDice);
        SyncActiveSceneFromCurrentSession();
        EnsureActiveFloorValid();
        _lastError = null;
        SyncWorkspaceDirty();
        RaiseStateChanged();
        return true;
    }

    public bool Redo()
    {
        if (_currentSession is null) return false;
        var entry = _history.Redo();
        if (entry is null) return false;

        var liveDice = _currentSession.DiceHistory;
        _currentSession = entry.After.WithDiceHistory(liveDice);
        SyncActiveSceneFromCurrentSession();
        EnsureActiveFloorValid();
        _lastError = null;
        SyncWorkspaceDirty();
        RaiseStateChanged();
        return true;
    }

    public async Task<Result> SaveAsync(CancellationToken cancellationToken = default)
    {
        var dir = _workspace.CurrentState.ProjectDirectory;
        if (_currentSession is null || _currentProject is null || string.IsNullOrWhiteSpace(dir))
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

        var nameCheck = SessionDocument.ValidateName(_currentSession.Name);
        if (!nameCheck.IsSuccess)
        {
            _lastError = nameCheck.Error;
            RaiseStateChanged();
            return Result.Failure(nameCheck.Error!);
        }

        var sessionDirty = _lastSavedSession is null || !_currentSession.StructurallyEquals(_lastSavedSession, includeDiceHistory: true);
        var profileDirty = _currentVisualProfile != _lastSavedVisualProfile;
        if (!sessionDirty && !profileDirty)
        {
            return Result.Success();
        }

        _isSaving = true;
        _lastError = null;
        RaiseStateChanged();

        try
        {
            var now = _clock.UtcNow;

            if (sessionDirty)
            {
                var updatedSession = _currentSession.WithUpdatedTimestamp(now);
                var saveRes = await _sessionRepository.SaveAsync(dir, updatedSession, cancellationToken);
                if (!saveRes.IsSuccess)
                {
                    _lastError = saveRes.Error;
                    return saveRes;
                }

                _currentSession = updatedSession;
                _lastSavedSession = updatedSession;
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
        if (_lastSavedSession is null) return;
        _history.Clear();
        _currentSession = _lastSavedSession;
        _currentVisualProfile = _lastSavedVisualProfile;
        SyncActiveSceneFromCurrentSession();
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

    public void CloseSession()
    {
        _history.Clear();
        _knownScenes.Clear();
        _currentSession = null;
        _lastSavedSession = null;
        _activeScene = null;
        _isActiveSceneMissing = false;
        _currentProject = null;
        _activeFloorId = Guid.Empty;
        _hideUpperFloors = false;
        _isSaving = false;
        _warnings.Clear();
        _lastError = null;
        _workspace.SetDirtyState(false, WorkspaceMode.Gallery);
        RaiseStateChanged();
    }

    private Result<SessionDocument> ExecuteSessionCommand(SessionDocument doc, IAppCommand cmd)
    {
        switch (cmd)
        {
            case RenameSessionCommand c:
            {
                var nameCheck = SessionDocument.ValidateName(c.NewName);
                if (!nameCheck.IsSuccess) return Result<SessionDocument>.Failure(nameCheck.Error!);
                return Result<SessionDocument>.Success(doc.WithName(nameCheck.Value!));
            }

            case AddTokenCommand c:
            {
                var floorId = c.Token.FloorId;
                if (_activeScene is not null && _activeScene.Floors.All(f => f.Id != floorId))
                {
                    floorId = GetGroundFloorId(_activeScene);
                }

                var tokenRes = SessionToken.Create(
                    c.Token.Id,
                    c.Token.SourceKind,
                    c.Token.SourceId,
                    c.Token.DisplayName,
                    floorId,
                    ClampToSnap(doc.TacticalGrid, c.Token.Position),
                    c.Token.RotationYDeg,
                    c.Token.Scale,
                    c.Token.Pose,
                    c.Token.IsVisible,
                    c.Token.TintColorHex,
                    c.Token.Notes,
                    c.Token.TrackerBars,
                    c.Token.Conditions,
                    c.Token.OwnerActorId);
                if (!tokenRes.IsSuccess) return Result<SessionDocument>.Failure(tokenRes.Error!);

                if (doc.Tokens.Any(t => t.Id == tokenRes.Value!.Id))
                    return Result<SessionDocument>.Success(doc);

                return Result<SessionDocument>.Success(doc.WithTokens(doc.Tokens.Append(tokenRes.Value!).ToArray()));
            }

            case MoveTokenCommand c:
            {
                var target = FindToken(doc, c.TokenId);
                if (target is null) return Result<SessionDocument>.Failure(ErrorCode.TokenNotFound);

                var clamped = SessionToken.ClampPosition(c.Position);
                var posRes = SessionToken.ValidatePosition(clamped);
                if (!posRes.IsSuccess) return Result<SessionDocument>.Failure(posRes.Error!);

                var updated = doc.Tokens.Select(t => t.Id == c.TokenId ? t.WithPosition(posRes.Value!) : t).ToArray();
                return Result<SessionDocument>.Success(doc.WithTokens(updated));
            }

            case RotateTokenCommand c:
            {
                if (FindToken(doc, c.TokenId) is null) return Result<SessionDocument>.Failure(ErrorCode.TokenNotFound);
                if (!float.IsFinite(c.RotationYDeg)) return Result<SessionDocument>.Failure(ErrorCode.TokenInvalidPosition);

                var updated = doc.Tokens.Select(t => t.Id == c.TokenId ? t.WithRotation(c.RotationYDeg) : t).ToArray();
                return Result<SessionDocument>.Success(doc.WithTokens(updated));
            }

            case UpdateTokenDetailsCommand c:
            {
                if (FindToken(doc, c.TokenId) is null) return Result<SessionDocument>.Failure(ErrorCode.TokenNotFound);

                var nameRes = SessionToken.ValidateDisplayName(c.DisplayName);
                if (!nameRes.IsSuccess) return Result<SessionDocument>.Failure(nameRes.Error!);

                var scaleRes = SessionToken.ValidateScale(c.Scale);
                if (!scaleRes.IsSuccess) return Result<SessionDocument>.Failure(scaleRes.Error!);

                var notesRes = SessionToken.ValidateNotes(c.Notes);
                if (!notesRes.IsSuccess) return Result<SessionDocument>.Failure(notesRes.Error!);

                var updated = doc.Tokens.Select(t =>
                    t.Id == c.TokenId ? t.WithDetails(nameRes.Value!, scaleRes.Value!, c.TintColorHex, notesRes.Value!) : t).ToArray();
                return Result<SessionDocument>.Success(doc.WithTokens(updated));
            }

            case SetTokenPoseCommand c:
            {
                if (FindToken(doc, c.TokenId) is null) return Result<SessionDocument>.Failure(ErrorCode.TokenNotFound);
                if (!Enum.IsDefined(c.Pose)) return Result<SessionDocument>.Failure(ErrorCode.SessionFileCorrupted, "pose");

                var updated = doc.Tokens.Select(t => t.Id == c.TokenId ? t.WithPose(c.Pose) : t).ToArray();
                return Result<SessionDocument>.Success(doc.WithTokens(updated));
            }

            case SetTokenFloorCommand c:
            {
                if (FindToken(doc, c.TokenId) is null) return Result<SessionDocument>.Failure(ErrorCode.TokenNotFound);
                if (_activeScene is not null && _activeScene.Floors.All(f => f.Id != c.FloorId))
                    return Result<SessionDocument>.Failure(ErrorCode.SceneFloorNotFound);

                var posRes = SessionToken.ValidatePosition(SessionToken.ClampPosition(c.Position));
                if (!posRes.IsSuccess) return Result<SessionDocument>.Failure(posRes.Error!);

                var updated = doc.Tokens.Select(t => t.Id == c.TokenId ? t.WithFloorAndPosition(c.FloorId, posRes.Value!) : t).ToArray();
                return Result<SessionDocument>.Success(doc.WithTokens(updated));
            }

            case DuplicateTokenCommand c:
            {
                var src = FindToken(doc, c.SourceTokenId);
                if (src is null) return Result<SessionDocument>.Failure(ErrorCode.TokenNotFound);

                var barIdx = 0;
                Guid NextBarId()
                {
                    if (c.NewBarIds is not null && barIdx < c.NewBarIds.Count && c.NewBarIds[barIdx] != Guid.Empty)
                    {
                        return c.NewBarIds[barIdx++];
                    }

                    barIdx++;
                    return _ids.NewId();
                }

                var newId = c.NewTokenId == Guid.Empty ? _ids.NewId() : c.NewTokenId;
                var existingNames = doc.Tokens.Select(t => t.DisplayName).ToArray();
                var copy = src.Duplicate(newId, NextBarId, c.CopyWord, existingNames);
                return Result<SessionDocument>.Success(doc.WithTokens(doc.Tokens.Append(copy).ToArray()));
            }

            case SetTokenVisibilityCommand c:
            {
                if (FindToken(doc, c.TokenId) is null) return Result<SessionDocument>.Failure(ErrorCode.TokenNotFound);

                var updated = doc.Tokens.Select(t => t.Id == c.TokenId ? t.WithVisibility(c.IsVisible) : t).ToArray();
                return Result<SessionDocument>.Success(doc.WithTokens(updated));
            }

            case RemoveTokenCommand c:
            {
                if (FindToken(doc, c.TokenId) is null) return Result<SessionDocument>.Failure(ErrorCode.TokenNotFound);

                var remainingTokens = doc.Tokens.Where(t => t.Id != c.TokenId).ToArray();
                var updatedInitiative = doc.Initiative.RemoveLinkedToken(c.TokenId);
                return Result<SessionDocument>.Success(doc.WithTokensAndInitiative(remainingTokens, updatedInitiative));
            }

            case UpdateTokenTrackersCommand c:
            {
                if (FindToken(doc, c.TokenId) is null) return Result<SessionDocument>.Failure(ErrorCode.TokenNotFound);

                var barsRes = SessionToken.ValidateTrackerBars(c.TrackerBars);
                if (!barsRes.IsSuccess) return Result<SessionDocument>.Failure(barsRes.Error!);

                var updated = doc.Tokens.Select(t => t.Id == c.TokenId ? t.WithTrackerBars(barsRes.Value!) : t).ToArray();
                return Result<SessionDocument>.Success(doc.WithTokens(updated));
            }

            case UpdateTokenConditionsCommand c:
            {
                if (FindToken(doc, c.TokenId) is null) return Result<SessionDocument>.Failure(ErrorCode.TokenNotFound);

                var condRes = SessionToken.ValidateConditions(c.Conditions);
                if (!condRes.IsSuccess) return Result<SessionDocument>.Failure(condRes.Error!);

                var updated = doc.Tokens.Select(t => t.Id == c.TokenId ? t.WithConditions(condRes.Value!) : t).ToArray();
                return Result<SessionDocument>.Success(doc.WithTokens(updated));
            }

            case ToggleInteractiveObjectCommand c:
            {
                var updatedOverrides = c.IsLight
                    ? doc.SceneOverrides.WithLightState(c.TargetId, c.NewState)
                    : doc.SceneOverrides.WithDoorState(c.TargetId, c.NewState);
                return Result<SessionDocument>.Success(doc.WithSceneOverrides(updatedOverrides));
            }

            case SetSceneElementSessionVisibilityCommand c:
            {
                SessionSceneOverrides updatedOverrides;
                if (c.RestoreAll)
                {
                    updatedOverrides = doc.SceneOverrides.ShowAllHidden();
                }
                else if (c.TargetId is Guid tid)
                {
                    updatedOverrides = c.IsGroup
                        ? doc.SceneOverrides.WithGroupVisibility(tid, c.IsVisible)
                        : doc.SceneOverrides.WithObjectVisibility(tid, c.IsVisible);
                }
                else
                {
                    return Result<SessionDocument>.Success(doc);
                }

                return Result<SessionDocument>.Success(doc.WithSceneOverrides(updatedOverrides));
            }

            case UpdateSessionAtmosphereCommand c:
                return Result<SessionDocument>.Success(
                    doc.WithSceneOverrides(doc.SceneOverrides.WithAtmosphereOverride(c.AtmosphereOverride)));

            case SwitchSessionSceneCommand c:
            {
                if (c.NewSceneId == Guid.Empty)
                {
                    return Result<SessionDocument>.Failure(ErrorCode.SceneNotFound);
                }

                var targetScene = _knownScenes.TryGetValue(c.NewSceneId, out var cached) ? cached : null;
                var targetGroundFloorId = targetScene is not null ? GetGroundFloorId(targetScene) : (_activeScene is not null ? GetGroundFloorId(_activeScene) : Guid.Empty);
                var planeHalf = targetScene is not null ? (int)targetScene.BasePlane.SizeMeters * 0.5f : 15.0f;
                var safeName = string.IsNullOrWhiteSpace(c.NewSceneName)
                    ? targetScene?.Name ?? doc.LastKnownSceneName
                    : c.NewSceneName.Trim();

                var keptTokens = SelectTokensForSceneSwitch(doc.Tokens, c.TokenPolicy, targetGroundFloorId, planeHalf);
                var keptIds = keptTokens.Select(t => t.Id).ToHashSet();
                var updatedInit = doc.Initiative.KeepOnlyLinkedTokensIn(keptIds);
                return Result<SessionDocument>.Success(doc.WithSwitchedScene(c.NewSceneId, safeName, keptTokens, updatedInit));
            }

            case UpdateTacticalGridCommand c:
            {
                var gridRes = TacticalGridConfig.Create(
                    c.Grid.IsVisible,
                    c.Grid.CellSizeMeters,
                    c.Grid.Opacity,
                    c.Grid.SnapTokensToGrid);
                if (!gridRes.IsSuccess) return Result<SessionDocument>.Failure(gridRes.Error!);

                if (c.HudDensityMode is TokenHudDensityMode mode && !Enum.IsDefined(mode))
                {
                    return Result<SessionDocument>.Failure(ErrorCode.SessionFileCorrupted, "hudDensityMode");
                }

                return Result<SessionDocument>.Success(doc.WithTacticalGrid(gridRes.Value!, c.HudDensityMode));
            }

            case AddInitiativeEntryCommand c:
            {
                var entryRes = InitiativeEntry.Create(
                    c.Entry.Id,
                    c.Entry.LinkedTokenId,
                    c.Entry.DisplayName,
                    c.Entry.NumericValue,
                    c.Entry.OrderLabel);
                if (!entryRes.IsSuccess) return Result<SessionDocument>.Failure(entryRes.Error!);

                return Result<SessionDocument>.Success(doc.WithInitiative(doc.Initiative.AddEntry(entryRes.Value!)));
            }

            case UpdateInitiativeEntryCommand c:
            {
                var updatedInit = doc.Initiative.UpdateEntry(c.EntryId, c.DisplayName, c.NumericValue, c.OrderLabel);
                if (!updatedInit.IsSuccess) return Result<SessionDocument>.Failure(updatedInit.Error!);
                return Result<SessionDocument>.Success(doc.WithInitiative(updatedInit.Value!));
            }

            case RemoveInitiativeEntryCommand c:
            {
                var updatedInit = doc.Initiative.RemoveEntry(c.EntryId);
                if (!updatedInit.IsSuccess) return Result<SessionDocument>.Failure(updatedInit.Error!);
                return Result<SessionDocument>.Success(doc.WithInitiative(updatedInit.Value!));
            }

            case ReorderInitiativeCommand c:
            {
                var updatedInit = doc.Initiative.Reorder(c.Kind, c.EntryId);
                if (!updatedInit.IsSuccess) return Result<SessionDocument>.Failure(updatedInit.Error!);
                return Result<SessionDocument>.Success(doc.WithInitiative(updatedInit.Value!));
            }

            case AdvanceInitiativeTurnCommand c:
                return Result<SessionDocument>.Success(doc.WithInitiative(doc.Initiative.AdvanceTurn(c.Direction)));

            case ResetInitiativeCommand:
                return Result<SessionDocument>.Success(doc.WithInitiative(doc.Initiative.Reset()));

            default:
                return Result<SessionDocument>.Failure(new AppError(ErrorCode.IncompatibleAsset, "unknown_command"));
        }
    }

    private IReadOnlyList<SessionToken> SelectTokensForSceneSwitch(
        IReadOnlyList<SessionToken> tokens,
        SceneSwitchTokenPolicy policy,
        Guid groundFloorId,
        float planeHalf)
    {
        if (policy == SceneSwitchTokenPolicy.ClearAll)
        {
            return Array.Empty<SessionToken>();
        }

        var kept = policy == SceneSwitchTokenPolicy.KeepAll
            ? tokens.ToList()
            : tokens.Where(IsProjectPc).ToList();

        if (kept.Count == 0)
        {
            return Array.Empty<SessionToken>();
        }

        const float spacing = 1.5f;
        var cols = Math.Max(1, (int)MathF.Ceiling(MathF.Sqrt(kept.Count)));
        var rows = (kept.Count + cols - 1) / cols;
        var halfW = (cols - 1) * spacing * 0.5f;
        var halfD = (rows - 1) * spacing * 0.5f;
        var bound = Math.Max(1.0f, planeHalf - 1.0f);

        var arranged = new SessionToken[kept.Count];
        for (var i = 0; i < kept.Count; i++)
        {
            var r = i / cols;
            var c = i % cols;
            var x = Math.Clamp(c * spacing - halfW, -bound, bound);
            var z = Math.Clamp(r * spacing - halfD, -bound, bound);
            var targetFloor = groundFloorId != Guid.Empty ? groundFloorId : kept[i].FloorId;
            arranged[i] = kept[i].WithFloorAndPosition(targetFloor, new Vec3Value(x, 0.0f, z));
        }

        return arranged;
    }

    private bool IsProjectPc(SessionToken token)
    {
        if (token.SourceKind != SessionTokenSourceKind.ProjectCharacter)
        {
            return false;
        }

        if (!Guid.TryParse(token.SourceId, out var charId))
        {
            return false;
        }

        return _characterRoleResolver?.Invoke(charId) == CharacterRole.Pc;
    }

    private static (SessionDocument Doc, bool MovedAny) ReconcileTokenFloors(SessionDocument session, SceneDocument scene)
    {
        var validFloors = scene.Floors.Select(f => f.Id).ToHashSet();
        var groundId = GetGroundFloorId(scene);
        var moved = false;

        var updated = session.Tokens.Select(t =>
        {
            if (!validFloors.Contains(t.FloorId))
            {
                moved = true;
                return t.WithFloorAndPosition(groundId, new Vec3Value(t.Position.X, 0.0f, t.Position.Z));
            }

            return t;
        }).ToArray();

        return moved ? (session.WithTokens(updated), true) : (session, false);
    }

    private static Guid GetGroundFloorId(SceneDocument scene) =>
        scene.Floors.OrderBy(f => f.Index).First().Id;

    private static Vec3Value ClampToSnap(TacticalGridConfig grid, Vec3Value pos)
    {
        var clamped = SessionToken.ClampPosition(pos);
        if (!grid.SnapTokensToGrid)
        {
            return clamped;
        }

        return SessionToken.ClampPosition(new Vec3Value(
            grid.SnapToCellCenter(clamped.X),
            clamped.Y,
            grid.SnapToCellCenter(clamped.Z)));
    }

    private static SessionToken? FindToken(SessionDocument doc, Guid tokenId) =>
        doc.Tokens.FirstOrDefault(t => t.Id == tokenId);

    private void SyncActiveSceneFromCurrentSession()
    {
        if (_currentSession is null) return;
        if (_knownScenes.TryGetValue(_currentSession.ActiveSceneId, out var cached))
        {
            _activeScene = cached;
            _isActiveSceneMissing = false;
        }
        else if (_activeScene is null || _activeScene.Id != _currentSession.ActiveSceneId)
        {
            _activeScene = null;
            _isActiveSceneMissing = true;
        }
    }

    private void EnsureActiveFloorValid()
    {
        if (_activeScene is not null && _activeScene.Floors.All(f => f.Id != _activeFloorId))
        {
            _activeFloorId = GetGroundFloorId(_activeScene);
        }
    }

    private void AddWarningUnique(WarningCode code)
    {
        if (_warnings.All(w => w.Code != code))
        {
            _warnings.Add(new AppWarning(code));
        }
    }

    private bool ComputeIsDirty() =>
        _currentSession is not null &&
        (_lastSavedSession is null ||
         !_currentSession.StructurallyEquals(_lastSavedSession, includeDiceHistory: true) ||
         _currentVisualProfile != _lastSavedVisualProfile);

    private void SyncWorkspaceDirty()
    {
        if (_currentSession is null) return;
        var dirty = ComputeIsDirty();
        _workspace.SetDirtyState(dirty, _isSaving ? WorkspaceMode.Saving : (dirty ? WorkspaceMode.EditorDirty : WorkspaceMode.EditorClean));
    }

    private SessionModeState BuildState()
    {
        if (_currentSession is null)
        {
            return SessionModeState.Closed();
        }

        return new SessionModeState(
            _currentSession,
            _activeScene,
            _isActiveSceneMissing,
            _currentVisualProfile,
            _activeFloorId,
            _hideUpperFloors,
            ComputeIsDirty(),
            _isSaving,
            _history.CanUndo,
            _history.CanRedo,
            _warnings.ToArray(),
            _lastError);
    }

    private void RaiseStateChanged() => StateChanged?.Invoke(this, BuildState());
}
