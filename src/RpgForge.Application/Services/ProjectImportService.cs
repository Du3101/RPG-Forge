using RpgForge.Application.Abstractions;
using RpgForge.Domain.Assets;
using RpgForge.Domain.Common;
using RpgForge.Domain.Scenes;

namespace RpgForge.Application.Services;

public sealed class ProjectImportService : IProjectImportService
{
    private readonly IProjectWorkspaceService _workspace;
    private readonly IGltfSecurityValidator _validator;
    private readonly IProjectImportRepository _repository;
    private readonly IClock _clock;
    private readonly IIdGenerator _idGenerator;
    private readonly string _importedSuffixWord;

    private List<ImportedAssetDefinition> _items = [];
    private List<AppWarning> _warnings = [];
    private bool _isBusy;

    public IReadOnlyList<ImportedAssetDefinition> CurrentItems => _items;
    public IReadOnlyList<AppWarning> ActiveWarnings => _warnings;
    public bool IsBusy => _isBusy;

    public ProjectImportService(
        IProjectWorkspaceService workspace,
        IGltfSecurityValidator validator,
        IProjectImportRepository repository,
        IClock clock,
        IIdGenerator idGenerator,
        string importedSuffixWord)
    {
        _workspace = workspace;
        _validator = validator;
        _repository = repository;
        _clock = clock;
        _idGenerator = idGenerator;
        _importedSuffixWord = string.IsNullOrWhiteSpace(importedSuffixWord) ? "Importado" : importedSuffixWord.Trim();
    }

    public async Task<Result<IReadOnlyList<ImportedAssetDefinition>>> RefreshAsync(CancellationToken cancellationToken = default)
    {
        var dir = _workspace.CurrentState.ProjectDirectory;
        if (string.IsNullOrWhiteSpace(dir))
        {
            return Result<IReadOnlyList<ImportedAssetDefinition>>.Failure(ErrorCode.NoOpenProject);
        }

        _isBusy = true;
        try
        {
            var res = await _repository.ListAsync(dir, cancellationToken);
            if (!res.IsSuccess)
            {
                return Result<IReadOnlyList<ImportedAssetDefinition>>.Failure(res.Error!);
            }

            _items = res.Value!.Items.OrderBy(i => i.Name, StringComparer.OrdinalIgnoreCase).ToList();
            _warnings = res.Value.Warnings.ToList();
            return Result<IReadOnlyList<ImportedAssetDefinition>>.Success(_items.ToArray());
        }
        finally
        {
            _isBusy = false;
        }
    }

    public Result<GltfValidationReport> PreValidate(string sourceFilePath) =>
        _validator.Validate(sourceFilePath);

    public async Task<Result<ImportedAssetDefinition>> ImportAsync(ImportModelRequest request, CancellationToken cancellationToken = default)
    {
        var dir = _workspace.CurrentState.ProjectDirectory;
        if (string.IsNullOrWhiteSpace(dir))
        {
            return Result<ImportedAssetDefinition>.Failure(ErrorCode.NoOpenProject);
        }

        if (_workspace.CurrentState.IsReadOnlyProject)
        {
            return Result<ImportedAssetDefinition>.Failure(ErrorCode.SaveFailedPermission);
        }

        _isBusy = true;
        try
        {
            var validation = _validator.Validate(request.SourceFilePath);
            if (!validation.IsSuccess)
            {
                return Result<ImportedAssetDefinition>.Failure(validation.Error!);
            }

            var report = validation.Value!;
            var id = _idGenerator.NewId();
            var resolvedName = ResolveCollisionName(request.Name, _items.Select(i => i.Name));
            var initialMeta = ImportedAssetDefinition.Create(
                id,
                resolvedName,
                request.Classification,
                request.Slot,
                request.SettingTags,
                $"models/{id:D}/model.{report.SourceFormat}",
                request.InitialScale,
                request.AlignPivotToGround,
                request.FinishMode,
                report.TriangleCount,
                report.TextureCount,
                report.TotalFileSizeBytes,
                report.SourceFormat,
                _clock.UtcNow);

            if (!initialMeta.IsSuccess)
            {
                return initialMeta;
            }

            var copyRes = await _repository.CopyValidatedModelAsync(dir, report, initialMeta.Value!, cancellationToken);
            if (!copyRes.IsSuccess)
            {
                return copyRes;
            }

            var nextItems = _items.Append(copyRes.Value!)
                .OrderBy(i => i.Name, StringComparer.OrdinalIgnoreCase)
                .ToList();
            var idxRes = await _repository.SaveIndexAsync(
                dir,
                new ProjectImportsIndexDocument(ProjectImportsIndexDocument.CurrentSchemaVersion, nextItems),
                cancellationToken);

            if (!idxRes.IsSuccess)
            {
                await _repository.DeleteModelFilesAsync(dir, copyRes.Value!, cancellationToken);
                return Result<ImportedAssetDefinition>.Failure(idxRes.Error!);
            }

            _items = nextItems;
            return Result<ImportedAssetDefinition>.Success(copyRes.Value!);
        }
        finally
        {
            _isBusy = false;
        }
    }

    public async Task<Result<ImportedAssetDefinition>> UpdateMetadataAsync(
        Guid importId,
        string name,
        SceneStructuralSlot slot,
        IReadOnlyList<string> settingTags,
        float initialScale,
        bool alignPivotToGround,
        ImportedAssetFinishMode finishMode,
        CancellationToken cancellationToken = default)
    {
        var dir = _workspace.CurrentState.ProjectDirectory;
        if (string.IsNullOrWhiteSpace(dir))
        {
            return Result<ImportedAssetDefinition>.Failure(ErrorCode.NoOpenProject);
        }

        if (_workspace.CurrentState.IsReadOnlyProject)
        {
            return Result<ImportedAssetDefinition>.Failure(ErrorCode.SaveFailedPermission);
        }

        var existing = _items.FirstOrDefault(i => i.Id == importId);
        if (existing is null)
        {
            return Result<ImportedAssetDefinition>.Failure(ErrorCode.ImportedAssetNotFound);
        }

        var updatedRes = existing.WithUpdatedMetadata(name, slot, settingTags, initialScale, alignPivotToGround, finishMode);
        if (!updatedRes.IsSuccess)
        {
            return updatedRes;
        }

        _isBusy = true;
        try
        {
            var nextItems = _items
                .Select(i => i.Id == importId ? updatedRes.Value! : i)
                .OrderBy(i => i.Name, StringComparer.OrdinalIgnoreCase)
                .ToList();
            var idxRes = await _repository.SaveIndexAsync(
                dir,
                new ProjectImportsIndexDocument(ProjectImportsIndexDocument.CurrentSchemaVersion, nextItems),
                cancellationToken);

            if (!idxRes.IsSuccess)
            {
                return Result<ImportedAssetDefinition>.Failure(idxRes.Error!);
            }

            _items = nextItems;
            return updatedRes;
        }
        finally
        {
            _isBusy = false;
        }
    }

    public async Task<Result> DeleteAsync(Guid importId, CancellationToken cancellationToken = default)
    {
        var dir = _workspace.CurrentState.ProjectDirectory;
        if (string.IsNullOrWhiteSpace(dir))
        {
            return Result.Failure(ErrorCode.NoOpenProject);
        }

        if (_workspace.CurrentState.IsReadOnlyProject)
        {
            return Result.Failure(ErrorCode.SaveFailedPermission);
        }

        var existing = _items.FirstOrDefault(i => i.Id == importId);
        if (existing is null)
        {
            return Result.Failure(ErrorCode.ImportedAssetNotFound);
        }

        _isBusy = true;
        try
        {
            var nextItems = _items.Where(i => i.Id != importId).ToList();
            var idxRes = await _repository.SaveIndexAsync(
                dir,
                new ProjectImportsIndexDocument(ProjectImportsIndexDocument.CurrentSchemaVersion, nextItems),
                cancellationToken);

            if (!idxRes.IsSuccess)
            {
                return idxRes;
            }

            _items = nextItems;
            await _repository.DeleteModelFilesAsync(dir, existing, cancellationToken);
            return Result.Success();
        }
        finally
        {
            _isBusy = false;
        }
    }

    public void ClearWarnings() => _warnings.Clear();

    private string ResolveCollisionName(string rawName, IEnumerable<string> existingNames)
    {
        var trimmed = (rawName ?? string.Empty).Trim();
        if (trimmed.Length == 0) return string.Empty;
        if (trimmed.Length > ImportedAssetDefinition.MaxNameLength)
        {
            trimmed = trimmed[..ImportedAssetDefinition.MaxNameLength].TrimEnd();
        }

        var existing = new HashSet<string>(existingNames, StringComparer.OrdinalIgnoreCase);
        if (!existing.Contains(trimmed))
        {
            return trimmed;
        }

        for (var n = 1; n <= 999; n++)
        {
            var suffix = n == 1 ? $" ({_importedSuffixWord})" : $" ({_importedSuffixWord} {n})";
            var maxBase = Math.Max(1, ImportedAssetDefinition.MaxNameLength - suffix.Length);
            var basePart = trimmed.Length > maxBase ? trimmed[..maxBase].TrimEnd() : trimmed;
            var candidate = basePart + suffix;
            if (!existing.Contains(candidate))
            {
                return candidate;
            }
        }

        return trimmed;
    }
}
