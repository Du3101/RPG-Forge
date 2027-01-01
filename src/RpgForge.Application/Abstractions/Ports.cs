using RpgForge.Application.Commands;
using RpgForge.Domain.Assets;
using RpgForge.Domain.Characters;
using RpgForge.Domain.Common;
using RpgForge.Domain.Projects;
using RpgForge.Domain.Scenes;
using RpgForge.Domain.Dice;
using RpgForge.Domain.Sessions;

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
    IReadOnlyList<AppWarning> Warnings,
    CharacterDocument? MigratedInMemoryCharacter = null);

public sealed record CharacterListResult(
    IReadOnlyList<CharacterDocument> Characters,
    IReadOnlyList<AppWarning> Warnings);

public sealed record ImportedCharacterResult(
    CharacterDocument Character,
    IReadOnlyList<AppWarning> Warnings);

public sealed record LoadRecentProjectsResult(
    IReadOnlyList<RecentProjectEntry> Entries,
    AppWarning? Warning = null);

public sealed record ProjectMigrationOutcome(
    ProjectDocument UpgradedProject,
    CharacterDocument MigratedCharacter,
    bool IsReadOnly,
    IReadOnlyList<AppWarning> Warnings);

public enum WorkspaceMode
{
    Home,
    LoadingProject,
    Gallery,
    EditorClean,
    EditorDirty,
    Saving,
    SaveError
}

public sealed record WorkspaceState(
    WorkspaceMode Mode,
    ProjectDocument? CurrentProject,
    string? ProjectDirectory,
    bool IsDirty,
    IReadOnlyList<AppWarning> ActiveWarnings,
    AppError? LastError = null,
    bool IsReadOnlyProject = false)
{
    public bool IsBusy => Mode is WorkspaceMode.LoadingProject or WorkspaceMode.Saving;

    public static WorkspaceState Home() =>
        new(WorkspaceMode.Home, null, null, false, Array.Empty<AppWarning>(), null, false);
}

public sealed record CharacterEditorState(
    CharacterDocument? CurrentCharacter,
    VisualProfile CurrentVisualProfile,
    bool IsDirty,
    bool IsSaving,
    bool CanUndo,
    bool CanRedo,
    IReadOnlyList<AppWarning> ActiveWarnings,
    AppError? LastError = null)
{
    public static CharacterEditorState Closed() =>
        new(null, VisualProfile.Clean, false, false, false, false, Array.Empty<AppWarning>(), null);
}

public interface IProjectRepository
{
    Task<Result> CreateAsync(ProjectDocument document, string directoryPath, CancellationToken cancellationToken = default);
    Task<Result<OpenProjectResult>> LoadAsync(string directoryPath, CancellationToken cancellationToken = default);
    Task<Result> SaveAsync(ProjectDocument document, string directoryPath, CancellationToken cancellationToken = default);
}

public interface IProjectMigrationService
{
    Task<Result<ProjectMigrationOutcome>> MigrateM0ToM1IfNeededAsync(
        string projectDirectory,
        Guid projectId,
        ProjectName projectName,
        DateTimeOffset createdAtUtc,
        DateTimeOffset updatedAtUtc,
        VisualProfile visualProfile,
        ModularCharacterConfig legacyProofCharacter,
        string defaultCharacterName,
        CancellationToken cancellationToken = default);
}

public interface ICharacterRepository
{
    Task<Result<CharacterListResult>> ListAsync(string projectDirectory, CancellationToken cancellationToken = default);
    Task<Result<CharacterDocument>> LoadAsync(string projectDirectory, Guid characterId, CancellationToken cancellationToken = default);
    Task<Result> SaveAsync(string projectDirectory, CharacterDocument document, CancellationToken cancellationToken = default);
    Task<Result> DeleteAsync(string projectDirectory, Guid characterId, CancellationToken cancellationToken = default);
}

public interface ICharacterTransferService
{
    Task<Result> ExportAsync(CharacterDocument document, string targetFilePath, CancellationToken cancellationToken = default);
    Task<Result<ImportedCharacterResult>> ImportAsync(
        string sourceFilePath,
        string projectDirectory,
        IReadOnlyList<string> existingCharacterNames,
        string importedSuffixWord,
        CancellationToken cancellationToken = default);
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
    IReadOnlyList<AssetDefinition> GetHeads(string silhouetteId);
    IReadOnlyList<AssetDefinition> GetFaceLayers(FaceLayerCategory category);
    IReadOnlyList<AssetDefinition> GetSegments(ModularSlot slot, string silhouetteId);
    IReadOnlyList<AssetDefinition> GetAccessories(string silhouetteId, AccessorySlot? slot = null);
    IReadOnlyList<AppearancePresetDefinition> GetPresets();
    IReadOnlyList<AssetDefinition> SearchAssets(
        AssetCategory? category = null,
        string? slot = null,
        string? silhouetteId = null,
        IReadOnlyCollection<string>? settingTags = null,
        string? query = null,
        Func<string, string>? labelResolver = null);
    AssetDefinition? FindById(string assetId);
    string? ResolveModelPath(string assetId, string silhouetteId);
    string? ResolveTexturePath(string assetId);
    string? ResolvePackRoot(string assetId);

    IReadOnlyList<AssetDefinition> GetSceneAssets(
        SceneStructuralSlot? slot = null,
        IReadOnlyCollection<string>? settingTags = null,
        string? query = null,
        Func<string, string>? labelResolver = null) => Array.Empty<AssetDefinition>();

    IReadOnlyList<AssetDefinition> GetCreatures(
        IReadOnlyCollection<string>? settingTags = null,
        string? query = null,
        Func<string, string>? labelResolver = null) => Array.Empty<AssetDefinition>();

    string? ResolveThumbnailPath(string assetId) => null;
}

public sealed record SceneListResult(
    IReadOnlyList<SceneDocument> Scenes,
    IReadOnlyList<AppWarning> Warnings);

public interface ISceneRepository
{
    Task<Result<SceneListResult>> ListAsync(string projectDirectory, CancellationToken cancellationToken = default);
    Task<Result<SceneDocument>> LoadAsync(string projectDirectory, Guid sceneId, CancellationToken cancellationToken = default);
    Task<Result> SaveAsync(string projectDirectory, SceneDocument document, CancellationToken cancellationToken = default);
    Task<Result> DeleteAsync(string projectDirectory, Guid sceneId, CancellationToken cancellationToken = default);
}

public interface ISceneGalleryService
{
    IReadOnlyList<SceneSummary> CurrentSummaries { get; }
    IReadOnlyList<AppWarning> ActiveWarnings { get; }
    bool IsBusy { get; }

    Task<Result<IReadOnlyList<SceneSummary>>> RefreshAsync(CancellationToken cancellationToken = default);
    IReadOnlyList<SceneSummary> Filter(string? query);
    Task<Result<SceneDocument>> CreateAsync(string rawName, SceneStarterTemplate starterTemplate, CancellationToken cancellationToken = default);
    Task<Result<SceneDocument>> OpenAsync(Guid sceneId, CancellationToken cancellationToken = default);
    Task<Result<SceneDocument>> DuplicateAsync(Guid sourceId, string copySuffixWord, CancellationToken cancellationToken = default);
    Task<Result> DeleteAsync(Guid sceneId, CancellationToken cancellationToken = default);
    void ClearWarnings();
}

public sealed record SceneEditorState(
    SceneDocument? CurrentScene,
    VisualProfile CurrentVisualProfile,
    Guid ActiveFloorId,
    bool HideUpperFloors,
    bool IsDirty,
    bool IsSaving,
    bool CanUndo,
    bool CanRedo,
    int LocalizedLightCount,
    int ShadowLightCount,
    IReadOnlyList<AppWarning> ActiveWarnings,
    AppError? LastError = null)
{
    public static SceneEditorState Closed() =>
        new(null, VisualProfile.Clean, Guid.Empty, false, false, false, false, false, 0, 0, Array.Empty<AppWarning>(), null);
}

public interface ISceneEditorService
{
    SceneEditorState CurrentState { get; }
    event EventHandler<SceneEditorState>? StateChanged;

    void OpenScene(SceneDocument scene, ProjectDocument project, IReadOnlyList<AppWarning>? initialWarnings = null);
    Result ApplyCommand(IAppCommand command);
    void SetActiveFloor(Guid floorId);
    void SetHideUpperFloors(bool hide);
    bool Undo();
    bool Redo();
    Task<Result> SaveAsync(CancellationToken cancellationToken = default);
    void DiscardUnsavedChanges();
    void ClearWarnings();
    void CloseEditor();
}

public sealed record GltfValidationReport(
    string SourceFilePath,
    string SourceFormat,
    long TotalFileSizeBytes,
    int TriangleCount,
    int TextureCount,
    IReadOnlyList<string> ExternalRelativeResources);

public sealed record ImportModelRequest(
    string SourceFilePath,
    string Name,
    ImportedAssetClassification Classification,
    SceneStructuralSlot Slot,
    IReadOnlyList<string> SettingTags,
    float InitialScale,
    bool AlignPivotToGround,
    ImportedAssetFinishMode FinishMode);

public sealed record ImportListResult(
    IReadOnlyList<ImportedAssetDefinition> Items,
    IReadOnlyList<AppWarning> Warnings);

public interface IGltfSecurityValidator
{
    Result<GltfValidationReport> Validate(string sourceFilePath);
}

public interface IProjectImportRepository
{
    Task<Result<ImportListResult>> ListAsync(string projectDirectory, CancellationToken cancellationToken = default);
    Task<Result> SaveIndexAsync(string projectDirectory, ProjectImportsIndexDocument index, CancellationToken cancellationToken = default);
    Task<Result<ImportedAssetDefinition>> CopyValidatedModelAsync(
        string projectDirectory,
        GltfValidationReport report,
        ImportedAssetDefinition metadata,
        CancellationToken cancellationToken = default);
    Task<Result> DeleteModelFilesAsync(string projectDirectory, ImportedAssetDefinition item, CancellationToken cancellationToken = default);
    string? ResolveModelDiskPath(string projectDirectory, ImportedAssetDefinition item);
}

public interface IProjectImportService
{
    IReadOnlyList<ImportedAssetDefinition> CurrentItems { get; }
    IReadOnlyList<AppWarning> ActiveWarnings { get; }
    bool IsBusy { get; }

    Task<Result<IReadOnlyList<ImportedAssetDefinition>>> RefreshAsync(CancellationToken cancellationToken = default);
    Result<GltfValidationReport> PreValidate(string sourceFilePath);
    Task<Result<ImportedAssetDefinition>> ImportAsync(ImportModelRequest request, CancellationToken cancellationToken = default);
    Task<Result<ImportedAssetDefinition>> UpdateMetadataAsync(
        Guid importId,
        string name,
        SceneStructuralSlot slot,
        IReadOnlyList<string> settingTags,
        float initialScale,
        bool alignPivotToGround,
        ImportedAssetFinishMode finishMode,
        CancellationToken cancellationToken = default);
    Task<Result> DeleteAsync(Guid importId, CancellationToken cancellationToken = default);
    void ClearWarnings();
}

public sealed record LoadFavoritesResult(
    IReadOnlySet<string> FavoriteAssetIds,
    AppWarning? Warning = null);

public interface ICatalogFavoritesStore
{
    Task<LoadFavoritesResult> GetAllAsync(CancellationToken cancellationToken = default);
    Task<Result<IReadOnlySet<string>>> ToggleAsync(string assetId, CancellationToken cancellationToken = default);
}

public interface IProjectWorkspaceService
{
    WorkspaceState CurrentState { get; }
    CharacterDocument? MigratedInMemoryCharacter { get; }
    event EventHandler<WorkspaceState>? StateChanged;

    Task<Result<OpenProjectResult>> CreateProjectAsync(string rawName, string parentDirectory, CancellationToken cancellationToken = default);
    Task<Result<OpenProjectResult>> OpenProjectAsync(string directoryPath, CancellationToken cancellationToken = default);
    void UpdateProjectDocument(ProjectDocument updatedProject);
    void SetDirtyState(bool isDirty, WorkspaceMode? modeOverride = null);
    void ClearWarnings();
    void AddWarnings(IEnumerable<AppWarning> warnings);
    void CloseProject();
}

public interface ICharacterGalleryService
{
    IReadOnlyList<CharacterSummary> CurrentSummaries { get; }
    IReadOnlyList<AppWarning> ActiveWarnings { get; }
    bool IsBusy { get; }

    Task<Result<IReadOnlyList<CharacterSummary>>> RefreshAsync(CancellationToken cancellationToken = default);
    IReadOnlyList<CharacterSummary> Filter(string? query, CharacterRole? roleFilter = null);
    Task<Result<CharacterDocument>> CreateAsync(string defaultNameBase, CancellationToken cancellationToken = default);
    Task<Result<CharacterDocument>> OpenAsync(Guid characterId, CancellationToken cancellationToken = default);
    Task<Result<CharacterDocument>> DuplicateAsync(Guid sourceId, string copySuffixWord, CancellationToken cancellationToken = default);
    Task<Result> DeleteAsync(Guid characterId, CancellationToken cancellationToken = default);
    Task<Result> ExportAsync(Guid characterId, string targetFilePath, CancellationToken cancellationToken = default);
    Task<Result<ImportedCharacterResult>> ImportAsync(string sourceFilePath, string importedSuffixWord, CancellationToken cancellationToken = default);
    void ClearWarnings();
    void UpsertInMemorySummary(CharacterDocument document);
}

public interface ICharacterEditorService
{
    CharacterEditorState CurrentState { get; }
    event EventHandler<CharacterEditorState>? StateChanged;

    void OpenCharacter(CharacterDocument character, ProjectDocument project, IReadOnlyList<AppWarning>? initialWarnings = null);
    Result ApplyCommand(IAppCommand command);
    bool Undo();
    bool Redo();
    Task<Result> SaveAsync(CancellationToken cancellationToken = default);
    void DiscardUnsavedChanges();
    void ClearWarnings();
    void CloseEditor();
}

public sealed record SessionListResult(
    IReadOnlyList<SessionSummary> Sessions,
    IReadOnlyList<AppWarning> Warnings);

public sealed record SessionModeState(
    SessionDocument? CurrentSession,
    SceneDocument? ActiveScene,
    bool IsActiveSceneMissing,
    VisualProfile CurrentVisualProfile,
    Guid ActiveFloorId,
    bool HideUpperFloors,
    bool IsDirty,
    bool IsSaving,
    bool CanUndo,
    bool CanRedo,
    IReadOnlyList<AppWarning> ActiveWarnings,
    AppError? LastError = null)
{
    public static SessionModeState Closed() =>
        new(null, null, false, VisualProfile.Clean, Guid.Empty, false, false, false, false, false, Array.Empty<AppWarning>(), null);
}

public interface IDiceRollerService
{
    Result<DiceRollResult> Evaluate(string rawExpression, Guid? actorId = null);
}

public interface ISessionRepository
{
    Task<Result<SessionListResult>> ListAsync(string projectDirectory, CancellationToken cancellationToken = default);
    Task<Result<SessionDocument>> LoadAsync(string projectDirectory, Guid sessionId, CancellationToken cancellationToken = default);
    Task<Result> SaveAsync(string projectDirectory, SessionDocument document, CancellationToken cancellationToken = default);
    Task<Result> DeleteAsync(string projectDirectory, Guid sessionId, CancellationToken cancellationToken = default);
}

public interface ISessionGalleryService
{
    IReadOnlyList<SessionSummary> CurrentSummaries { get; }
    IReadOnlyList<AppWarning> ActiveWarnings { get; }
    bool IsBusy { get; }

    Task<Result<IReadOnlyList<SessionSummary>>> RefreshAsync(CancellationToken cancellationToken = default);
    IReadOnlyList<SessionSummary> Filter(string? query);
    Task<Result<SessionDocument>> CreateAsync(string rawName, Guid initialSceneId, CancellationToken cancellationToken = default);
    Task<Result<SessionDocument>> OpenAsync(Guid sessionId, CancellationToken cancellationToken = default);
    Task<Result<SessionDocument>> DuplicateAsync(Guid sourceId, string copySuffixWord, CancellationToken cancellationToken = default);
    Task<Result> DeleteAsync(Guid sessionId, CancellationToken cancellationToken = default);
    void ClearWarnings();
}

public interface ISessionModeService
{
    SessionModeState CurrentState { get; }
    event EventHandler<SessionModeState>? StateChanged;

    void OpenSession(SessionDocument session, SceneDocument? activeScene, ProjectDocument project, IReadOnlyList<AppWarning>? initialWarnings = null);
    Result ApplyCommand(IAppCommand command);
    Result<DiceRollResult> RollDice(string rawExpression, Guid? actorId = null);
    void SetActiveFloor(Guid floorId);
    void SetHideUpperFloors(bool hide);
    void SetHudDensityMode(TokenHudDensityMode mode);
    void UpdateActiveSceneContext(SceneDocument? scene, bool isMissing);
    void SyncCharacterRename(Guid characterId, string previousName, string newName);
    bool Undo();
    bool Redo();
    Task<Result> SaveAsync(CancellationToken cancellationToken = default);
    void DiscardUnsavedChanges();
    void ClearWarnings();
    void CloseSession();
}
