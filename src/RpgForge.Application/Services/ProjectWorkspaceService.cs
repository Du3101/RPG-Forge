using RpgForge.Application.Abstractions;
using RpgForge.Application.Commands;
using RpgForge.Domain.Assets;
using RpgForge.Domain.Characters;
using RpgForge.Domain.Common;
using RpgForge.Domain.Projects;

namespace RpgForge.Application.Services;

public sealed class ProjectWorkspaceService : IProjectWorkspaceService
{
    private readonly IProjectRepository _projectRepository;
    private readonly IRecentProjectsStore _recentProjectsStore;
    private readonly IAssetCatalog _assetCatalog;
    private readonly IClock _clock;
    private readonly IIdGenerator _idGenerator;
    private readonly CommandHistory _history = new();

    private ProjectDocument? _lastSavedSnapshot;
    private WorkspaceState _currentState = WorkspaceState.Home();

    public WorkspaceState CurrentState => _currentState;
    public CommandHistory History => _history;

    public event EventHandler<WorkspaceState>? StateChanged;

    public ProjectWorkspaceService(
        IProjectRepository projectRepository,
        IRecentProjectsStore recentProjectsStore,
        IAssetCatalog assetCatalog,
        IClock clock,
        IIdGenerator idGenerator)
    {
        _projectRepository = projectRepository;
        _recentProjectsStore = recentProjectsStore;
        _assetCatalog = assetCatalog;
        _clock = clock;
        _idGenerator = idGenerator;
    }

    public async Task<Result<OpenProjectResult>> CreateProjectAsync(
        string rawName,
        string parentDirectory,
        CancellationToken cancellationToken = default)
    {
        if (_currentState.IsBusy)
        {
            return Result<OpenProjectResult>.Failure(ErrorCode.SaveFailedIo, "workspace_busy");
        }

        var nameResult = ProjectName.Create(rawName);
        if (!nameResult.IsSuccess)
        {
            return Result<OpenProjectResult>.Failure(nameResult.Error!);
        }

        if (string.IsNullOrWhiteSpace(parentDirectory))
        {
            return Result<OpenProjectResult>.Failure(ErrorCode.ProjectDirectoryInvalid);
        }

        string projectDirectory;
        try
        {
            var fullParent = Path.GetFullPath(parentDirectory);
            if (!Directory.Exists(fullParent))
            {
                return Result<OpenProjectResult>.Failure(ErrorCode.ProjectDirectoryInvalid);
            }

            projectDirectory = Path.Combine(fullParent, nameResult.Value!.ToFolderName());
        }
        catch (Exception)
        {
            return Result<OpenProjectResult>.Failure(ErrorCode.ProjectDirectoryInvalid);
        }

        var defaultCharacterResult = BuildDefaultCharacter();
        if (!defaultCharacterResult.IsSuccess)
        {
            return Result<OpenProjectResult>.Failure(defaultCharacterResult.Error!);
        }

        var now = _clock.UtcNow;
        var docResult = ProjectDocument.Create(
            _idGenerator.NewId(),
            nameResult.Value!,
            now,
            now,
            VisualProfile.Clean,
            defaultCharacterResult.Value!);

        if (!docResult.IsSuccess)
        {
            return Result<OpenProjectResult>.Failure(docResult.Error!);
        }

        var previousState = _currentState;
        SetState(_currentState with { Mode = WorkspaceMode.LoadingProject, LastError = null });

        var createResult = await _projectRepository.CreateAsync(docResult.Value!, projectDirectory, cancellationToken);
        if (!createResult.IsSuccess)
        {
            SetState(previousState with { LastError = createResult.Error });
            return Result<OpenProjectResult>.Failure(createResult.Error!);
        }

        _lastSavedSnapshot = docResult.Value!;
        _history.Clear();

        await _recentProjectsStore.AddOrTouchAsync(
            new RecentProjectEntry(docResult.Value!.Id, docResult.Value.Name.Value, projectDirectory, now),
            cancellationToken);

        SetState(new WorkspaceState(
            WorkspaceMode.Clean,
            docResult.Value,
            projectDirectory,
            IsDirty: false,
            ActiveWarnings: Array.Empty<AppWarning>(),
            LastError: null));

        return Result<OpenProjectResult>.Success(new OpenProjectResult(docResult.Value, Array.Empty<AppWarning>()));
    }

    public async Task<Result<OpenProjectResult>> OpenProjectAsync(
        string directoryPath,
        CancellationToken cancellationToken = default)
    {
        if (_currentState.IsBusy)
        {
            return Result<OpenProjectResult>.Failure(ErrorCode.SaveFailedIo, "workspace_busy");
        }

        if (string.IsNullOrWhiteSpace(directoryPath))
        {
            return Result<OpenProjectResult>.Failure(ErrorCode.ProjectDirectoryInvalid);
        }

        var previousState = _currentState;
        SetState(_currentState with { Mode = WorkspaceMode.LoadingProject, LastError = null });

        var loadResult = await _projectRepository.LoadAsync(directoryPath, cancellationToken);
        if (!loadResult.IsSuccess)
        {
            SetState(previousState with { LastError = loadResult.Error });
            return Result<OpenProjectResult>.Failure(loadResult.Error!);
        }

        var originalDoc = loadResult.Value!.Document;
        var warnings = loadResult.Value.Warnings.ToList();
        var (resolvedDoc, hadFallback) = ApplyAssetFallbackIfNeeded(originalDoc);

        if (hadFallback)
        {
            warnings.Add(new AppWarning(WarningCode.MissingAssetFallbackApplied));
        }

        var normalizedDir = RecentProjectsDocument.NormalizePathKey(directoryPath);
        _lastSavedSnapshot = originalDoc;
        _history.Clear();

        await _recentProjectsStore.AddOrTouchAsync(
            new RecentProjectEntry(resolvedDoc.Id, resolvedDoc.Name.Value, normalizedDir, _clock.UtcNow),
            cancellationToken);

        SetState(new WorkspaceState(
            hadFallback ? WorkspaceMode.Dirty : WorkspaceMode.Clean,
            resolvedDoc,
            normalizedDir,
            IsDirty: hadFallback,
            ActiveWarnings: warnings,
            LastError: null));

        return Result<OpenProjectResult>.Success(new OpenProjectResult(resolvedDoc, warnings));
    }

    public async Task<Result> SaveProjectAsync(CancellationToken cancellationToken = default)
    {
        if (_currentState.Mode == WorkspaceMode.Saving)
        {
            return Result.Failure(ErrorCode.SaveFailedIo, "save_in_progress");
        }

        if (_currentState.CurrentProject is null || string.IsNullOrWhiteSpace(_currentState.ProjectDirectory))
        {
            return Result.Failure(ErrorCode.NoOpenProject);
        }

        var current = _currentState.CurrentProject;
        var directory = _currentState.ProjectDirectory;
        var candidate = current.WithUpdatedTimestamp(_clock.UtcNow);

        SetState(_currentState with { Mode = WorkspaceMode.Saving, LastError = null });

        var saveResult = await _projectRepository.SaveAsync(candidate, directory, cancellationToken);
        if (!saveResult.IsSuccess)
        {
            SetState(_currentState with
            {
                Mode = WorkspaceMode.SaveError,
                IsDirty = true,
                LastError = saveResult.Error
            });
            return saveResult;
        }

        _lastSavedSnapshot = candidate;
        SetState(_currentState with
        {
            Mode = WorkspaceMode.Clean,
            CurrentProject = candidate,
            IsDirty = false,
            LastError = null
        });

        await _recentProjectsStore.AddOrTouchAsync(
            new RecentProjectEntry(candidate.Id, candidate.Name.Value, directory, candidate.UpdatedAtUtc),
            cancellationToken);

        return Result.Success();
    }

    public Result ApplyCommand(IAppCommand command)
    {
        if (_currentState.CurrentProject is null)
        {
            return Result.Failure(ErrorCode.NoOpenProject);
        }

        if (_currentState.IsBusy)
        {
            return Result.Failure(ErrorCode.SaveFailedIo, "workspace_busy");
        }

        var doc = _currentState.CurrentProject;
        if (command.TargetProjectId != doc.Id)
        {
            return Result.Failure(ErrorCode.ProjectNotFound, "command_project_mismatch");
        }

        Result<ProjectDocument> updatedResult = command switch
        {
            SelectSilhouetteCommand c => ApplySelectSilhouette(doc, c),
            EquipGarmentCommand c => ApplyEquipGarment(doc, c),
            ToggleAccessoryCommand c => ApplyToggleAccessory(doc, c),
            SetVisualProfileCommand c => ApplySetVisualProfile(doc, c),
            _ => Result<ProjectDocument>.Failure(ErrorCode.IncompatibleAsset, "unknown_command")
        };

        if (!updatedResult.IsSuccess)
        {
            return Result.Failure(updatedResult.Error!);
        }

        var updated = updatedResult.Value!;
        if (updated == doc)
        {
            return Result.Success();
        }

        _history.Record(command);
        SetState(_currentState with
        {
            Mode = WorkspaceMode.Dirty,
            CurrentProject = updated,
            IsDirty = true,
            LastError = null
        });

        return Result.Success();
    }

    public void DiscardUnsavedChanges()
    {
        if (_lastSavedSnapshot is null || string.IsNullOrWhiteSpace(_currentState.ProjectDirectory))
        {
            return;
        }

        _history.Clear();
        SetState(_currentState with
        {
            Mode = WorkspaceMode.Clean,
            CurrentProject = _lastSavedSnapshot,
            IsDirty = false,
            LastError = null
        });
    }

    public void ClearWarnings()
    {
        if (_currentState.ActiveWarnings.Count == 0)
        {
            return;
        }

        SetState(_currentState with { ActiveWarnings = Array.Empty<AppWarning>() });
    }

    public void CloseProject()
    {
        _lastSavedSnapshot = null;
        _history.Clear();
        SetState(WorkspaceState.Home());
    }

    private Result<ProjectDocument> ApplySelectSilhouette(ProjectDocument doc, SelectSilhouetteCommand command)
    {
        var silhouetteExists = _assetCatalog.GetSilhouettes()
            .Any(a => a.IsCompatibleWith(command.SilhouetteId));
        if (!BodySilhouetteId.IsCanonical(command.SilhouetteId) || !silhouetteExists)
        {
            return Result<ProjectDocument>.Failure(ErrorCode.AssetNotFound, "silhouette");
        }

        var character = doc.ProofCharacter;
        var upperDef = _assetCatalog.FindById(character.UpperPartId);
        if (upperDef is null || !upperDef.IsCompatibleWith(command.SilhouetteId))
        {
            return Result<ProjectDocument>.Failure(ErrorCode.IncompatibleAsset, "upper");
        }

        var lowerDef = _assetCatalog.FindById(character.LowerPartId);
        if (lowerDef is null || !lowerDef.IsCompatibleWith(command.SilhouetteId))
        {
            return Result<ProjectDocument>.Failure(ErrorCode.IncompatibleAsset, "lower");
        }

        foreach (var accId in character.ActiveAccessoryIds)
        {
            var accDef = _assetCatalog.FindById(accId);
            if (accDef is null || !accDef.IsCompatibleWith(command.SilhouetteId))
            {
                return Result<ProjectDocument>.Failure(ErrorCode.IncompatibleAsset, "accessory");
            }
        }

        return Result<ProjectDocument>.Success(doc.WithProofCharacter(character.WithSilhouette(command.SilhouetteId)));
    }

    private Result<ProjectDocument> ApplyEquipGarment(ProjectDocument doc, EquipGarmentCommand command)
    {
        var def = _assetCatalog.FindById(command.AssetId);
        if (def is null)
        {
            return Result<ProjectDocument>.Failure(ErrorCode.AssetNotFound);
        }

        if (def.Category != AssetCategory.CharacterSegment ||
            !SlotNames.TryParseModularSlot(def.Slot, out var parsedSlot) ||
            parsedSlot != command.Slot ||
            !def.IsCompatibleWith(doc.ProofCharacter.SilhouetteId))
        {
            return Result<ProjectDocument>.Failure(ErrorCode.IncompatibleAsset);
        }

        var updatedChar = doc.ProofCharacter.WithGarment(command.Slot, def.Id);
        return Result<ProjectDocument>.Success(doc.WithProofCharacter(updatedChar));
    }

    private Result<ProjectDocument> ApplyToggleAccessory(ProjectDocument doc, ToggleAccessoryCommand command)
    {
        var def = _assetCatalog.FindById(command.AssetId);
        if (def is null)
        {
            return Result<ProjectDocument>.Failure(ErrorCode.AssetNotFound);
        }

        if (def.Category != AssetCategory.CharacterAccessory ||
            !SlotNames.TryParseAccessorySlot(def.Slot, out var targetSlot) ||
            !def.IsCompatibleWith(doc.ProofCharacter.SilhouetteId))
        {
            return Result<ProjectDocument>.Failure(ErrorCode.IncompatibleAsset);
        }

        var nextAccessories = new List<string>(doc.ProofCharacter.ActiveAccessoryIds);
        if (!command.IsEquipped)
        {
            nextAccessories.RemoveAll(id => string.Equals(id, def.Id, StringComparison.Ordinal));
        }
        else
        {
            // Enforce at most 1 active accessory per AccessorySlot (replace previous occupant).
            nextAccessories.RemoveAll(existingId =>
            {
                var existingDef = _assetCatalog.FindById(existingId);
                return existingDef is not null &&
                       SlotNames.TryParseAccessorySlot(existingDef.Slot, out var existingSlot) &&
                       existingSlot == targetSlot;
            });
            nextAccessories.Add(def.Id);
        }

        var updatedChar = doc.ProofCharacter.WithAccessories(nextAccessories);
        return Result<ProjectDocument>.Success(doc.WithProofCharacter(updatedChar));
    }

    private static Result<ProjectDocument> ApplySetVisualProfile(ProjectDocument doc, SetVisualProfileCommand command)
    {
        if (!Enum.IsDefined(command.Profile))
        {
            return Result<ProjectDocument>.Failure(ErrorCode.IncompatibleAsset, "visualProfile");
        }

        return Result<ProjectDocument>.Success(doc.WithVisualProfile(command.Profile));
    }

    private Result<ModularCharacterConfig> BuildDefaultCharacter()
    {
        var silhouette = _assetCatalog.GetSilhouettes().FirstOrDefault();
        if (silhouette is null || silhouette.CompatibleSilhouettes.Count == 0)
        {
            return Result<ModularCharacterConfig>.Failure(ErrorCode.CatalogLoadFailed, "no_silhouette");
        }

        var silhouetteId = silhouette.CompatibleSilhouettes[0];
        var upper = _assetCatalog.GetSegments(ModularSlot.Upper, silhouetteId).FirstOrDefault();
        var lower = _assetCatalog.GetSegments(ModularSlot.Lower, silhouetteId).FirstOrDefault();
        if (upper is null || lower is null)
        {
            return Result<ModularCharacterConfig>.Failure(ErrorCode.CatalogLoadFailed, "no_default_garments");
        }

        return ModularCharacterConfig.Create(_idGenerator.NewId(), silhouetteId, upper.Id, lower.Id);
    }

    private (ProjectDocument Document, bool HadFallback) ApplyAssetFallbackIfNeeded(ProjectDocument doc)
    {
        var hadFallback = false;
        var current = doc.ProofCharacter;
        var silhouetteId = current.SilhouetteId;

        var silhouettes = _assetCatalog.GetSilhouettes();
        if (silhouettes.Count > 0 && !silhouettes.Any(s => s.IsCompatibleWith(silhouetteId)))
        {
            silhouetteId = silhouettes[0].CompatibleSilhouettes[0];
            hadFallback = true;
        }

        var upperId = current.UpperPartId;
        var upperDef = _assetCatalog.FindById(upperId);
        if (upperDef is null || upperDef.Category != AssetCategory.CharacterSegment ||
            !SlotNames.TryParseModularSlot(upperDef.Slot, out var upperSlot) || upperSlot != ModularSlot.Upper ||
            !upperDef.IsCompatibleWith(silhouetteId))
        {
            var fallbackUpper = _assetCatalog.GetSegments(ModularSlot.Upper, silhouetteId).FirstOrDefault();
            if (fallbackUpper is not null)
            {
                upperId = fallbackUpper.Id;
                hadFallback = true;
            }
        }

        var lowerId = current.LowerPartId;
        var lowerDef = _assetCatalog.FindById(lowerId);
        if (lowerDef is null || lowerDef.Category != AssetCategory.CharacterSegment ||
            !SlotNames.TryParseModularSlot(lowerDef.Slot, out var lowerSlot) || lowerSlot != ModularSlot.Lower ||
            !lowerDef.IsCompatibleWith(silhouetteId))
        {
            var fallbackLower = _assetCatalog.GetSegments(ModularSlot.Lower, silhouetteId).FirstOrDefault();
            if (fallbackLower is not null)
            {
                lowerId = fallbackLower.Id;
                hadFallback = true;
            }
        }

        var keptAccessories = new List<string>();
        var occupiedSlots = new HashSet<AccessorySlot>();
        foreach (var accId in current.ActiveAccessoryIds)
        {
            var accDef = _assetCatalog.FindById(accId);
            if (accDef is null || accDef.Category != AssetCategory.CharacterAccessory ||
                !SlotNames.TryParseAccessorySlot(accDef.Slot, out var slot) ||
                !accDef.IsCompatibleWith(silhouetteId) ||
                !occupiedSlots.Add(slot))
            {
                hadFallback = true;
                continue;
            }

            keptAccessories.Add(accDef.Id);
        }

        if (!hadFallback)
        {
            return (doc, false);
        }

        var repaired = ModularCharacterConfig.Create(current.CharacterId, silhouetteId, upperId, lowerId, keptAccessories);
        return repaired.IsSuccess ? (doc.WithProofCharacter(repaired.Value!), true) : (doc, false);
    }

    private void SetState(WorkspaceState state)
    {
        _currentState = state;
        StateChanged?.Invoke(this, state);
    }
}
