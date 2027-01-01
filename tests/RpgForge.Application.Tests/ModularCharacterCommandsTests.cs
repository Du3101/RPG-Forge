using System.Text.Json;
using RpgForge.Application.Abstractions;
using RpgForge.Application.Commands;
using RpgForge.Application.Services;
using RpgForge.Domain.Assets;
using RpgForge.Domain.Characters;
using RpgForge.Domain.Common;
using RpgForge.Domain.Projects;
using Xunit;

namespace RpgForge.Application.Tests;

public sealed class ModularCharacterCommandsTests
{
    private sealed class FakeClock : IClock
    {
        public DateTimeOffset UtcNow { get; set; } = new(2026, 12, 31, 14, 0, 0, TimeSpan.Zero);
    }

    private sealed class FakeIds : IIdGenerator
    {
        private int _i = 1;
        public Guid NewId() => Guid.Parse($"00000000-0000-0000-0000-{_i++:D12}");
    }

    private sealed class StubRepo : IProjectRepository
    {
        public Task<Result> CreateAsync(ProjectDocument d, string p, CancellationToken ct = default) => Task.FromResult(Result.Success());
        public Task<Result<OpenProjectResult>> LoadAsync(string p, CancellationToken ct = default) => throw new NotSupportedException();
        public Task<Result> SaveAsync(ProjectDocument d, string p, CancellationToken ct = default) => Task.FromResult(Result.Success());
    }

    private sealed class StubRecents : IRecentProjectsStore
    {
        public Task<LoadRecentProjectsResult> GetAllAsync(CancellationToken ct = default) => Task.FromResult(new LoadRecentProjectsResult([]));
        public Task<Result> AddOrTouchAsync(RecentProjectEntry e, CancellationToken ct = default) => Task.FromResult(Result.Success());
        public Task<Result> RemoveAsync(string p, CancellationToken ct = default) => Task.FromResult(Result.Success());
    }

    private static async Task<ProjectWorkspaceService> CreateOpenWorkspaceAsync()
    {
        var service = new ProjectWorkspaceService(
            new StubRepo(),
            new StubRecents(),
            new ProjectLifecycleTests.TestAssetCatalog(),
            new FakeClock(),
            new FakeIds());

        var created = await service.CreateProjectAsync("Modular Test", Path.GetTempPath());
        Assert.True(created.IsSuccess);
        return service;
    }

    [Fact]
    public async Task Commands_SerializePolymorphicallyWithTypeDiscriminator()
    {
        var service = await CreateOpenWorkspaceAsync();
        var projectId = service.CurrentState.CurrentProject!.Id;
        IAppCommand[] commands =
        [
            new SelectSilhouetteCommand(Guid.NewGuid(), DateTimeOffset.UtcNow, null, projectId, BodySilhouetteId.BodyB),
            new EquipGarmentCommand(Guid.NewGuid(), DateTimeOffset.UtcNow, null, projectId, ModularSlot.Upper, "core.m0.upper.tactical"),
            new ToggleAccessoryCommand(Guid.NewGuid(), DateTimeOffset.UtcNow, null, projectId, "core.m0.acc.cap", true)
        ];

        foreach (var cmd in commands)
        {
            var json = JsonSerializer.Serialize<IAppCommand>(cmd);
            Assert.Contains("\"$type\"", json);
            var roundTrip = JsonSerializer.Deserialize<IAppCommand>(json);
            Assert.Equal(cmd, roundTrip);
        }
    }

    [Fact]
    public async Task ApplyCommand_ValidMatrixAndRapidSwitches_KeepConsistentState()
    {
        var service = await CreateOpenWorkspaceAsync();
        var projectId = service.CurrentState.CurrentProject!.Id;
        var notified = 0;
        service.StateChanged += (_, _) => notified++;

        Assert.True(service.ApplyCommand(new SelectSilhouetteCommand(Guid.NewGuid(), DateTimeOffset.UtcNow, null, projectId, BodySilhouetteId.BodyB)).IsSuccess);
        Assert.True(service.ApplyCommand(new EquipGarmentCommand(Guid.NewGuid(), DateTimeOffset.UtcNow, null, projectId, ModularSlot.Upper, "core.m0.upper.tactical")).IsSuccess);
        Assert.True(service.ApplyCommand(new EquipGarmentCommand(Guid.NewGuid(), DateTimeOffset.UtcNow, null, projectId, ModularSlot.Lower, "core.m0.lower.tactical")).IsSuccess);
        Assert.True(service.ApplyCommand(new ToggleAccessoryCommand(Guid.NewGuid(), DateTimeOffset.UtcNow, null, projectId, "core.m0.acc.cap", true)).IsSuccess);
        Assert.True(service.ApplyCommand(new ToggleAccessoryCommand(Guid.NewGuid(), DateTimeOffset.UtcNow, null, projectId, "core.m0.acc.cap", true)).IsSuccess);
        Assert.True(service.ApplyCommand(new ToggleAccessoryCommand(Guid.NewGuid(), DateTimeOffset.UtcNow, null, projectId, "core.m0.acc.backpack", true)).IsSuccess);
        Assert.True(service.ApplyCommand(new ToggleAccessoryCommand(Guid.NewGuid(), DateTimeOffset.UtcNow, null, projectId, "core.m0.acc.cap", false)).IsSuccess);

        var character = service.CurrentState.CurrentProject.ProofCharacter;
        Assert.Equal(BodySilhouetteId.BodyB, character.SilhouetteId);
        Assert.Equal("core.m0.upper.tactical", character.UpperPartId);
        Assert.Equal("core.m0.lower.tactical", character.LowerPartId);
        Assert.Equal(["core.m0.acc.backpack"], character.ActiveAccessoryIds);
        Assert.True(service.CurrentState.IsDirty);
        Assert.Equal(6, notified);
        Assert.Equal(6, service.History.Entries.Count);
    }

    [Fact]
    public async Task ApplyCommand_WhenAssetInvalidOrWrongSlot_ReturnsTypedFailure()
    {
        var service = await CreateOpenWorkspaceAsync();
        var projectId = service.CurrentState.CurrentProject!.Id;

        var missing = service.ApplyCommand(new EquipGarmentCommand(Guid.NewGuid(), DateTimeOffset.UtcNow, null, projectId, ModularSlot.Upper, "non.existent"));
        Assert.False(missing.IsSuccess);
        Assert.Equal(ErrorCode.AssetNotFound, missing.Error?.Code);

        var wrongSlot = service.ApplyCommand(new EquipGarmentCommand(Guid.NewGuid(), DateTimeOffset.UtcNow, null, projectId, ModularSlot.Upper, "core.m0.lower.jeans"));
        Assert.False(wrongSlot.IsSuccess);
        Assert.Equal(ErrorCode.IncompatibleAsset, wrongSlot.Error?.Code);
    }

    private sealed class MultiHeadAccessoryCatalog : IAssetCatalog
    {
        private readonly IAssetCatalog _inner = new ProjectLifecycleTests.TestAssetCatalog();
        private readonly AssetDefinition _helmet = new(
            "core.m0.acc.helmet",
            "asset.acc.helmet",
            AssetCategory.CharacterAccessory,
            ["tactical"],
            "head",
            ["body_a", "body_b"],
            "Head",
            "models/helmet.glb",
            null,
            "CC0",
            "RPG Forge");

        public IReadOnlyList<AssetDefinition> GetSilhouettes() => _inner.GetSilhouettes();
        public IReadOnlyList<AssetDefinition> GetSegments(ModularSlot slot, string silhouetteId) => _inner.GetSegments(slot, silhouetteId);
        public IReadOnlyList<AssetDefinition> GetAccessories(string silhouetteId) => [.. _inner.GetAccessories(silhouetteId), _helmet];
        public AssetDefinition? FindById(string assetId) => assetId == _helmet.Id ? _helmet : _inner.FindById(assetId);
        public string? ResolveModelPath(string assetId, string silhouetteId) => FindById(assetId)?.TryResolveModelPath(silhouetteId);
    }

    [Fact]
    public async Task ToggleAccessoryCommand_WhenSameSlotOccupied_ReplacesPreviousAndKeepsOtherSlots()
    {
        var service = new ProjectWorkspaceService(
            new StubRepo(),
            new StubRecents(),
            new MultiHeadAccessoryCatalog(),
            new FakeClock(),
            new FakeIds());

        var created = await service.CreateProjectAsync("Accessory Slot Test", Path.GetTempPath());
        Assert.True(created.IsSuccess);
        var projectId = created.Value!.Document.Id;

        Assert.True(service.ApplyCommand(new ToggleAccessoryCommand(Guid.NewGuid(), DateTimeOffset.UtcNow, null, projectId, "core.m0.acc.cap", true)).IsSuccess);
        Assert.True(service.ApplyCommand(new ToggleAccessoryCommand(Guid.NewGuid(), DateTimeOffset.UtcNow, null, projectId, "core.m0.acc.backpack", true)).IsSuccess);
        Assert.True(service.ApplyCommand(new ToggleAccessoryCommand(Guid.NewGuid(), DateTimeOffset.UtcNow, null, projectId, "core.m0.acc.helmet", true)).IsSuccess);

        var active = service.CurrentState.CurrentProject!.ProofCharacter.ActiveAccessoryIds;
        Assert.Equal(["core.m0.acc.backpack", "core.m0.acc.helmet"], active);
        Assert.DoesNotContain("core.m0.acc.cap", active);
    }
}
