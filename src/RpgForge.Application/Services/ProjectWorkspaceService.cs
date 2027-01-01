using RpgForge.Application.Abstractions;
using RpgForge.Domain.Characters;
using RpgForge.Domain.Common;
using RpgForge.Domain.Projects;

namespace RpgForge.Application.Services;

public sealed class ProjectWorkspaceService : IProjectWorkspaceService
{
    private readonly IProjectRepository _projectRepository;
    private readonly IRecentProjectsStore _recentProjectsStore;
    private readonly IClock _clock;
    private readonly IIdGenerator _idGenerator;

    private WorkspaceState _currentState = WorkspaceState.Home();
    private CharacterDocument? _migratedInMemoryCharacter;

    public WorkspaceState CurrentState => _currentState;
    public CharacterDocument? MigratedInMemoryCharacter => _migratedInMemoryCharacter;

    public event EventHandler<WorkspaceState>? StateChanged;

    public ProjectWorkspaceService(
        IProjectRepository projectRepository,
        IRecentProjectsStore recentProjectsStore,
        IClock clock,
        IIdGenerator idGenerator)
    {
        _projectRepository = projectRepository;
        _recentProjectsStore = recentProjectsStore;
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

        var now = _clock.UtcNow;
        var docResult = ProjectDocument.Create(
            _idGenerator.NewId(),
            nameResult.Value!,
            now,
            now,
            VisualProfile.Clean);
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

        _migratedInMemoryCharacter = null;

        await _recentProjectsStore.AddOrTouchAsync(
            new RecentProjectEntry(docResult.Value!.Id, docResult.Value.Name.Value, projectDirectory, now),
            cancellationToken);

        SetState(new WorkspaceState(
            WorkspaceMode.Gallery,
            docResult.Value,
            projectDirectory,
            IsDirty: false,
            ActiveWarnings: Array.Empty<AppWarning>(),
            LastError: null,
            IsReadOnlyProject: false));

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

        var doc = loadResult.Value!.Document;
        var warnings = loadResult.Value.Warnings.ToList();
        var isReadOnly = warnings.Any(w => w.Code == WarningCode.ProjectMigratedReadOnly);
        _migratedInMemoryCharacter = loadResult.Value.MigratedInMemoryCharacter;

        var normalizedDir = RecentProjectsDocument.NormalizePathKey(directoryPath);

        await _recentProjectsStore.AddOrTouchAsync(
            new RecentProjectEntry(doc.Id, doc.Name.Value, normalizedDir, _clock.UtcNow),
            cancellationToken);

        SetState(new WorkspaceState(
            WorkspaceMode.Gallery,
            doc,
            normalizedDir,
            IsDirty: false,
            ActiveWarnings: warnings,
            LastError: null,
            IsReadOnlyProject: isReadOnly));

        return Result<OpenProjectResult>.Success(new OpenProjectResult(doc, warnings, _migratedInMemoryCharacter));
    }

    public void UpdateProjectDocument(ProjectDocument updatedProject)
    {
        SetState(_currentState with { CurrentProject = updatedProject });
    }

    public void SetDirtyState(bool isDirty, WorkspaceMode? modeOverride = null)
    {
        var nextMode = modeOverride ?? (isDirty ? WorkspaceMode.EditorDirty : WorkspaceMode.EditorClean);
        SetState(_currentState with { Mode = nextMode, IsDirty = isDirty });
    }

    public void ClearWarnings()
    {
        if (_currentState.ActiveWarnings.Count == 0)
        {
            return;
        }

        SetState(_currentState with { ActiveWarnings = Array.Empty<AppWarning>() });
    }

    public void AddWarnings(IEnumerable<AppWarning> warnings)
    {
        var merged = _currentState.ActiveWarnings.ToList();
        foreach (var w in warnings)
        {
            if (merged.All(existing => existing.Code != w.Code))
            {
                merged.Add(w);
            }
        }

        SetState(_currentState with { ActiveWarnings = merged });
    }

    public void CloseProject()
    {
        _migratedInMemoryCharacter = null;
        SetState(WorkspaceState.Home());
    }

    private void SetState(WorkspaceState state)
    {
        _currentState = state;
        StateChanged?.Invoke(this, state);
    }
}
