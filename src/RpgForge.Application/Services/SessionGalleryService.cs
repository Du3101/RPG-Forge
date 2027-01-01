using RpgForge.Application.Abstractions;
using RpgForge.Domain.Common;
using RpgForge.Domain.Sessions;

namespace RpgForge.Application.Services;

public sealed class SessionGalleryService : ISessionGalleryService
{
    private readonly IProjectWorkspaceService _workspace;
    private readonly ISessionRepository _sessionRepository;
    private readonly ISceneRepository _sceneRepository;
    private readonly IClock _clock;
    private readonly IIdGenerator _ids;

    private List<SessionSummary> _summaries = [];
    private List<AppWarning> _warnings = [];

    public IReadOnlyList<SessionSummary> CurrentSummaries => _summaries;
    public IReadOnlyList<AppWarning> ActiveWarnings => _warnings;
    public bool IsBusy { get; private set; }

    public SessionGalleryService(
        IProjectWorkspaceService workspace,
        ISessionRepository sessionRepository,
        ISceneRepository sceneRepository,
        IClock clock,
        IIdGenerator ids)
    {
        _workspace = workspace ?? throw new ArgumentNullException(nameof(workspace));
        _sessionRepository = sessionRepository ?? throw new ArgumentNullException(nameof(sessionRepository));
        _sceneRepository = sceneRepository ?? throw new ArgumentNullException(nameof(sceneRepository));
        _clock = clock ?? throw new ArgumentNullException(nameof(clock));
        _ids = ids ?? throw new ArgumentNullException(nameof(ids));
    }

    public async Task<Result<IReadOnlyList<SessionSummary>>> RefreshAsync(CancellationToken cancellationToken = default)
    {
        var dir = _workspace.CurrentState.ProjectDirectory;
        if (string.IsNullOrWhiteSpace(dir))
        {
            return Result<IReadOnlyList<SessionSummary>>.Failure(ErrorCode.NoOpenProject);
        }

        IsBusy = true;
        try
        {
            var listRes = await _sessionRepository.ListAsync(dir, cancellationToken);
            if (!listRes.IsSuccess)
            {
                return Result<IReadOnlyList<SessionSummary>>.Failure(listRes.Error!);
            }

            _warnings = listRes.Value!.Warnings.ToList();
            _summaries = SortSummaries(listRes.Value.Sessions);
            return Result<IReadOnlyList<SessionSummary>>.Success(_summaries);
        }
        finally
        {
            IsBusy = false;
        }
    }

    public IReadOnlyList<SessionSummary> Filter(string? query)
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

    public async Task<Result<SessionDocument>> CreateAsync(
        string rawName,
        Guid initialSceneId,
        CancellationToken cancellationToken = default)
    {
        var dir = _workspace.CurrentState.ProjectDirectory;
        if (string.IsNullOrWhiteSpace(dir))
        {
            return Result<SessionDocument>.Failure(ErrorCode.NoOpenProject);
        }

        if (_workspace.CurrentState.IsReadOnlyProject)
        {
            return Result<SessionDocument>.Failure(ErrorCode.SaveFailedPermission);
        }

        var nameCheck = SessionDocument.ValidateName(rawName);
        if (!nameCheck.IsSuccess)
        {
            return Result<SessionDocument>.Failure(nameCheck.Error!);
        }

        if (initialSceneId == Guid.Empty)
        {
            return Result<SessionDocument>.Failure(ErrorCode.SessionRequiresScene);
        }

        IsBusy = true;
        try
        {
            var sceneListRes = await _sceneRepository.ListAsync(dir, cancellationToken);
            if (!sceneListRes.IsSuccess)
            {
                return Result<SessionDocument>.Failure(sceneListRes.Error!);
            }

            if (sceneListRes.Value!.Scenes.Count == 0)
            {
                return Result<SessionDocument>.Failure(ErrorCode.SessionRequiresScene);
            }

            var targetScene = sceneListRes.Value.Scenes.FirstOrDefault(s => s.Id == initialSceneId);
            if (targetScene is null)
            {
                return Result<SessionDocument>.Failure(ErrorCode.SceneNotFound);
            }

            var now = _clock.UtcNow;
            var docRes = SessionDocument.Create(
                _ids.NewId(),
                nameCheck.Value!,
                now,
                now,
                targetScene.Id,
                targetScene.Name);
            if (!docRes.IsSuccess)
            {
                return docRes;
            }

            var saveRes = await _sessionRepository.SaveAsync(dir, docRes.Value!, cancellationToken);
            if (!saveRes.IsSuccess)
            {
                return Result<SessionDocument>.Failure(saveRes.Error!);
            }

            var availableScenes = sceneListRes.Value.Scenes.ToDictionary(s => s.Id, s => s.Name);
            _summaries = SortSummaries(_summaries.Concat([docRes.Value!.ToSummary(availableScenes)]));
            return Result<SessionDocument>.Success(docRes.Value);
        }
        finally
        {
            IsBusy = false;
        }
    }

    public async Task<Result<SessionDocument>> OpenAsync(Guid sessionId, CancellationToken cancellationToken = default)
    {
        var dir = _workspace.CurrentState.ProjectDirectory;
        if (string.IsNullOrWhiteSpace(dir))
        {
            return Result<SessionDocument>.Failure(ErrorCode.NoOpenProject);
        }

        IsBusy = true;
        try
        {
            return await _sessionRepository.LoadAsync(dir, sessionId, cancellationToken);
        }
        finally
        {
            IsBusy = false;
        }
    }

    public async Task<Result<SessionDocument>> DuplicateAsync(
        Guid sourceId,
        string copySuffixWord,
        CancellationToken cancellationToken = default)
    {
        var dir = _workspace.CurrentState.ProjectDirectory;
        if (string.IsNullOrWhiteSpace(dir))
        {
            return Result<SessionDocument>.Failure(ErrorCode.NoOpenProject);
        }

        if (_workspace.CurrentState.IsReadOnlyProject)
        {
            return Result<SessionDocument>.Failure(ErrorCode.SaveFailedPermission);
        }

        IsBusy = true;
        try
        {
            var srcRes = await _sessionRepository.LoadAsync(dir, sourceId, cancellationToken);
            if (!srcRes.IsSuccess)
            {
                return srcRes;
            }

            var src = srcRes.Value!;
            var existingNames = _summaries.Select(s => s.Name).ToArray();
            var copyName = SessionDocument.BuildUniqueCopyName(src.Name, copySuffixWord, existingNames);
            var now = _clock.UtcNow;

            var tokenIdMap = src.Tokens.ToDictionary(t => t.Id, _ => _ids.NewId());
            var clonedTokens = src.Tokens.Select(t =>
            {
                var clonedBars = t.TrackerBars.Select(b => b.CloneWithNewId(_ids.NewId())).ToArray();
                return SessionToken.Create(
                    tokenIdMap[t.Id],
                    t.SourceKind,
                    t.SourceId,
                    t.DisplayName,
                    t.FloorId,
                    t.Position,
                    t.RotationYDeg,
                    t.Scale,
                    t.Pose,
                    t.IsVisible,
                    t.TintColorHex,
                    t.Notes,
                    clonedBars,
                    t.Conditions.ToArray(),
                    t.OwnerActorId).Value!;
            }).ToArray();

            var clonedEntryMap = new Dictionary<Guid, Guid>();
            var clonedEntries = src.Initiative.Entries.Select(e =>
            {
                var newEntryId = _ids.NewId();
                clonedEntryMap[e.Id] = newEntryId;
                Guid? mappedTokenId = e.LinkedTokenId is Guid tid && tokenIdMap.TryGetValue(tid, out var mapped)
                    ? mapped
                    : null;
                return InitiativeEntry.Create(newEntryId, mappedTokenId, e.DisplayName, e.NumericValue, e.OrderLabel).Value!;
            }).ToArray();

            Guid? clonedActiveEntryId = src.Initiative.ActiveEntryId is Guid aid && clonedEntryMap.TryGetValue(aid, out var newAid)
                ? newAid
                : null;
            var clonedInitiative = InitiativeTrackerState.Create(src.Initiative.RoundNumber, clonedActiveEntryId, clonedEntries).Value!;

            var clonedDice = src.DiceHistory.Select(d => d with { Id = _ids.NewId() }).ToArray();
            var copyRes = SessionDocument.Create(
                _ids.NewId(),
                copyName,
                now,
                now,
                src.ActiveSceneId,
                src.LastKnownSceneName,
                clonedTokens,
                src.SceneOverrides,
                src.TacticalGrid,
                src.HudDensityMode,
                clonedInitiative,
                clonedDice);
            if (!copyRes.IsSuccess)
            {
                return copyRes;
            }

            var saveRes = await _sessionRepository.SaveAsync(dir, copyRes.Value!, cancellationToken);
            if (!saveRes.IsSuccess)
            {
                return Result<SessionDocument>.Failure(saveRes.Error!);
            }

            var scenesRes = await _sceneRepository.ListAsync(dir, cancellationToken);
            var availableScenes = scenesRes.IsSuccess
                ? scenesRes.Value!.Scenes.ToDictionary(s => s.Id, s => s.Name)
                : null;

            _summaries = SortSummaries(_summaries.Concat([copyRes.Value!.ToSummary(availableScenes)]));
            return Result<SessionDocument>.Success(copyRes.Value);
        }
        finally
        {
            IsBusy = false;
        }
    }

    public async Task<Result> DeleteAsync(Guid sessionId, CancellationToken cancellationToken = default)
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
            var delRes = await _sessionRepository.DeleteAsync(dir, sessionId, cancellationToken);
            if (!delRes.IsSuccess)
            {
                return delRes;
            }

            _summaries = _summaries.Where(s => s.Id != sessionId).ToList();
            return Result.Success();
        }
        finally
        {
            IsBusy = false;
        }
    }

    public void ClearWarnings() => _warnings.Clear();

    private static List<SessionSummary> SortSummaries(IEnumerable<SessionSummary> items) =>
        items
            .OrderByDescending(s => s.UpdatedAtUtc)
            .ThenBy(s => s.Name, StringComparer.OrdinalIgnoreCase)
            .ThenBy(s => s.Id)
            .ToList();
}
