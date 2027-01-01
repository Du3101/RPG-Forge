using RpgForge.Application.Abstractions;
using RpgForge.Application.Commands;
using RpgForge.Application.Services;
using RpgForge.Domain.Characters;
using RpgForge.Domain.Common;
using RpgForge.Domain.Projects;
using Xunit;

namespace RpgForge.Application.Tests;

public sealed class ProjectSaveAndRecoveryTests
{
    private sealed class FakeClock : IClock
    {
        public DateTimeOffset UtcNow { get; set; } = new(2026, 12, 31, 18, 0, 0, TimeSpan.Zero);
    }

    private sealed class FakeIds : IIdGenerator
    {
        private int _i = 1;
        public Guid NewId() => Guid.Parse($"00000000-0000-0000-0000-{_i++:D12}");
    }

    private sealed class MemoryRepo : IProjectRepository
    {
        public Dictionary<string, ProjectDocument> Saved { get; } = new(StringComparer.OrdinalIgnoreCase);
        public Result NextSaveResult { get; set; } = Result.Success();
        public TaskCompletionSource<bool>? SaveGate { get; set; }

        public Task<Result> CreateAsync(ProjectDocument doc, string dir, CancellationToken ct = default)
        {
            Saved[dir] = doc;
            return Task.FromResult(Result.Success());
        }

        public Task<Result<OpenProjectResult>> LoadAsync(string dir, CancellationToken ct = default) =>
            Saved.TryGetValue(dir, out var doc)
                ? Task.FromResult(Result<OpenProjectResult>.Success(new OpenProjectResult(doc, [])))
                : Task.FromResult(Result<OpenProjectResult>.Failure(ErrorCode.ProjectNotFound));

        public async Task<Result> SaveAsync(ProjectDocument doc, string dir, CancellationToken ct = default)
        {
            if (SaveGate is not null)
            {
                await SaveGate.Task;
            }

            if (!NextSaveResult.IsSuccess)
            {
                return NextSaveResult;
            }

            Saved[dir] = doc;
            return Result.Success();
        }
    }

    private sealed class MemoryRecents : IRecentProjectsStore
    {
        public Task<LoadRecentProjectsResult> GetAllAsync(CancellationToken ct = default) => Task.FromResult(new LoadRecentProjectsResult([]));
        public Task<Result> AddOrTouchAsync(RecentProjectEntry e, CancellationToken ct = default) => Task.FromResult(Result.Success());
        public Task<Result> RemoveAsync(string p, CancellationToken ct = default) => Task.FromResult(Result.Success());
    }

    [Fact]
    public async Task SaveAndReopen_RestoresExactConfiguration()
    {
        var repo = new MemoryRepo();
        var clock = new FakeClock();
        var service = new ProjectWorkspaceService(repo, new MemoryRecents(), new ProjectLifecycleTests.TestAssetCatalog(), clock, new FakeIds());

        var created = await service.CreateProjectAsync("RoundTrip", Path.GetTempPath());
        var dir = service.CurrentState.ProjectDirectory!;
        var id = created.Value!.Document.Id;

        service.ApplyCommand(new SelectSilhouetteCommand(Guid.NewGuid(), clock.UtcNow, null, id, BodySilhouetteId.BodyB));
        service.ApplyCommand(new EquipGarmentCommand(Guid.NewGuid(), clock.UtcNow, null, id, ModularSlot.Upper, "core.m0.upper.tactical"));
        service.ApplyCommand(new EquipGarmentCommand(Guid.NewGuid(), clock.UtcNow, null, id, ModularSlot.Lower, "core.m0.lower.jeans"));
        service.ApplyCommand(new ToggleAccessoryCommand(Guid.NewGuid(), clock.UtcNow, null, id, "core.m0.acc.cap", true));
        service.ApplyCommand(new ToggleAccessoryCommand(Guid.NewGuid(), clock.UtcNow, null, id, "core.m0.acc.backpack", true));
        service.ApplyCommand(new SetVisualProfileCommand(Guid.NewGuid(), clock.UtcNow, null, id, VisualProfile.PsxSoft));

        Assert.True(service.CurrentState.IsDirty);
        clock.UtcNow = clock.UtcNow.AddMinutes(5);

        var save = await service.SaveProjectAsync();
        Assert.True(save.IsSuccess);
        Assert.False(service.CurrentState.IsDirty);
        Assert.Equal(WorkspaceMode.Clean, service.CurrentState.Mode);

        service.CloseProject();
        var reopened = await service.OpenProjectAsync(dir);
        Assert.True(reopened.IsSuccess);

        var doc = reopened.Value!.Document;
        Assert.Equal(VisualProfile.PsxSoft, doc.VisualProfile);
        Assert.Equal(BodySilhouetteId.BodyB, doc.ProofCharacter.SilhouetteId);
        Assert.Equal("core.m0.upper.tactical", doc.ProofCharacter.UpperPartId);
        Assert.Equal("core.m0.lower.jeans", doc.ProofCharacter.LowerPartId);
        Assert.Equal(["core.m0.acc.backpack", "core.m0.acc.cap"], doc.ProofCharacter.ActiveAccessoryIds);
    }

    [Fact]
    public async Task SaveFailure_PreservesDirtyAndPreviousSavedDocument()
    {
        var repo = new MemoryRepo();
        var clock = new FakeClock();
        var service = new ProjectWorkspaceService(repo, new MemoryRecents(), new ProjectLifecycleTests.TestAssetCatalog(), clock, new FakeIds());

        var created = await service.CreateProjectAsync("ReadOnlyTest", Path.GetTempPath());
        var dir = service.CurrentState.ProjectDirectory!;
        var originalSaved = repo.Saved[dir];

        service.ApplyCommand(new SetVisualProfileCommand(Guid.NewGuid(), clock.UtcNow, null, created.Value!.Document.Id, VisualProfile.PsxClassic));
        repo.NextSaveResult = Result.Failure(ErrorCode.SaveFailedPermission);

        var save = await service.SaveProjectAsync();
        Assert.False(save.IsSuccess);
        Assert.Equal(ErrorCode.SaveFailedPermission, save.Error?.Code);
        Assert.Equal(WorkspaceMode.SaveError, service.CurrentState.Mode);
        Assert.True(service.CurrentState.IsDirty);
        Assert.Equal(originalSaved.VisualProfile, repo.Saved[dir].VisualProfile);

        service.DiscardUnsavedChanges();
        Assert.False(service.CurrentState.IsDirty);
        Assert.Equal(VisualProfile.Clean, service.CurrentState.CurrentProject!.VisualProfile);
    }

    [Fact]
    public async Task SaveProjectAsync_WhileSaving_BlocksDuplicateSave()
    {
        var repo = new MemoryRepo { SaveGate = new TaskCompletionSource<bool>() };
        var service = new ProjectWorkspaceService(repo, new MemoryRecents(), new ProjectLifecycleTests.TestAssetCatalog(), new FakeClock(), new FakeIds());

        await service.CreateProjectAsync("DoubleSave", Path.GetTempPath());
        var first = service.SaveProjectAsync();
        Assert.Equal(WorkspaceMode.Saving, service.CurrentState.Mode);

        var second = await service.SaveProjectAsync();
        Assert.False(second.IsSuccess);

        repo.SaveGate.SetResult(true);
        Assert.True((await first).IsSuccess);
    }
}
