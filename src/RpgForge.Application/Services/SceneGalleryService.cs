using RpgForge.Application.Abstractions;
using RpgForge.Domain.Common;
using RpgForge.Domain.Scenes;

namespace RpgForge.Application.Services;

public sealed class SceneGalleryService : ISceneGalleryService
{
    private readonly IProjectWorkspaceService _workspace;
    private readonly ISceneRepository _repository;
    private readonly IAssetCatalog _assetCatalog;
    private readonly IClock _clock;
    private readonly IIdGenerator _ids;
    private readonly string _defaultGroundFloorName;

    private List<SceneSummary> _summaries = [];
    private List<AppWarning> _warnings = [];

    public IReadOnlyList<SceneSummary> CurrentSummaries => _summaries;
    public IReadOnlyList<AppWarning> ActiveWarnings => _warnings;
    public bool IsBusy { get; private set; }

    public SceneGalleryService(
        IProjectWorkspaceService workspace,
        ISceneRepository repository,
        IAssetCatalog assetCatalog,
        IClock clock,
        IIdGenerator ids,
        string defaultGroundFloorName = "Térreo")
    {
        _workspace = workspace;
        _repository = repository;
        _assetCatalog = assetCatalog;
        _clock = clock;
        _ids = ids;
        _defaultGroundFloorName = string.IsNullOrWhiteSpace(defaultGroundFloorName) ? "Térreo" : defaultGroundFloorName;
    }

    public async Task<Result<IReadOnlyList<SceneSummary>>> RefreshAsync(CancellationToken cancellationToken = default)
    {
        var dir = _workspace.CurrentState.ProjectDirectory;
        if (string.IsNullOrWhiteSpace(dir))
        {
            return Result<IReadOnlyList<SceneSummary>>.Failure(ErrorCode.NoOpenProject);
        }

        IsBusy = true;
        try
        {
            var listRes = await _repository.ListAsync(dir, cancellationToken);
            if (!listRes.IsSuccess)
            {
                return Result<IReadOnlyList<SceneSummary>>.Failure(listRes.Error!);
            }

            _warnings = listRes.Value!.Warnings.ToList();
            _summaries = SortSummaries(listRes.Value.Scenes.Select(s => s.ToSummary()));
            return Result<IReadOnlyList<SceneSummary>>.Success(_summaries);
        }
        finally
        {
            IsBusy = false;
        }
    }

    public IReadOnlyList<SceneSummary> Filter(string? query)
    {
        if (string.IsNullOrWhiteSpace(query))
        {
            return _summaries;
        }

        var needle = query.Trim();
        return _summaries
            .Where(s => s.Name.Contains(needle, StringComparison.OrdinalIgnoreCase))
            .ToArray();
    }

    public async Task<Result<SceneDocument>> CreateAsync(
        string rawName,
        SceneStarterTemplate starterTemplate,
        CancellationToken cancellationToken = default)
    {
        var dir = _workspace.CurrentState.ProjectDirectory;
        if (string.IsNullOrWhiteSpace(dir))
        {
            return Result<SceneDocument>.Failure(ErrorCode.NoOpenProject);
        }

        if (_workspace.CurrentState.IsReadOnlyProject)
        {
            return Result<SceneDocument>.Failure(ErrorCode.SaveFailedPermission);
        }

        var nameCheck = SceneDocument.ValidateName(rawName);
        if (!nameCheck.IsSuccess)
        {
            return Result<SceneDocument>.Failure(nameCheck.Error!);
        }

        var now = _clock.UtcNow;
        var groundFloor = FloorDefinition.Create(_ids.NewId(), 0, _defaultGroundFloorName, FloorDefinition.DefaultHeightMeters).Value!;
        var basePlane = BasePlaneConfig.FromStarter(starterTemplate);
        var atmosphere = starterTemplate == SceneStarterTemplate.CleanIndoorBase
            ? AtmosphereConfig.FromPreset(AtmospherePreset.DarkInterior)
            : AtmosphereConfig.FromPreset(AtmospherePreset.Day);

        var objects = BuildStarterObjects(starterTemplate, groundFloor.Id);
        var docRes = SceneDocument.Create(_ids.NewId(), nameCheck.Value!, now, now, basePlane, atmosphere, [groundFloor], objects);
        if (!docRes.IsSuccess)
        {
            return docRes;
        }

        IsBusy = true;
        try
        {
            var saveRes = await _repository.SaveAsync(dir, docRes.Value!, cancellationToken);
            if (!saveRes.IsSuccess)
            {
                return Result<SceneDocument>.Failure(saveRes.Error!);
            }

            _summaries = SortSummaries(_summaries.Concat([docRes.Value!.ToSummary()]));
            return Result<SceneDocument>.Success(docRes.Value);
        }
        finally
        {
            IsBusy = false;
        }
    }

    public async Task<Result<SceneDocument>> OpenAsync(Guid sceneId, CancellationToken cancellationToken = default)
    {
        var dir = _workspace.CurrentState.ProjectDirectory;
        if (string.IsNullOrWhiteSpace(dir))
        {
            return Result<SceneDocument>.Failure(ErrorCode.NoOpenProject);
        }

        IsBusy = true;
        try
        {
            return await _repository.LoadAsync(dir, sceneId, cancellationToken);
        }
        finally
        {
            IsBusy = false;
        }
    }

    public async Task<Result<SceneDocument>> DuplicateAsync(Guid sourceId, string copySuffixWord, CancellationToken cancellationToken = default)
    {
        var dir = _workspace.CurrentState.ProjectDirectory;
        if (string.IsNullOrWhiteSpace(dir))
        {
            return Result<SceneDocument>.Failure(ErrorCode.NoOpenProject);
        }

        if (_workspace.CurrentState.IsReadOnlyProject)
        {
            return Result<SceneDocument>.Failure(ErrorCode.SaveFailedPermission);
        }

        IsBusy = true;
        try
        {
            var srcRes = await _repository.LoadAsync(dir, sourceId, cancellationToken);
            if (!srcRes.IsSuccess)
            {
                return srcRes;
            }

            var src = srcRes.Value!;
            var copyName = SceneDocument.BuildUniqueCopyName(src.Name, copySuffixWord, _summaries.Select(s => s.Name).ToArray());
            var now = _clock.UtcNow;

            var floorIdMap = src.Floors.ToDictionary(f => f.Id, _ => _ids.NewId());
            var groupIdMap = src.Groups.ToDictionary(g => g.Id, _ => _ids.NewId());

            var clonedFloors = src.Floors
                .Select(f => FloorDefinition.Create(floorIdMap[f.Id], f.Index, f.Name, f.HeightMeters).Value!)
                .ToArray();
            var clonedGroups = src.Groups
                .Select(g => SceneObjectGroup.Create(groupIdMap[g.Id], g.Name, floorIdMap[g.FloorId], g.IsVisibleInEditor).Value!)
                .ToArray();
            var clonedObjects = src.Objects
                .Select(o => SceneObject.Create(
                    _ids.NewId(),
                    o.AssetSource,
                    o.AssetId,
                    o.Label,
                    floorIdMap[o.FloorId],
                    o.GroupId is null ? null : groupIdMap[o.GroupId.Value],
                    o.Transform,
                    o.IsVisibleInEditor,
                    o.InteractiveState,
                    o.LightEmission).Value!)
                .ToArray();
            var clonedLights = src.Lights
                .Select(l => SceneLight.Create(
                    _ids.NewId(),
                    l.Label,
                    floorIdMap[l.FloorId],
                    l.Position,
                    l.PitchDeg,
                    l.YawDeg,
                    l.Emission,
                    l.IsVisibleInEditor).Value!)
                .ToArray();

            var copyRes = SceneDocument.Create(
                _ids.NewId(), copyName, now, now, src.BasePlane, src.Atmosphere,
                clonedFloors, clonedObjects, clonedGroups, clonedLights);
            if (!copyRes.IsSuccess)
            {
                return copyRes;
            }

            var saveRes = await _repository.SaveAsync(dir, copyRes.Value!, cancellationToken);
            if (!saveRes.IsSuccess)
            {
                return Result<SceneDocument>.Failure(saveRes.Error!);
            }

            _summaries = SortSummaries(_summaries.Concat([copyRes.Value!.ToSummary()]));
            return Result<SceneDocument>.Success(copyRes.Value);
        }
        finally
        {
            IsBusy = false;
        }
    }

    public async Task<Result> DeleteAsync(Guid sceneId, CancellationToken cancellationToken = default)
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

        IsBusy = true;
        try
        {
            var delRes = await _repository.DeleteAsync(dir, sceneId, cancellationToken);
            if (!delRes.IsSuccess)
            {
                return delRes;
            }

            _summaries = _summaries.Where(s => s.Id != sceneId).ToList();
            return Result.Success();
        }
        finally
        {
            IsBusy = false;
        }
    }

    public void ClearWarnings() => _warnings.Clear();

    private IReadOnlyList<SceneObject> BuildStarterObjects(SceneStarterTemplate starter, Guid floorId)
    {
        if (starter != SceneStarterTemplate.CleanIndoorBase)
        {
            return Array.Empty<SceneObject>();
        }

        // Fallback gracefully to an empty ground floor if the canonical stone floor asset is missing.
        if (_assetCatalog.FindById(BasePlaneConfig.CleanIndoorFloorAssetId) is null)
        {
            return Array.Empty<SceneObject>();
        }

        var list = new List<SceneObject>(9);
        for (var gx = -2; gx <= 2; gx += 2)
        {
            for (var gz = -2; gz <= 2; gz += 2)
            {
                var tr = SceneTransform.Create(new Vec3Value(gx, 0.0f, gz), 0.0f, 1.0f).Value!;
                list.Add(SceneObject.Create(
                    _ids.NewId(),
                    SceneAssetSource.InternalCatalog,
                    BasePlaneConfig.CleanIndoorFloorAssetId,
                    null,
                    floorId,
                    null,
                    tr).Value!);
            }
        }

        return list;
    }

    private static List<SceneSummary> SortSummaries(IEnumerable<SceneSummary> items) =>
        items
            .OrderByDescending(s => s.UpdatedAtUtc)
            .ThenBy(s => s.Name, StringComparer.CurrentCultureIgnoreCase)
            .ThenBy(s => s.Id)
            .ToList();
}
