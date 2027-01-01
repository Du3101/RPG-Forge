using System.Text.RegularExpressions;
using RpgForge.Application.Abstractions;
using RpgForge.Domain.Characters;
using RpgForge.Domain.Common;

namespace RpgForge.Application.Services;

public sealed class CharacterGalleryService : ICharacterGalleryService
{
    private readonly IProjectWorkspaceService _workspaceService;
    private readonly ICharacterRepository _characterRepository;
    private readonly ICharacterTransferService? _transferService;
    private readonly IClock _clock;
    private readonly IIdGenerator _idGenerator;

    private readonly List<CharacterDocument> _loadedCharacters = [];
    private List<CharacterSummary> _summaries = [];
    private List<AppWarning> _warnings = [];

    public IReadOnlyList<CharacterSummary> CurrentSummaries => _summaries;
    public IReadOnlyList<AppWarning> ActiveWarnings => _warnings;
    public bool IsBusy { get; private set; }

    public CharacterGalleryService(
        IProjectWorkspaceService workspaceService,
        ICharacterRepository characterRepository,
        IClock clock,
        IIdGenerator idGenerator,
        ICharacterTransferService? transferService = null)
    {
        _workspaceService = workspaceService;
        _characterRepository = characterRepository;
        _clock = clock;
        _idGenerator = idGenerator;
        _transferService = transferService;
    }

    public async Task<Result<IReadOnlyList<CharacterSummary>>> RefreshAsync(CancellationToken cancellationToken = default)
    {
        var state = _workspaceService.CurrentState;
        if (state.CurrentProject is null || string.IsNullOrWhiteSpace(state.ProjectDirectory))
        {
            return Result<IReadOnlyList<CharacterSummary>>.Failure(ErrorCode.NoOpenProject);
        }

        if (IsBusy)
        {
            return Result<IReadOnlyList<CharacterSummary>>.Failure(ErrorCode.SaveFailedIo, "gallery_busy");
        }

        IsBusy = true;
        try
        {
            _loadedCharacters.Clear();
            _warnings.Clear();

            if (state.IsReadOnlyProject && _workspaceService.MigratedInMemoryCharacter is not null)
            {
                _loadedCharacters.Add(_workspaceService.MigratedInMemoryCharacter);
                RebuildSummaries();
                return Result<IReadOnlyList<CharacterSummary>>.Success(_summaries);
            }

            var listRes = await _characterRepository.ListAsync(state.ProjectDirectory, cancellationToken);
            if (!listRes.IsSuccess)
            {
                return Result<IReadOnlyList<CharacterSummary>>.Failure(listRes.Error!);
            }

            _loadedCharacters.AddRange(listRes.Value!.Characters);
            _warnings.AddRange(listRes.Value.Warnings);
            RebuildSummaries();
            return Result<IReadOnlyList<CharacterSummary>>.Success(_summaries);
        }
        finally
        {
            IsBusy = false;
        }
    }

    public IReadOnlyList<CharacterSummary> Filter(string? query, CharacterRole? roleFilter = null)
    {
        IEnumerable<CharacterSummary> items = _summaries;

        if (roleFilter is not null)
        {
            items = items.Where(s => s.Role == roleFilter.Value);
        }

        if (!string.IsNullOrWhiteSpace(query))
        {
            var needle = query.Trim();
            items = items.Where(s =>
                s.Name.Contains(needle, StringComparison.OrdinalIgnoreCase) ||
                s.Occupation.Contains(needle, StringComparison.OrdinalIgnoreCase));
        }

        return items.ToArray();
    }

    public async Task<Result<CharacterDocument>> CreateAsync(string defaultNameBase, CancellationToken cancellationToken = default)
    {
        var state = _workspaceService.CurrentState;
        if (state.CurrentProject is null || string.IsNullOrWhiteSpace(state.ProjectDirectory))
        {
            return Result<CharacterDocument>.Failure(ErrorCode.NoOpenProject);
        }

        if (state.IsReadOnlyProject)
        {
            return Result<CharacterDocument>.Failure(ErrorCode.SaveFailedPermission);
        }

        if (IsBusy)
        {
            return Result<CharacterDocument>.Failure(ErrorCode.SaveFailedIo, "gallery_busy");
        }

        IsBusy = true;
        try
        {
            var nameBase = string.IsNullOrWhiteSpace(defaultNameBase) ? "Novo Personagem" : defaultNameBase.Trim();
            var name = BuildUniqueDefaultName(nameBase, _loadedCharacters.Select(c => c.Sheet.Name));
            var now = _clock.UtcNow;
            var sheetRes = CharacterSheet.Create(name, CharacterRole.Pc);
            if (!sheetRes.IsSuccess)
            {
                return Result<CharacterDocument>.Failure(sheetRes.Error!);
            }

            var docRes = CharacterDocument.Create(
                _idGenerator.NewId(),
                now,
                now,
                CharacterPose.Idle,
                CharacterAppearance.Default,
                sheetRes.Value!);
            if (!docRes.IsSuccess)
            {
                return Result<CharacterDocument>.Failure(docRes.Error!);
            }

            var saveRes = await _characterRepository.SaveAsync(state.ProjectDirectory, docRes.Value!, cancellationToken);
            if (!saveRes.IsSuccess)
            {
                return Result<CharacterDocument>.Failure(saveRes.Error!);
            }

            UpsertInternal(docRes.Value!);
            return Result<CharacterDocument>.Success(docRes.Value!);
        }
        finally
        {
            IsBusy = false;
        }
    }

    public async Task<Result<CharacterDocument>> OpenAsync(Guid characterId, CancellationToken cancellationToken = default)
    {
        var state = _workspaceService.CurrentState;
        if (state.CurrentProject is null || string.IsNullOrWhiteSpace(state.ProjectDirectory))
        {
            return Result<CharacterDocument>.Failure(ErrorCode.NoOpenProject);
        }

        if (state.IsReadOnlyProject && _workspaceService.MigratedInMemoryCharacter?.Id == characterId)
        {
            return Result<CharacterDocument>.Success(_workspaceService.MigratedInMemoryCharacter);
        }

        var loadRes = await _characterRepository.LoadAsync(state.ProjectDirectory, characterId, cancellationToken);
        if (!loadRes.IsSuccess)
        {
            return loadRes;
        }

        UpsertInternal(loadRes.Value!);
        return loadRes;
    }

    public async Task<Result<CharacterDocument>> DuplicateAsync(Guid sourceId, string copySuffixWord, CancellationToken cancellationToken = default)
    {
        var state = _workspaceService.CurrentState;
        if (state.CurrentProject is null || string.IsNullOrWhiteSpace(state.ProjectDirectory))
        {
            return Result<CharacterDocument>.Failure(ErrorCode.NoOpenProject);
        }

        if (state.IsReadOnlyProject)
        {
            return Result<CharacterDocument>.Failure(ErrorCode.SaveFailedPermission);
        }

        if (IsBusy)
        {
            return Result<CharacterDocument>.Failure(ErrorCode.SaveFailedIo, "gallery_busy");
        }

        IsBusy = true;
        try
        {
            var source = _loadedCharacters.FirstOrDefault(c => c.Id == sourceId);
            if (source is null)
            {
                var loaded = await _characterRepository.LoadAsync(state.ProjectDirectory, sourceId, cancellationToken);
                if (!loaded.IsSuccess)
                {
                    return loaded;
                }

                source = loaded.Value!;
            }

            var suffixWord = string.IsNullOrWhiteSpace(copySuffixWord) ? "Cópia" : copySuffixWord.Trim();
            var newName = BuildSuffixedName(source.Sheet.Name, suffixWord, _loadedCharacters.Select(c => c.Sheet.Name), normalizePriorSuffix: true);

            var regeneratedFields = source.Sheet.FreeFields
                .Select(f => FreeFieldEntry.Create(_idGenerator.NewId(), f.Key, f.Value).Value!)
                .ToArray();

            var sheetRes = source.Sheet.WithFixedFields(
                newName,
                source.Sheet.Role,
                source.Sheet.Age,
                source.Sheet.Occupation,
                source.Sheet.PhysicalDescription,
                source.Sheet.Personality,
                source.Sheet.Backstory,
                source.Sheet.Equipment,
                source.Sheet.Notes);
            if (!sheetRes.IsSuccess)
            {
                return Result<CharacterDocument>.Failure(sheetRes.Error!);
            }

            var duplicate = source.WithNewIdentity(_idGenerator.NewId(), _clock.UtcNow, sheetRes.Value!, regeneratedFields);
            var saveRes = await _characterRepository.SaveAsync(state.ProjectDirectory, duplicate, cancellationToken);
            if (!saveRes.IsSuccess)
            {
                return Result<CharacterDocument>.Failure(saveRes.Error!);
            }

            UpsertInternal(duplicate);
            return Result<CharacterDocument>.Success(duplicate);
        }
        finally
        {
            IsBusy = false;
        }
    }

    public async Task<Result> DeleteAsync(Guid characterId, CancellationToken cancellationToken = default)
    {
        var state = _workspaceService.CurrentState;
        if (state.CurrentProject is null || string.IsNullOrWhiteSpace(state.ProjectDirectory))
        {
            return Result.Failure(ErrorCode.NoOpenProject);
        }

        if (state.IsReadOnlyProject)
        {
            return Result.Failure(ErrorCode.SaveFailedPermission);
        }

        if (IsBusy)
        {
            return Result.Failure(ErrorCode.SaveFailedIo, "gallery_busy");
        }

        IsBusy = true;
        try
        {
            var deleteRes = await _characterRepository.DeleteAsync(state.ProjectDirectory, characterId, cancellationToken);
            if (!deleteRes.IsSuccess)
            {
                return deleteRes;
            }

            _loadedCharacters.RemoveAll(c => c.Id == characterId);
            RebuildSummaries();
            return Result.Success();
        }
        finally
        {
            IsBusy = false;
        }
    }

    public async Task<Result> ExportAsync(Guid characterId, string targetFilePath, CancellationToken cancellationToken = default)
    {
        if (_transferService is null)
        {
            return Result.Failure(ErrorCode.ExportFailedIo, "transfer_unavailable");
        }

        var state = _workspaceService.CurrentState;
        if (state.CurrentProject is null || string.IsNullOrWhiteSpace(state.ProjectDirectory))
        {
            return Result.Failure(ErrorCode.NoOpenProject);
        }

        if (IsBusy)
        {
            return Result.Failure(ErrorCode.ExportFailedIo, "gallery_busy");
        }

        IsBusy = true;
        try
        {
            CharacterDocument? target = _loadedCharacters.FirstOrDefault(c => c.Id == characterId);
            if (target is null && state.IsReadOnlyProject && _workspaceService.MigratedInMemoryCharacter?.Id == characterId)
            {
                target = _workspaceService.MigratedInMemoryCharacter;
            }

            if (target is null)
            {
                var loaded = await _characterRepository.LoadAsync(state.ProjectDirectory, characterId, cancellationToken);
                if (!loaded.IsSuccess)
                {
                    return Result.Failure(loaded.Error!);
                }

                target = loaded.Value!;
            }

            return await _transferService.ExportAsync(target, targetFilePath, cancellationToken);
        }
        finally
        {
            IsBusy = false;
        }
    }

    public async Task<Result<ImportedCharacterResult>> ImportAsync(string sourceFilePath, string importedSuffixWord, CancellationToken cancellationToken = default)
    {
        if (_transferService is null)
        {
            return Result<ImportedCharacterResult>.Failure(ErrorCode.ImportFileInvalid, "transfer_unavailable");
        }

        var state = _workspaceService.CurrentState;
        if (state.CurrentProject is null || string.IsNullOrWhiteSpace(state.ProjectDirectory))
        {
            return Result<ImportedCharacterResult>.Failure(ErrorCode.NoOpenProject);
        }

        if (state.IsReadOnlyProject)
        {
            return Result<ImportedCharacterResult>.Failure(ErrorCode.SaveFailedPermission);
        }

        if (IsBusy)
        {
            return Result<ImportedCharacterResult>.Failure(ErrorCode.ImportFileInvalid, "gallery_busy");
        }

        IsBusy = true;
        try
        {
            var existingNames = _loadedCharacters.Select(c => c.Sheet.Name).ToArray();
            var suffixWord = string.IsNullOrWhiteSpace(importedSuffixWord) ? "Importado" : importedSuffixWord.Trim();
            var imported = await _transferService.ImportAsync(sourceFilePath, state.ProjectDirectory, existingNames, suffixWord, cancellationToken);
            if (!imported.IsSuccess)
            {
                return imported;
            }

            UpsertInternal(imported.Value!.Character);
            return imported;
        }
        finally
        {
            IsBusy = false;
        }
    }

    public void ClearWarnings() => _warnings.Clear();

    public void UpsertInMemorySummary(CharacterDocument document) => UpsertInternal(document);

    public static string BuildUniqueDefaultName(string baseName, IEnumerable<string> existingNames)
    {
        var taken = new HashSet<string>(existingNames, StringComparer.OrdinalIgnoreCase);
        var trimmed = Truncate(baseName.Trim(), CharacterSheet.MaxNameLength);
        if (!taken.Contains(trimmed))
        {
            return trimmed;
        }

        for (var n = 2; n < 10_000; n++)
        {
            var suffix = $" {n}";
            var candidate = Truncate(trimmed, CharacterSheet.MaxNameLength - suffix.Length) + suffix;
            if (!taken.Contains(candidate))
            {
                return candidate;
            }
        }

        return Truncate($"{trimmed} {Guid.NewGuid():N}", CharacterSheet.MaxNameLength);
    }

    public static string BuildSuffixedName(
        string originalName,
        string suffixWord,
        IEnumerable<string> existingNames,
        bool normalizePriorSuffix)
    {
        var taken = new HashSet<string>(existingNames, StringComparer.OrdinalIgnoreCase);
        var baseName = originalName.Trim();

        if (normalizePriorSuffix)
        {
            var pattern = $@"\s*\({Regex.Escape(suffixWord)}(?:\s+\d+)?\)$";
            var stripped = Regex.Replace(baseName, pattern, string.Empty, RegexOptions.IgnoreCase).Trim();
            if (!string.IsNullOrWhiteSpace(stripped))
            {
                baseName = stripped;
            }
        }

        var firstSuffix = $" ({suffixWord})";
        var firstCandidate = Truncate(baseName, CharacterSheet.MaxNameLength - firstSuffix.Length).TrimEnd() + firstSuffix;
        if (!taken.Contains(firstCandidate))
        {
            return firstCandidate;
        }

        for (var n = 2; n < 10_000; n++)
        {
            var suffix = $" ({suffixWord} {n})";
            var candidate = Truncate(baseName, CharacterSheet.MaxNameLength - suffix.Length).TrimEnd() + suffix;
            if (!taken.Contains(candidate))
            {
                return candidate;
            }
        }

        return Truncate($"{baseName}{firstSuffix}", CharacterSheet.MaxNameLength);
    }

    private void UpsertInternal(CharacterDocument doc)
    {
        _loadedCharacters.RemoveAll(c => c.Id == doc.Id);
        _loadedCharacters.Add(doc);
        RebuildSummaries();
    }

    private void RebuildSummaries()
    {
        _summaries = _loadedCharacters
            .Select(c => c.ToSummary())
            .OrderByDescending(s => s.UpdatedAtUtc)
            .ThenBy(s => s.Name, StringComparer.OrdinalIgnoreCase)
            .ThenBy(s => s.Id)
            .ToList();
    }

    private static string Truncate(string value, int maxLength) =>
        value.Length <= maxLength ? value : value[..Math.Max(1, maxLength)];
}
