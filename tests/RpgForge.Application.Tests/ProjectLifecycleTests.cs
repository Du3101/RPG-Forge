using RpgForge.Application.Abstractions;
using RpgForge.Application.Commands;
using RpgForge.Application.Services;
using RpgForge.Domain.Assets;
using RpgForge.Domain.Characters;
using RpgForge.Domain.Common;
using RpgForge.Domain.Projects;
using Xunit;

namespace RpgForge.Application.Tests;

public sealed class ProjectLifecycleTests
{
    private sealed class FakeClock : IClock
    {
        public DateTimeOffset UtcNow { get; set; } = new(2026, 12, 31, 12, 0, 0, TimeSpan.Zero);
    }

    private sealed class FakeIdGenerator : IIdGenerator
    {
        private int _seq = 1;
        public Guid NewId() => Guid.Parse($"00000000-0000-0000-0000-{_seq++:D12}");
    }

    private sealed class InMemoryProjectRepo : IProjectRepository
    {
        public Dictionary<string, ProjectDocument> Stored { get; } = new(StringComparer.OrdinalIgnoreCase);
        public List<AppWarning> LoadWarnings { get; } = [];
        public TaskCompletionSource<bool>? Gate { get; set; }
        public int SaveCount { get; private set; }
        public Result NextSaveResult { get; set; } = Result.Success();

        public Task<Result> CreateAsync(ProjectDocument document, string directoryPath, CancellationToken cancellationToken = default)
        {
            if (Stored.ContainsKey(directoryPath))
            {
                return Task.FromResult(Result.Failure(ErrorCode.ProjectAlreadyExists));
            }

            Stored[directoryPath] = document;
            return Task.FromResult(Result.Success());
        }

        public async Task<Result<OpenProjectResult>> LoadAsync(string directoryPath, CancellationToken cancellationToken = default)
        {
            if (Gate is not null)
            {
                await Gate.Task;
            }

            if (!Stored.TryGetValue(directoryPath, out var doc))
            {
                return Result<OpenProjectResult>.Failure(ErrorCode.ProjectNotFound);
            }

            return Result<OpenProjectResult>.Success(new OpenProjectResult(doc, LoadWarnings.ToArray()));
        }

        public Task<Result> SaveAsync(ProjectDocument document, string directoryPath, CancellationToken cancellationToken = default)
        {
            SaveCount++;
            if (!NextSaveResult.IsSuccess)
            {
                return Task.FromResult(NextSaveResult);
            }

            Stored[directoryPath] = document;
            return Task.FromResult(Result.Success());
        }
    }

    private sealed class InMemoryRecentStore : IRecentProjectsStore
    {
        public List<RecentProjectEntry> Entries { get; } = [];

        public Task<LoadRecentProjectsResult> GetAllAsync(CancellationToken cancellationToken = default) =>
            Task.FromResult(new LoadRecentProjectsResult(Entries.ToArray()));

        public Task<Result> AddOrTouchAsync(RecentProjectEntry entry, CancellationToken cancellationToken = default)
        {
            Entries.RemoveAll(e => string.Equals(e.DirectoryPath, entry.DirectoryPath, StringComparison.OrdinalIgnoreCase));
            Entries.Insert(0, entry);
            return Task.FromResult(Result.Success());
        }

        public Task<Result> RemoveAsync(string directoryPath, CancellationToken cancellationToken = default)
        {
            Entries.RemoveAll(e => string.Equals(e.DirectoryPath, directoryPath, StringComparison.OrdinalIgnoreCase));
            return Task.FromResult(Result.Success());
        }
    }

    internal sealed class TestAssetCatalog : IAssetCatalog
    {
        private readonly List<AssetDefinition> _assets =
        [
            new("core.m0.silhouette.body_a", "asset.silhouette.body_a", AssetCategory.CharacterSilhouette, ["contemporary"], null, ["body_a"], null, "models/body_a.glb", null, "CC0", "RPG Forge"),
            new("core.m0.silhouette.body_b", "asset.silhouette.body_b", AssetCategory.CharacterSilhouette, ["contemporary"], null, ["body_b"], null, "models/body_b.glb", null, "CC0", "RPG Forge"),
            new("core.m0.upper.jacket", "asset.upper.jacket", AssetCategory.CharacterSegment, ["contemporary"], "upper", ["body_a", "body_b"], null, null, new Dictionary<string, string> { ["body_a"] = "models/u1a.glb", ["body_b"] = "models/u1b.glb" }, "CC0", "RPG Forge"),
            new("core.m0.upper.tactical", "asset.upper.tactical", AssetCategory.CharacterSegment, ["tactical"], "upper", ["body_a", "body_b"], null, null, new Dictionary<string, string> { ["body_a"] = "models/u2a.glb", ["body_b"] = "models/u2b.glb" }, "CC0", "RPG Forge"),
            new("core.m0.lower.jeans", "asset.lower.jeans", AssetCategory.CharacterSegment, ["contemporary"], "lower", ["body_a", "body_b"], null, null, new Dictionary<string, string> { ["body_a"] = "models/l1a.glb", ["body_b"] = "models/l1b.glb" }, "CC0", "RPG Forge"),
            new("core.m0.lower.tactical", "asset.lower.tactical", AssetCategory.CharacterSegment, ["tactical"], "lower", ["body_a", "body_b"], null, null, new Dictionary<string, string> { ["body_a"] = "models/l2a.glb", ["body_b"] = "models/l2b.glb" }, "CC0", "RPG Forge"),
            new("core.m0.acc.cap", "asset.acc.cap", AssetCategory.CharacterAccessory, ["contemporary"], "head", ["body_a", "body_b"], "Head", "models/cap.glb", null, "CC0", "RPG Forge"),
            new("core.m0.acc.backpack", "asset.acc.backpack", AssetCategory.CharacterAccessory, ["contemporary"], "back", ["body_a", "body_b"], "Chest", "models/backpack.glb", null, "CC0", "RPG Forge")
        ];

        public IReadOnlyList<AssetDefinition> GetSilhouettes() => _assets.Where(a => a.Category == AssetCategory.CharacterSilhouette).ToArray();
        public IReadOnlyList<AssetDefinition> GetSegments(ModularSlot slot, string silhouetteId) =>
            _assets.Where(a => a.Category == AssetCategory.CharacterSegment && a.Slot == slot.ToWireValue() && a.IsCompatibleWith(silhouetteId)).ToArray();
        public IReadOnlyList<AssetDefinition> GetAccessories(string silhouetteId) =>
            _assets.Where(a => a.Category == AssetCategory.CharacterAccessory && a.IsCompatibleWith(silhouetteId)).ToArray();
        public AssetDefinition? FindById(string assetId) => _assets.FirstOrDefault(a => a.Id == assetId);
        public string? ResolveModelPath(string assetId, string silhouetteId) => FindById(assetId)?.TryResolveModelPath(silhouetteId);
    }

    [Fact]
    public async Task CreateProjectAsync_CreatesUnderSanitizedSubfolderAndOpensCleanWorkspace()
    {
        var repo = new InMemoryProjectRepo();
        var recents = new InMemoryRecentStore();
        var service = new ProjectWorkspaceService(repo, recents, new TestAssetCatalog(), new FakeClock(), new FakeIdGenerator());
        var parentDir = Path.GetTempPath();

        var result = await service.CreateProjectAsync("Mesa Teste M0", parentDir);

        Assert.True(result.IsSuccess);
        var expectedPath = Path.Combine(parentDir, "mesa-teste-m0");
        Assert.Equal(WorkspaceMode.Clean, service.CurrentState.Mode);
        Assert.False(service.CurrentState.IsDirty);
        Assert.Equal(expectedPath, service.CurrentState.ProjectDirectory);
        Assert.True(repo.Stored.ContainsKey(expectedPath));
        Assert.Single(recents.Entries);
    }

    [Fact]
    public async Task OpenProjectAsync_WhenAssetMissing_AppliesFallbackMarksDirtyAndDoesNotAutoSave()
    {
        var repo = new InMemoryProjectRepo();
        var recents = new InMemoryRecentStore();
        var catalog = new TestAssetCatalog();
        var clock = new FakeClock();
        var service = new ProjectWorkspaceService(repo, recents, catalog, clock, new FakeIdGenerator());

        var badChar = ModularCharacterConfig.Create(
            Guid.NewGuid(),
            "body_a",
            "deleted.upper.removed",
            "core.m0.lower.jeans",
            ["deleted.acc.missing", "core.m0.acc.cap"]).Value!;
        var doc = ProjectDocument.Create(
            Guid.NewGuid(),
            ProjectName.Create("Projeto Antigo").Value!,
            clock.UtcNow,
            clock.UtcNow,
            VisualProfile.PsxSoft,
            badChar).Value!;

        var projectDir = Path.Combine(Path.GetTempPath(), "projeto-antigo");
        repo.Stored[projectDir] = doc;

        var result = await service.OpenProjectAsync(projectDir);

        Assert.True(result.IsSuccess);
        Assert.Contains(result.Value!.Warnings, w => w.Code == WarningCode.MissingAssetFallbackApplied);
        Assert.True(service.CurrentState.IsDirty);
        Assert.Equal(0, repo.SaveCount);
        Assert.Equal("core.m0.upper.jacket", service.CurrentState.CurrentProject!.ProofCharacter.UpperPartId);
        Assert.Equal(["core.m0.acc.cap"], service.CurrentState.CurrentProject.ProofCharacter.ActiveAccessoryIds);
    }

    [Fact]
    public async Task OpenProjectAsync_WhileLoading_BlocksDuplicateOpen()
    {
        var repo = new InMemoryProjectRepo { Gate = new TaskCompletionSource<bool>() };
        var recents = new InMemoryRecentStore();
        var service = new ProjectWorkspaceService(repo, recents, new TestAssetCatalog(), new FakeClock(), new FakeIdGenerator());
        var projectDir = Path.Combine(Path.GetTempPath(), "busy-proj");
        var validChar = ModularCharacterConfig.Create(Guid.NewGuid(), "body_a", "core.m0.upper.jacket", "core.m0.lower.jeans").Value!;
        repo.Stored[projectDir] = ProjectDocument.Create(Guid.NewGuid(), ProjectName.Create("Busy").Value!, DateTimeOffset.UtcNow, DateTimeOffset.UtcNow, VisualProfile.Clean, validChar).Value!;

        var firstTask = service.OpenProjectAsync(projectDir);
        Assert.True(service.CurrentState.IsBusy);

        var secondResult = await service.OpenProjectAsync(projectDir);
        Assert.False(secondResult.IsSuccess);

        repo.Gate.SetResult(true);
        var firstResult = await firstTask;
        Assert.True(firstResult.IsSuccess);
        Assert.False(service.CurrentState.IsBusy);
    }
}
