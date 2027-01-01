using RpgForge.Application.Abstractions;
using RpgForge.Application.Commands;
using RpgForge.Application.Services;
using RpgForge.Domain.Characters;
using RpgForge.Domain.Common;
using RpgForge.Domain.Projects;
using Xunit;

namespace RpgForge.Application.Tests;

public sealed class CharacterEditorServiceTests
{
    private sealed class FakeClock : IClock { public DateTimeOffset UtcNow { get; set; } = new(2027, 1, 1, 12, 0, 0, TimeSpan.Zero); }
    private sealed class FakeIds : IIdGenerator { private int _i = 1; public Guid NewId() => Guid.Parse($"20000000-0000-0000-0000-{_i++:D12}"); }

    private sealed class MemoryProjRepo : IProjectRepository
    {
        public Dictionary<string, ProjectDocument> Saved { get; } = new(StringComparer.OrdinalIgnoreCase);
        public Result NextSaveResult { get; set; } = Result.Success();
        public Task<Result> CreateAsync(ProjectDocument d, string dir, CancellationToken ct = default) { Saved[dir] = d; return Task.FromResult(Result.Success()); }
        public Task<Result<OpenProjectResult>> LoadAsync(string dir, CancellationToken ct = default) => Task.FromResult(Result<OpenProjectResult>.Success(new OpenProjectResult(Saved[dir], [])));
        public Task<Result> SaveAsync(ProjectDocument d, string dir, CancellationToken ct = default) { if (!NextSaveResult.IsSuccess) return Task.FromResult(NextSaveResult); Saved[dir] = d; return Task.FromResult(Result.Success()); }
    }

    private sealed class MemoryCharRepo : ICharacterRepository
    {
        public Dictionary<Guid, CharacterDocument> Saved { get; } = [];
        public Result NextSaveResult { get; set; } = Result.Success();
        public Task<Result<CharacterListResult>> ListAsync(string dir, CancellationToken ct = default) => Task.FromResult(Result<CharacterListResult>.Success(new CharacterListResult(Saved.Values.ToArray(), [])));
        public Task<Result<CharacterDocument>> LoadAsync(string dir, Guid id, CancellationToken ct = default) => Task.FromResult(Result<CharacterDocument>.Success(Saved[id]));
        public Task<Result> SaveAsync(string dir, CharacterDocument d, CancellationToken ct = default) { if (!NextSaveResult.IsSuccess) return Task.FromResult(NextSaveResult); Saved[d.Id] = d; return Task.FromResult(Result.Success()); }
        public Task<Result> DeleteAsync(string dir, Guid id, CancellationToken ct = default) { Saved.Remove(id); return Task.FromResult(Result.Success()); }
    }

    private sealed class StubRecents : IRecentProjectsStore
    {
        public Task<LoadRecentProjectsResult> GetAllAsync(CancellationToken ct = default) => Task.FromResult(new LoadRecentProjectsResult([]));
        public Task<Result> AddOrTouchAsync(RecentProjectEntry e, CancellationToken ct = default) => Task.FromResult(Result.Success());
        public Task<Result> RemoveAsync(string dir, CancellationToken ct = default) => Task.FromResult(Result.Success());
    }

    [Fact]
    public async Task UndoToSavedSnapshotClearsIsDirty_AndVisualProfileStaysOutsideUndoButRevertsOnDiscard()
    {
        var clock = new FakeClock();
        var ids = new FakeIds();
        var projRepo = new MemoryProjRepo();
        var charRepo = new MemoryCharRepo();
        var ws = new ProjectWorkspaceService(projRepo, new StubRecents(), clock, ids);
        var created = await ws.CreateProjectAsync("EditorTest", Path.GetTempPath());
        var project = created.Value!.Document;

        var character = CharacterDocument.Create(Guid.NewGuid(), clock.UtcNow, clock.UtcNow, CharacterPose.Idle, CharacterAppearance.Default, CharacterSheet.Create("Kael", CharacterRole.Pc).Value!).Value!;
        await charRepo.SaveAsync(ws.CurrentState.ProjectDirectory!, character);

        var editor = new CharacterEditorService(ws, projRepo, charRepo, new ProjectLifecycleTests.TestAssetCatalog(), clock);
        editor.OpenCharacter(character, project);

        Assert.False(editor.CurrentState.IsDirty);

        editor.ApplyCommand(new SetCharacterPoseCommand(Guid.NewGuid(), clock.UtcNow, null, project.Id, character.Id, CharacterPose.Combat));
        Assert.True(editor.CurrentState.IsDirty);
        Assert.True(editor.Undo());
        Assert.False(editor.CurrentState.IsDirty);

        // VisualProfile is excluded from Undo/Redo, included in IsDirty and reverted on DiscardUnsavedChanges.
        editor.ApplyCommand(new SetVisualProfileCommand(Guid.NewGuid(), clock.UtcNow, null, project.Id, VisualProfile.PsxClassic));
        Assert.True(editor.CurrentState.IsDirty);
        Assert.False(editor.Undo());

        editor.DiscardUnsavedChanges();
        Assert.False(editor.CurrentState.IsDirty);
        Assert.Equal(VisualProfile.Clean, editor.CurrentState.CurrentVisualProfile);
    }

    [Fact]
    public async Task PartialSaveFailure_UpdatesCharacterSnapshotIndependentlyAndKeepsProfileDirty()
    {
        var clock = new FakeClock();
        var ids = new FakeIds();
        var projRepo = new MemoryProjRepo();
        var charRepo = new MemoryCharRepo();
        var ws = new ProjectWorkspaceService(projRepo, new StubRecents(), clock, ids);
        var created = await ws.CreateProjectAsync("PartialFail", Path.GetTempPath());
        var project = created.Value!.Document;

        var character = CharacterDocument.Create(Guid.NewGuid(), clock.UtcNow, clock.UtcNow, CharacterPose.Idle, CharacterAppearance.Default, CharacterSheet.Create("Mira", CharacterRole.Npc).Value!).Value!;
        await charRepo.SaveAsync(ws.CurrentState.ProjectDirectory!, character);

        var editor = new CharacterEditorService(ws, projRepo, charRepo, new ProjectLifecycleTests.TestAssetCatalog(), clock);
        editor.OpenCharacter(character, project);

        editor.ApplyCommand(new SetCharacterPoseCommand(Guid.NewGuid(), clock.UtcNow, null, project.Id, character.Id, CharacterPose.Seated));
        editor.ApplyCommand(new SetVisualProfileCommand(Guid.NewGuid(), clock.UtcNow, null, project.Id, VisualProfile.PsxSoft));

        projRepo.NextSaveResult = Result.Failure(ErrorCode.SaveFailedPermission);
        var saveRes = await editor.SaveAsync();

        Assert.False(saveRes.IsSuccess);
        Assert.Equal(ErrorCode.SaveFailedPermission, saveRes.Error?.Code);
        Assert.True(editor.CurrentState.IsDirty);
        Assert.Equal(CharacterPose.Seated, charRepo.Saved[character.Id].PreferredPose);
        Assert.Equal(VisualProfile.Clean, projRepo.Saved[ws.CurrentState.ProjectDirectory!].VisualProfile);
    }

    [Fact]
    public async Task OpenCharacter_WithMissingAsset_MarksDirtyWithoutOverwritingDisk()
    {
        var clock = new FakeClock();
        var projRepo = new MemoryProjRepo();
        var charRepo = new MemoryCharRepo();
        var ws = new ProjectWorkspaceService(projRepo, new StubRecents(), clock, new FakeIds());
        var created = await ws.CreateProjectAsync("FallbackTest", Path.GetTempPath());
        var project = created.Value!.Document;

        var broken = CharacterDocument.Create(
            Guid.NewGuid(), clock.UtcNow, clock.UtcNow, CharacterPose.Idle,
            CharacterAppearance.Default.WithGarment(ModularSlot.Upper, "missing.upper"),
            CharacterSheet.Create("Lyra", CharacterRole.Pc).Value!).Value!;
        await charRepo.SaveAsync(ws.CurrentState.ProjectDirectory!, broken);

        var editor = new CharacterEditorService(ws, projRepo, charRepo, new ProjectLifecycleTests.TestAssetCatalog(), clock);
        editor.OpenCharacter(broken, project);

        Assert.True(editor.CurrentState.IsDirty);
        Assert.Contains(editor.CurrentState.ActiveWarnings, w => w.Code == WarningCode.MissingAssetFallbackApplied);
        Assert.Equal(CharacterAppearance.DefaultUpperPartId, editor.CurrentState.CurrentCharacter!.Appearance.UpperPartId);
        // Disk version remains untouched until explicit SaveAsync.
        Assert.Equal("missing.upper", charRepo.Saved[broken.Id].Appearance.UpperPartId);
    }

    [Fact]
    public async Task ToggleAccessory_HairAndHeadwearCoexistAndSameSlotReplaces()
    {
        var clock = new FakeClock();
        var projRepo = new MemoryProjRepo();
        var charRepo = new MemoryCharRepo();
        var ws = new ProjectWorkspaceService(projRepo, new StubRecents(), clock, new FakeIds());
        var created = await ws.CreateProjectAsync("AccTest", Path.GetTempPath());
        var project = created.Value!.Document;
        var character = CharacterDocument.Create(Guid.NewGuid(), clock.UtcNow, clock.UtcNow, CharacterPose.Idle, CharacterAppearance.Default, CharacterSheet.Create("Zoe", CharacterRole.Pc).Value!).Value!;

        var editor = new CharacterEditorService(ws, projRepo, charRepo, new ProjectLifecycleTests.TestAssetCatalog(), clock);
        editor.OpenCharacter(character, project);

        editor.ApplyCommand(new ToggleAccessoryCommand(Guid.NewGuid(), clock.UtcNow, null, project.Id, character.Id, "core.m1.hair.short", true));
        editor.ApplyCommand(new ToggleAccessoryCommand(Guid.NewGuid(), clock.UtcNow, null, project.Id, character.Id, "core.m1.headwear.helmet_medieval", true));
        Assert.Equal(["core.m1.hair.short", "core.m1.headwear.helmet_medieval"], editor.CurrentState.CurrentCharacter!.Appearance.ActiveAccessoryIds);

        editor.ApplyCommand(new ToggleAccessoryCommand(Guid.NewGuid(), clock.UtcNow, null, project.Id, character.Id, "core.m0.acc.cap", true));
        Assert.Equal(["core.m0.acc.cap", "core.m1.hair.short"], editor.CurrentState.CurrentCharacter.Appearance.ActiveAccessoryIds);
    }
}
