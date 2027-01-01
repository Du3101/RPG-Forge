using RpgForge.Domain.Assets;
using RpgForge.Domain.Characters;
using RpgForge.Domain.Common;
using RpgForge.Domain.Projects;
using RpgForge.Application.Commands;

namespace RpgForge.Application.Abstractions;

public interface IClock
{
    DateTimeOffset UtcNow { get; }
}

public interface IIdGenerator
{
    Guid NewId();
}

public sealed record OpenProjectResult(
    ProjectDocument Document,
    IReadOnlyList<AppWarning> Warnings);

public sealed record LoadRecentProjectsResult(
    IReadOnlyList<RecentProjectEntry> Entries,
    AppWarning? Warning = null);

public enum WorkspaceMode
{
    Home,
    LoadingProject,
    Clean,
    Dirty,
    Saving,
    SaveError
}

public sealed record WorkspaceState(
    WorkspaceMode Mode,
    ProjectDocument? CurrentProject,
    string? ProjectDirectory,
    bool IsDirty,
    IReadOnlyList<AppWarning> ActiveWarnings,
    AppError? LastError = null)
{
    public bool IsBusy => Mode is WorkspaceMode.LoadingProject or WorkspaceMode.Saving;

    public static WorkspaceState Home() =>
        new(WorkspaceMode.Home, null, null, false, Array.Empty<AppWarning>(), null);
}

public interface IProjectRepository
{
    Task<Result> CreateAsync(ProjectDocument document, string directoryPath, CancellationToken cancellationToken = default);
    Task<Result<OpenProjectResult>> LoadAsync(string directoryPath, CancellationToken cancellationToken = default);
    Task<Result> SaveAsync(ProjectDocument document, string directoryPath, CancellationToken cancellationToken = default);
}

public interface IRecentProjectsStore
{
    Task<LoadRecentProjectsResult> GetAllAsync(CancellationToken cancellationToken = default);
    Task<Result> AddOrTouchAsync(RecentProjectEntry entry, CancellationToken cancellationToken = default);
    Task<Result> RemoveAsync(string directoryPath, CancellationToken cancellationToken = default);
}

public interface IAssetCatalog
{
    IReadOnlyList<AssetDefinition> GetSilhouettes();
    IReadOnlyList<AssetDefinition> GetSegments(ModularSlot slot, string silhouetteId);
    IReadOnlyList<AssetDefinition> GetAccessories(string silhouetteId);
    AssetDefinition? FindById(string assetId);
    string? ResolveModelPath(string assetId, string silhouetteId);
}

public interface IProjectWorkspaceService
{
    WorkspaceState CurrentState { get; }
    event EventHandler<WorkspaceState>? StateChanged;

    Task<Result<OpenProjectResult>> CreateProjectAsync(string rawName, string parentDirectory, CancellationToken cancellationToken = default);
    Task<Result<OpenProjectResult>> OpenProjectAsync(string directoryPath, CancellationToken cancellationToken = default);
    Task<Result> SaveProjectAsync(CancellationToken cancellationToken = default);
    Result ApplyCommand(IAppCommand command);
    void DiscardUnsavedChanges();
    void ClearWarnings();
    void CloseProject();
}
