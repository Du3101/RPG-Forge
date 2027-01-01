using RpgForge.Application.Abstractions;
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
        public DateTimeOffset UtcNow { get; set; } = new(2027, 1, 1, 12, 0, 0, TimeSpan.Zero);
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
        public CharacterDocument? LoadMigratedCharacter { get; set; }
        public TaskCompletionSource<bool>? Gate { get; set; }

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

            return Result<OpenProjectResult>.Success(new OpenProjectResult(doc, LoadWarnings.ToArray(), LoadMigratedCharacter));
        }

        public Task<Result> SaveAsync(ProjectDocument document, string directoryPath, CancellationToken cancellationToken = default)
        {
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
        private static readonly string[] Both = ["body_a", "body_b"];

        private readonly List<AssetDefinition> _assets =
        [
            new("core.m0.silhouette.body_a", "asset.silhouette.body_a", AssetCategory.CharacterSilhouette, ["urban"], null, ["body_a"], null, "models/body_a.glb", null, "L", "RPG Forge"),
            new("core.m0.silhouette.body_b", "asset.silhouette.body_b", AssetCategory.CharacterSilhouette, ["urban"], null, ["body_b"], null, "models/body_b.glb", null, "L", "RPG Forge"),
            new("core.m1.head.classic", "asset.head.classic", AssetCategory.CharacterHead, ["urban"], null, Both, null, "models/head_classic.glb", null, "L", "RPG Forge"),
            new("core.m1.head.angular", "asset.head.angular", AssetCategory.CharacterHead, ["sci_fi"], null, Both, null, "models/head_angular.glb", null, "L", "RPG Forge"),
            new("core.m1.face.eyes.determined", "asset.face.eyes.determined", AssetCategory.FaceLayer, ["urban"], "eyes", [], null, null, null, "L", "RPG Forge", null, false, "textures/face/eyes_determined.png"),
            new("core.m1.face.brows.neutral", "asset.face.brows.neutral", AssetCategory.FaceLayer, ["urban"], "eyebrows", [], null, null, null, "L", "RPG Forge", null, false, "textures/face/brows_neutral.png"),
            new("core.m1.face.mouth.neutral", "asset.face.mouth.neutral", AssetCategory.FaceLayer, ["urban"], "mouth", [], null, null, null, "L", "RPG Forge", null, false, "textures/face/mouth_neutral.png"),
            new("core.m1.face.detail.beard", "asset.face.detail.beard", AssetCategory.FaceLayer, ["medieval"], "detail", [], null, null, null, "L", "RPG Forge", null, false, "textures/face/detail_beard.png"),
            new("core.m0.upper.jacket", "asset.upper.jacket", AssetCategory.CharacterSegment, ["urban"], "upper", Both, null, null, new Dictionary<string, string> { ["body_a"] = "models/u1a.glb", ["body_b"] = "models/u1b.glb" }, "L", "RPG Forge"),
            new("core.m0.upper.tactical", "asset.upper.tactical", AssetCategory.CharacterSegment, ["sci_fi"], "upper", Both, null, null, new Dictionary<string, string> { ["body_a"] = "models/u2a.glb", ["body_b"] = "models/u2b.glb" }, "L", "RPG Forge"),
            new("core.m0.lower.jeans", "asset.lower.jeans", AssetCategory.CharacterSegment, ["urban"], "lower", Both, null, null, new Dictionary<string, string> { ["body_a"] = "models/l1a.glb", ["body_b"] = "models/l1b.glb" }, "L", "RPG Forge"),
            new("core.m0.lower.tactical", "asset.lower.tactical", AssetCategory.CharacterSegment, ["sci_fi"], "lower", Both, null, null, new Dictionary<string, string> { ["body_a"] = "models/l2a.glb", ["body_b"] = "models/l2b.glb" }, "L", "RPG Forge"),
            new("core.m1.hands.bare", "asset.hands.bare", AssetCategory.CharacterSegment, ["urban"], "hands", Both, null, "models/hands_bare.glb", null, "L", "RPG Forge"),
            new("core.m1.hands.leather_gloves", "asset.hands.leather_gloves", AssetCategory.CharacterSegment, ["medieval"], "hands", Both, null, "models/hands_gloves.glb", null, "L", "RPG Forge"),
            new("core.m1.feet.boots_urban", "asset.feet.boots_urban", AssetCategory.CharacterSegment, ["urban"], "feet", Both, null, "models/feet_urban.glb", null, "L", "RPG Forge"),
            new("core.m1.feet.boots_cyber", "asset.feet.boots_cyber", AssetCategory.CharacterSegment, ["sci_fi"], "feet", Both, null, "models/feet_cyber.glb", null, "L", "RPG Forge"),
            new("core.m1.hair.short", "asset.hair.short", AssetCategory.CharacterAccessory, ["urban"], "hair", Both, "Head", "models/hair_short.glb", null, "L", "RPG Forge"),
            new("core.m0.acc.cap", "asset.acc.cap", AssetCategory.CharacterAccessory, ["urban"], "headwear", Both, "Head", "models/cap.glb", null, "L", "RPG Forge", null, false),
            new("core.m1.headwear.helmet_medieval", "asset.headwear.helmet_medieval", AssetCategory.CharacterAccessory, ["medieval"], "headwear", Both, "Head", "models/helmet.glb", null, "L", "RPG Forge", null, true),
            new("core.m1.facewear.glasses", "asset.facewear.glasses", AssetCategory.CharacterAccessory, ["urban"], "facewear", Both, "Head", "models/glasses.glb", null, "L", "RPG Forge"),
            new("core.m0.acc.backpack", "asset.acc.backpack", AssetCategory.CharacterAccessory, ["urban"], "back", Both, "Chest", "models/backpack.glb", null, "L", "RPG Forge"),
            new("core.m1.hand.flashlight", "asset.hand.flashlight", AssetCategory.CharacterAccessory, ["urban"], "right_hand", Both, "Hand.R", "models/flashlight.glb", null, "L", "RPG Forge")
        ];

        private readonly List<AppearancePresetDefinition> _presets =
        [
            new("preset.urban_investigator", "preset.urban_investigator", ["urban"], CharacterAppearance.Default)
        ];

        public IReadOnlyList<AssetDefinition> GetSilhouettes() => _assets.Where(a => a.Category == AssetCategory.CharacterSilhouette).ToArray();
        public IReadOnlyList<AssetDefinition> GetHeads(string silhouetteId) => _assets.Where(a => a.Category == AssetCategory.CharacterHead && a.IsCompatibleWith(silhouetteId)).ToArray();
        public IReadOnlyList<AssetDefinition> GetFaceLayers(FaceLayerCategory category) => _assets.Where(a => a.Category == AssetCategory.FaceLayer && a.Slot == category.ToWireValue()).ToArray();
        public IReadOnlyList<AssetDefinition> GetSegments(ModularSlot slot, string silhouetteId) =>
            _assets.Where(a => a.Category == AssetCategory.CharacterSegment && a.Slot == slot.ToWireValue() && a.IsCompatibleWith(silhouetteId)).ToArray();
        public IReadOnlyList<AssetDefinition> GetAccessories(string silhouetteId, AccessorySlot? slot = null) =>
            _assets.Where(a => a.Category == AssetCategory.CharacterAccessory && a.IsCompatibleWith(silhouetteId) && (slot is null || a.Slot == slot.Value.ToWireValue())).ToArray();
        public IReadOnlyList<AppearancePresetDefinition> GetPresets() => _presets;
        public IReadOnlyList<AssetDefinition> SearchAssets(AssetCategory? category = null, string? slot = null, string? silhouetteId = null, IReadOnlyCollection<string>? settingTags = null, string? query = null, Func<string, string>? labelResolver = null) => _assets;
        public AssetDefinition? FindById(string assetId) => _assets.FirstOrDefault(a => a.Id == assetId);
        public string? ResolveModelPath(string assetId, string silhouetteId) => FindById(assetId)?.TryResolveModelPath(silhouetteId);
        public string? ResolveTexturePath(string assetId) => FindById(assetId)?.TextureRelativePath;
        public string? ResolvePackRoot(string assetId) => null;
    }

    [Fact]
    public async Task CreateProjectAsync_CreatesV2AndOpensGallery()
    {
        var repo = new InMemoryProjectRepo();
        var recents = new InMemoryRecentStore();
        var service = new ProjectWorkspaceService(repo, recents, new FakeClock(), new FakeIdGenerator());
        var parentDir = Path.GetTempPath();

        var result = await service.CreateProjectAsync("Mesa Teste M1", parentDir);

        Assert.True(result.IsSuccess);
        var expectedPath = Path.Combine(parentDir, "mesa-teste-m1");
        Assert.Equal(WorkspaceMode.Gallery, service.CurrentState.Mode);
        Assert.Equal(2, result.Value!.Document.SchemaVersion);
        Assert.False(service.CurrentState.IsDirty);
        Assert.Equal(expectedPath, service.CurrentState.ProjectDirectory);
        Assert.True(repo.Stored.ContainsKey(expectedPath));
        Assert.Single(recents.Entries);
    }

    [Fact]
    public async Task OpenProjectAsync_ReadOnlyMigration_MarksReadOnlyAndExposesInMemoryCharacter()
    {
        var repo = new InMemoryProjectRepo();
        var recents = new InMemoryRecentStore();
        var clock = new FakeClock();
        var service = new ProjectWorkspaceService(repo, recents, clock, new FakeIdGenerator());

        var project = ProjectDocument.Create(Guid.NewGuid(), ProjectName.Create("Projeto M0").Value!, clock.UtcNow, clock.UtcNow, VisualProfile.PsxSoft).Value!;
        var migratedChar = CharacterDocument.Create(Guid.NewGuid(), clock.UtcNow, clock.UtcNow, CharacterPose.Idle, CharacterAppearance.Default, CharacterSheet.Create("Personagem Migrado (M0)", CharacterRole.Pc).Value!).Value!;
        var dir = Path.Combine(Path.GetTempPath(), "projeto-m0-ro");
        repo.Stored[dir] = project;
        repo.LoadWarnings.Add(new AppWarning(WarningCode.ProjectMigratedReadOnly));
        repo.LoadMigratedCharacter = migratedChar;

        var result = await service.OpenProjectAsync(dir);

        Assert.True(result.IsSuccess);
        Assert.Equal(WorkspaceMode.Gallery, service.CurrentState.Mode);
        Assert.True(service.CurrentState.IsReadOnlyProject);
        Assert.Equal(migratedChar.Id, service.MigratedInMemoryCharacter?.Id);
    }

    [Fact]
    public async Task OpenProjectAsync_WhileLoading_BlocksDuplicateOpen()
    {
        var repo = new InMemoryProjectRepo { Gate = new TaskCompletionSource<bool>() };
        var recents = new InMemoryRecentStore();
        var service = new ProjectWorkspaceService(repo, recents, new FakeClock(), new FakeIdGenerator());
        var projectDir = Path.Combine(Path.GetTempPath(), "busy-proj-m1");
        repo.Stored[projectDir] = ProjectDocument.Create(Guid.NewGuid(), ProjectName.Create("Busy").Value!, DateTimeOffset.UtcNow, DateTimeOffset.UtcNow, VisualProfile.Clean).Value!;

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
