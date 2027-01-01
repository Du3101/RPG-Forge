using RpgForge.Application.Abstractions;
using RpgForge.Application.Commands;
using RpgForge.Domain.Assets;
using RpgForge.Domain.Characters;
using RpgForge.Domain.Common;
using RpgForge.Domain.Projects;

namespace RpgForge.Application.Services;

public sealed class CharacterEditorService : ICharacterEditorService
{
    private readonly IProjectWorkspaceService _workspaceService;
    private readonly IProjectRepository _projectRepository;
    private readonly ICharacterRepository _characterRepository;
    private readonly IAssetCatalog _catalog;
    private readonly IClock _clock;
    private readonly UndoRedoCommandHistory _history = new(UndoRedoCommandHistory.DefaultMaxSteps);

    private CharacterDocument? _lastSavedCharacter;
    private VisualProfile _lastSavedVisualProfile;
    private CharacterEditorState _currentState = CharacterEditorState.Closed();

    public CharacterEditorState CurrentState => _currentState;
    public UndoRedoCommandHistory History => _history;

    public event EventHandler<CharacterEditorState>? StateChanged;

    public CharacterEditorService(
        IProjectWorkspaceService workspaceService,
        IProjectRepository projectRepository,
        ICharacterRepository characterRepository,
        IAssetCatalog catalog,
        IClock clock)
    {
        _workspaceService = workspaceService;
        _projectRepository = projectRepository;
        _characterRepository = characterRepository;
        _catalog = catalog;
        _clock = clock;
    }

    public void OpenCharacter(
        CharacterDocument character,
        ProjectDocument project,
        IReadOnlyList<AppWarning>? initialWarnings = null)
    {
        _history.Clear();

        var warnings = initialWarnings?.ToList() ?? [];
        var (resolvedAppearance, hadFallback, fallbackWarning) = CharacterFallbackResolver.Resolve(character.Appearance, _catalog);
        var workingCharacter = hadFallback ? character.WithAppearance(resolvedAppearance) : character;

        if (hadFallback && fallbackWarning is not null && warnings.All(w => w.Code != fallbackWarning.Code))
        {
            warnings.Add(fallbackWarning);
        }

        // Opening an existing character with fallback keeps original on disk and marks IsDirty = true.
        _lastSavedCharacter = character;
        _lastSavedVisualProfile = project.VisualProfile;

        var isDirty = hadFallback;
        SetState(new CharacterEditorState(
            workingCharacter,
            project.VisualProfile,
            isDirty,
            IsSaving: false,
            CanUndo: false,
            CanRedo: false,
            ActiveWarnings: warnings,
            LastError: null));

        _workspaceService.SetDirtyState(isDirty, isDirty ? WorkspaceMode.EditorDirty : WorkspaceMode.EditorClean);
    }

    public Result ApplyCommand(IAppCommand command)
    {
        var project = _workspaceService.CurrentState.CurrentProject;
        if (_currentState.CurrentCharacter is null || project is null)
        {
            return Result.Failure(ErrorCode.NoOpenProject);
        }

        if (_currentState.IsSaving)
        {
            return Result.Failure(ErrorCode.SaveFailedIo, "save_in_progress");
        }

        if (command.TargetProjectId != project.Id)
        {
            return Result.Failure(ErrorCode.ProjectNotFound, "command_project_mismatch");
        }

        // VisualProfile stays intentionally OUTSIDE Undo/Redo stack, but participates in IsDirty & Discard.
        if (command is SetVisualProfileCommand profileCmd)
        {
            if (!Enum.IsDefined(profileCmd.Profile))
            {
                return Result.Failure(ErrorCode.IncompatibleAsset, "visualProfile");
            }

            if (_currentState.CurrentVisualProfile == profileCmd.Profile)
            {
                return Result.Success();
            }

            var isDirtyProfile = ComputeIsDirty(_currentState.CurrentCharacter, profileCmd.Profile);
            SetState(_currentState with
            {
                CurrentVisualProfile = profileCmd.Profile,
                IsDirty = isDirtyProfile,
                LastError = null
            });
            _workspaceService.SetDirtyState(isDirtyProfile);
            return Result.Success();
        }

        var current = _currentState.CurrentCharacter;
        var updatedResult = command switch
        {
            SelectSilhouetteCommand c when c.TargetCharacterId == current.Id => ApplySelectSilhouette(current, c),
            SetHeightScaleCommand c when c.TargetCharacterId == current.Id => ApplySetHeightScale(current, c),
            UpdateFaceCommand c when c.TargetCharacterId == current.Id => ApplyUpdateFace(current, c),
            EquipGarmentCommand c when c.TargetCharacterId == current.Id => ApplyEquipGarment(current, c),
            ToggleAccessoryCommand c when c.TargetCharacterId == current.Id => ApplyToggleAccessory(current, c),
            SetColorPaletteCommand c when c.TargetCharacterId == current.Id => ApplySetColorPalette(current, c),
            ApplyAppearancePresetCommand c when c.TargetCharacterId == current.Id => ApplyPreset(current, c),
            SetCharacterPoseCommand c when c.TargetCharacterId == current.Id => ApplySetPose(current, c),
            UpdateSheetFieldsCommand c when c.TargetCharacterId == current.Id => ApplyUpdateSheet(current, c),
            AddFreeFieldCommand c when c.TargetCharacterId == current.Id => ApplyAddFreeField(current, c),
            UpdateFreeFieldCommand c when c.TargetCharacterId == current.Id => ApplyUpdateFreeField(current, c),
            RemoveFreeFieldCommand c when c.TargetCharacterId == current.Id => ApplyRemoveFreeField(current, c),
            ReorderFreeFieldCommand c when c.TargetCharacterId == current.Id => ApplyReorderFreeField(current, c),
            _ => Result<CharacterDocument>.Failure(ErrorCode.IncompatibleAsset, "unknown_or_mismatched_command")
        };

        if (!updatedResult.IsSuccess)
        {
            return Result.Failure(updatedResult.Error!);
        }

        var updated = updatedResult.Value!;
        if (updated == current)
        {
            return Result.Success();
        }

        _history.Push(command, current, updated);
        var isDirty = ComputeIsDirty(updated, _currentState.CurrentVisualProfile);
        SetState(_currentState with
        {
            CurrentCharacter = updated,
            IsDirty = isDirty,
            CanUndo = _history.CanUndo,
            CanRedo = _history.CanRedo,
            LastError = null
        });
        _workspaceService.SetDirtyState(isDirty);
        return Result.Success();
    }

    public bool Undo()
    {
        if (_currentState.IsSaving || _currentState.CurrentCharacter is null)
        {
            return false;
        }

        var entry = _history.Undo();
        if (entry is null)
        {
            return false;
        }

        var isDirty = ComputeIsDirty(entry.Before, _currentState.CurrentVisualProfile);
        SetState(_currentState with
        {
            CurrentCharacter = entry.Before,
            IsDirty = isDirty,
            CanUndo = _history.CanUndo,
            CanRedo = _history.CanRedo,
            LastError = null
        });
        _workspaceService.SetDirtyState(isDirty);
        return true;
    }

    public bool Redo()
    {
        if (_currentState.IsSaving || _currentState.CurrentCharacter is null)
        {
            return false;
        }

        var entry = _history.Redo();
        if (entry is null)
        {
            return false;
        }

        var isDirty = ComputeIsDirty(entry.After, _currentState.CurrentVisualProfile);
        SetState(_currentState with
        {
            CurrentCharacter = entry.After,
            IsDirty = isDirty,
            CanUndo = _history.CanUndo,
            CanRedo = _history.CanRedo,
            LastError = null
        });
        _workspaceService.SetDirtyState(isDirty);
        return true;
    }

    public async Task<Result> SaveAsync(CancellationToken cancellationToken = default)
    {
        var wsState = _workspaceService.CurrentState;
        if (_currentState.CurrentCharacter is null || wsState.CurrentProject is null || string.IsNullOrWhiteSpace(wsState.ProjectDirectory))
        {
            return Result.Failure(ErrorCode.NoOpenProject);
        }

        if (_currentState.IsSaving)
        {
            return Result.Failure(ErrorCode.SaveFailedIo, "save_in_progress");
        }

        if (wsState.IsReadOnlyProject)
        {
            var roErr = new AppError(ErrorCode.SaveFailedPermission);
            SetState(_currentState with { LastError = roErr });
            return Result.Failure(roErr);
        }

        var character = _currentState.CurrentCharacter;
        if (string.IsNullOrWhiteSpace(character.Sheet.Name))
        {
            var nameErr = new AppError(ErrorCode.CharacterNameEmpty);
            SetState(_currentState with { LastError = nameErr });
            return Result.Failure(nameErr);
        }

        var now = _clock.UtcNow;
        var charChanged = _lastSavedCharacter is null || character != _lastSavedCharacter;
        var profileChanged = _currentState.CurrentVisualProfile != _lastSavedVisualProfile;

        if (!charChanged && !profileChanged)
        {
            return Result.Success();
        }

        SetState(_currentState with { IsSaving = true, LastError = null });
        _workspaceService.SetDirtyState(true, WorkspaceMode.Saving);

        var updatedChar = charChanged ? character.WithUpdatedTimestamp(now) : character;
        var updatedProj = profileChanged
            ? wsState.CurrentProject.WithVisualProfile(_currentState.CurrentVisualProfile).WithUpdatedTimestamp(now)
            : wsState.CurrentProject;

        // Conditional write order: characters/<id>.json first, then project.json v2 if VisualProfile changed.
        // Snapshots update independently after each successful write so partial failures preserve exact dirty state.
        if (charChanged)
        {
            var charSave = await _characterRepository.SaveAsync(wsState.ProjectDirectory, updatedChar, cancellationToken);
            if (!charSave.IsSuccess)
            {
                SetState(_currentState with { IsSaving = false, IsDirty = true, LastError = charSave.Error });
                _workspaceService.SetDirtyState(true, WorkspaceMode.SaveError);
                return charSave;
            }

            _lastSavedCharacter = updatedChar;
            character = updatedChar;
        }

        if (profileChanged)
        {
            var projSave = await _projectRepository.SaveAsync(updatedProj, wsState.ProjectDirectory, cancellationToken);
            if (!projSave.IsSuccess)
            {
                SetState(_currentState with
                {
                    CurrentCharacter = character,
                    IsSaving = false,
                    IsDirty = true,
                    LastError = projSave.Error
                });
                _workspaceService.SetDirtyState(true, WorkspaceMode.SaveError);
                return projSave;
            }

            _lastSavedVisualProfile = updatedProj.VisualProfile;
            _workspaceService.UpdateProjectDocument(updatedProj);
        }

        SetState(_currentState with
        {
            CurrentCharacter = character,
            CurrentVisualProfile = _lastSavedVisualProfile,
            IsSaving = false,
            IsDirty = false,
            CanUndo = _history.CanUndo,
            CanRedo = _history.CanRedo,
            LastError = null
        });
        _workspaceService.SetDirtyState(false, WorkspaceMode.EditorClean);
        return Result.Success();
    }

    public void DiscardUnsavedChanges()
    {
        if (_lastSavedCharacter is null)
        {
            return;
        }

        _history.Clear();
        SetState(_currentState with
        {
            CurrentCharacter = _lastSavedCharacter,
            CurrentVisualProfile = _lastSavedVisualProfile,
            IsDirty = false,
            IsSaving = false,
            CanUndo = false,
            CanRedo = false,
            LastError = null
        });
        _workspaceService.SetDirtyState(false, WorkspaceMode.EditorClean);
    }

    public void ClearWarnings()
    {
        if (_currentState.ActiveWarnings.Count == 0)
        {
            return;
        }

        SetState(_currentState with { ActiveWarnings = Array.Empty<AppWarning>() });
    }

    public void CloseEditor()
    {
        _history.Clear();
        _lastSavedCharacter = null;
        SetState(CharacterEditorState.Closed());
        if (_workspaceService.CurrentState.CurrentProject is not null)
        {
            _workspaceService.SetDirtyState(false, WorkspaceMode.Gallery);
        }
    }

    private bool ComputeIsDirty(CharacterDocument current, VisualProfile profile) =>
        _lastSavedCharacter is null || current != _lastSavedCharacter || profile != _lastSavedVisualProfile;

    private Result<CharacterDocument> ApplySelectSilhouette(CharacterDocument doc, SelectSilhouetteCommand cmd)
    {
        if (!BodySilhouetteId.IsCanonical(cmd.SilhouetteId) ||
            !_catalog.GetSilhouettes().Any(s => s.IsCompatibleWith(cmd.SilhouetteId)))
        {
            return Result<CharacterDocument>.Failure(ErrorCode.AssetNotFound, "silhouette");
        }

        var a = doc.Appearance;
        var checks = new[]
        {
            a.Face.HeadId, a.UpperPartId, a.LowerPartId, a.HandsPartId, a.FeetPartId
        }.Concat(a.ActiveAccessoryIds);

        foreach (var id in checks)
        {
            var def = _catalog.FindById(id);
            if (def is null || !def.IsCompatibleWith(cmd.SilhouetteId))
            {
                return Result<CharacterDocument>.Failure(ErrorCode.IncompatibleAsset, id);
            }
        }

        return Result<CharacterDocument>.Success(doc.WithAppearance(a.WithSilhouette(cmd.SilhouetteId)));
    }

    private static Result<CharacterDocument> ApplySetHeightScale(CharacterDocument doc, SetHeightScaleCommand cmd)
    {
        var updated = doc.Appearance.WithHeightScale(cmd.HeightScale);
        return updated.IsSuccess
            ? Result<CharacterDocument>.Success(doc.WithAppearance(updated.Value!))
            : Result<CharacterDocument>.Failure(updated.Error!);
    }

    private Result<CharacterDocument> ApplyUpdateFace(CharacterDocument doc, UpdateFaceCommand cmd)
    {
        var head = _catalog.FindById(cmd.HeadId);
        if (head is null || head.Category != AssetCategory.CharacterHead || !head.IsCompatibleWith(doc.Appearance.SilhouetteId))
        {
            return Result<CharacterDocument>.Failure(ErrorCode.IncompatibleAsset, "head");
        }

        if (!IsValidFaceLayer(cmd.EyesId, FaceLayerCategory.Eyes) ||
            !IsValidFaceLayer(cmd.EyebrowsId, FaceLayerCategory.Eyebrows) ||
            !IsValidFaceLayer(cmd.MouthId, FaceLayerCategory.Mouth) ||
            (!string.IsNullOrWhiteSpace(cmd.DetailId) && !IsValidFaceLayer(cmd.DetailId, FaceLayerCategory.Detail)))
        {
            return Result<CharacterDocument>.Failure(ErrorCode.IncompatibleAsset, "face_layer");
        }

        var faceRes = FaceConfig.Create(cmd.HeadId, cmd.EyesId, cmd.EyebrowsId, cmd.MouthId, cmd.DetailId);
        return faceRes.IsSuccess
            ? Result<CharacterDocument>.Success(doc.WithAppearance(doc.Appearance.WithFace(faceRes.Value!)))
            : Result<CharacterDocument>.Failure(faceRes.Error!);
    }

    private Result<CharacterDocument> ApplyEquipGarment(CharacterDocument doc, EquipGarmentCommand cmd)
    {
        var def = _catalog.FindById(cmd.AssetId);
        if (def is null)
        {
            return Result<CharacterDocument>.Failure(ErrorCode.AssetNotFound);
        }

        if (def.Category != AssetCategory.CharacterSegment ||
            !SlotNames.TryParseModularSlot(def.Slot, out var parsed) ||
            parsed != cmd.Slot ||
            !def.IsCompatibleWith(doc.Appearance.SilhouetteId))
        {
            return Result<CharacterDocument>.Failure(ErrorCode.IncompatibleAsset);
        }

        return Result<CharacterDocument>.Success(doc.WithAppearance(doc.Appearance.WithGarment(cmd.Slot, def.Id)));
    }

    private Result<CharacterDocument> ApplyToggleAccessory(CharacterDocument doc, ToggleAccessoryCommand cmd)
    {
        var def = _catalog.FindById(cmd.AssetId);
        if (def is null)
        {
            return Result<CharacterDocument>.Failure(ErrorCode.AssetNotFound);
        }

        if (def.Category != AssetCategory.CharacterAccessory ||
            !SlotNames.TryParseAccessorySlot(def.Slot, out var targetSlot) ||
            !def.IsCompatibleWith(doc.Appearance.SilhouetteId))
        {
            return Result<CharacterDocument>.Failure(ErrorCode.IncompatibleAsset);
        }

        var next = new List<string>(doc.Appearance.ActiveAccessoryIds);
        if (!cmd.IsEquipped)
        {
            next.RemoveAll(id => string.Equals(id, def.Id, StringComparison.Ordinal));
        }
        else
        {
            // Keep at most 1 active accessory per AccessorySlot (hair & headwear coexist cleanly; hidesHair is visual-only).
            next.RemoveAll(existingId =>
            {
                var existing = _catalog.FindById(existingId);
                return existing is not null &&
                       SlotNames.TryParseAccessorySlot(existing.Slot, out var slot) &&
                       slot == targetSlot;
            });
            next.Add(def.Id);
        }

        return Result<CharacterDocument>.Success(doc.WithAppearance(doc.Appearance.WithAccessories(next)));
    }

    private static Result<CharacterDocument> ApplySetColorPalette(CharacterDocument doc, SetColorPaletteCommand cmd)
    {
        var c = doc.Appearance.Colors;
        var res = CharacterColorPalette.Create(
            cmd.SkinHex ?? c.SkinHex.Value,
            cmd.EyesHex ?? c.EyesHex.Value,
            cmd.HairHex ?? c.HairHex.Value,
            cmd.UpperHex ?? c.UpperHex.Value,
            cmd.LowerHex ?? c.LowerHex.Value,
            cmd.HandsHex ?? c.HandsHex.Value,
            cmd.FeetHex ?? c.FeetHex.Value,
            cmd.AccessoryHex ?? c.AccessoryHex.Value);

        return res.IsSuccess
            ? Result<CharacterDocument>.Success(doc.WithAppearance(doc.Appearance.WithColors(res.Value!)))
            : Result<CharacterDocument>.Failure(res.Error!);
    }

    private Result<CharacterDocument> ApplyPreset(CharacterDocument doc, ApplyAppearancePresetCommand cmd)
    {
        var preset = _catalog.GetPresets().FirstOrDefault(p => string.Equals(p.Id, cmd.PresetId, StringComparison.Ordinal));
        if (preset is null)
        {
            return Result<CharacterDocument>.Failure(ErrorCode.AssetNotFound, "preset");
        }

        var (resolved, _, _) = CharacterFallbackResolver.Resolve(preset.TemplateAppearance, _catalog);
        return Result<CharacterDocument>.Success(doc.WithAppearance(resolved));
    }

    private static Result<CharacterDocument> ApplySetPose(CharacterDocument doc, SetCharacterPoseCommand cmd)
    {
        if (!Enum.IsDefined(cmd.Pose))
        {
            return Result<CharacterDocument>.Failure(ErrorCode.IncompatibleAsset, "pose");
        }

        return Result<CharacterDocument>.Success(doc.WithPose(cmd.Pose));
    }

    private static Result<CharacterDocument> ApplyUpdateSheet(CharacterDocument doc, UpdateSheetFieldsCommand cmd)
    {
        var s = doc.Sheet;
        var updated = s.WithFixedFields(
            cmd.Name ?? s.Name,
            cmd.Role ?? s.Role,
            cmd.Age ?? s.Age,
            cmd.Occupation ?? s.Occupation,
            cmd.PhysicalDescription ?? s.PhysicalDescription,
            cmd.Personality ?? s.Personality,
            cmd.Backstory ?? s.Backstory,
            cmd.Equipment ?? s.Equipment,
            cmd.Notes ?? s.Notes);

        return updated.IsSuccess
            ? Result<CharacterDocument>.Success(doc.WithSheet(updated.Value!))
            : Result<CharacterDocument>.Failure(updated.Error!);
    }

    private static Result<CharacterDocument> ApplyAddFreeField(CharacterDocument doc, AddFreeFieldCommand cmd)
    {
        var entryRes = FreeFieldEntry.Create(cmd.FieldId, cmd.Key, cmd.Value);
        if (!entryRes.IsSuccess)
        {
            return Result<CharacterDocument>.Failure(entryRes.Error!);
        }

        var list = doc.Sheet.FreeFields.ToList();
        list.Add(entryRes.Value!);
        var sheetRes = doc.Sheet.WithFreeFields(list);
        return sheetRes.IsSuccess
            ? Result<CharacterDocument>.Success(doc.WithSheet(sheetRes.Value!))
            : Result<CharacterDocument>.Failure(sheetRes.Error!);
    }

    private static Result<CharacterDocument> ApplyUpdateFreeField(CharacterDocument doc, UpdateFreeFieldCommand cmd)
    {
        var list = doc.Sheet.FreeFields.ToList();
        var idx = list.FindIndex(f => f.Id == cmd.FieldId);
        if (idx < 0)
        {
            return Result<CharacterDocument>.Failure(ErrorCode.CharacterFileCorrupted, "freeField_missing");
        }

        var updated = list[idx].WithUpdated(cmd.Key, cmd.Value);
        if (!updated.IsSuccess)
        {
            return Result<CharacterDocument>.Failure(updated.Error!);
        }

        list[idx] = updated.Value!;
        var sheetRes = doc.Sheet.WithFreeFields(list);
        return sheetRes.IsSuccess
            ? Result<CharacterDocument>.Success(doc.WithSheet(sheetRes.Value!))
            : Result<CharacterDocument>.Failure(sheetRes.Error!);
    }

    private static Result<CharacterDocument> ApplyRemoveFreeField(CharacterDocument doc, RemoveFreeFieldCommand cmd)
    {
        var list = doc.Sheet.FreeFields.ToList();
        var removed = list.RemoveAll(f => f.Id == cmd.FieldId);
        if (removed == 0)
        {
            return Result<CharacterDocument>.Success(doc);
        }

        var sheetRes = doc.Sheet.WithFreeFields(list);
        return sheetRes.IsSuccess
            ? Result<CharacterDocument>.Success(doc.WithSheet(sheetRes.Value!))
            : Result<CharacterDocument>.Failure(sheetRes.Error!);
    }

    private static Result<CharacterDocument> ApplyReorderFreeField(CharacterDocument doc, ReorderFreeFieldCommand cmd)
    {
        var list = doc.Sheet.FreeFields.ToList();
        var oldIdx = list.FindIndex(f => f.Id == cmd.FieldId);
        if (oldIdx < 0)
        {
            return Result<CharacterDocument>.Failure(ErrorCode.CharacterFileCorrupted, "freeField_missing");
        }

        var clampedIdx = Math.Clamp(cmd.NewIndex, 0, list.Count - 1);
        if (oldIdx == clampedIdx)
        {
            return Result<CharacterDocument>.Success(doc);
        }

        var item = list[oldIdx];
        list.RemoveAt(oldIdx);
        list.Insert(clampedIdx, item);
        var sheetRes = doc.Sheet.WithFreeFields(list);
        return sheetRes.IsSuccess
            ? Result<CharacterDocument>.Success(doc.WithSheet(sheetRes.Value!))
            : Result<CharacterDocument>.Failure(sheetRes.Error!);
    }

    private bool IsValidFaceLayer(string assetId, FaceLayerCategory expectedCategory)
    {
        var def = _catalog.FindById(assetId);
        return def is not null &&
               def.Category == AssetCategory.FaceLayer &&
               SlotNames.TryParseFaceLayerCategory(def.Slot, out var cat) &&
               cat == expectedCategory;
    }

    private void SetState(CharacterEditorState state)
    {
        _currentState = state;
        StateChanged?.Invoke(this, state);
    }
}
