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
    private sealed class FakeClock : IClock { public DateTimeOffset UtcNow { get; set; } = new(2027, 1, 1, 18, 0, 0, TimeSpan.Zero); }
    private sealed class FakeIds : IIdGenerator { private int _i = 1; public Guid NewId() => Guid.Parse($"00000000-0000-0000-0000-{_i++:D12}"); }

    private sealed class MemoryProjRepo : IProjectRepository
    {
        public Dictionary<string, ProjectDocument> Saved { get; } = new(StringComparer.OrdinalIgnoreCase);
        public Result NextSaveResult { get; set; } = Result.Success();
        public Task<Result> CreateAsync(ProjectDocument doc, string dir, CancellationToken ct = default) { Saved[dir] = doc; return Task.FromResult(Result.Success()); }
        public Task<Result<OpenProjectResult>> LoadAsync(string dir, CancellationToken ct = default) =>
            Saved.TryGetValue(dir, out var doc)
                ? Task.FromResult(Result<OpenProjectResult>.Success(new OpenProjectResult(doc, [])))
                : Task.FromResult(Result<OpenProjectResult>.Failure(ErrorCode.ProjectNotFound));
        public Task<Result> SaveAsync(ProjectDocument doc, string dir, CancellationToken ct = default) { if (!NextSaveResult.IsSuccess) return Task.FromResult(NextSaveResult); Saved[dir] = doc; return Task.FromResult(Result.Success()); }
    }

    private sealed class MemoryCharRepo : ICharacterRepository
    {
        public Dictionary<Guid, CharacterDocument> Saved { get; } = [];
        public Result NextSaveResult { get; set; } = Result.Success();
        public TaskCompletionSource<bool>? SaveGate { get; set; }
        public Task<Result<CharacterListResult>> ListAsync(string dir, CancellationToken ct = default) => Task.FromResult(Result<CharacterListResult>.Success(new CharacterListResult(Saved.Values.ToArray(), [])));
        public Task<Result<CharacterDocument>> LoadAsync(string dir, Guid id, CancellationToken ct = default) => Task.FromResult(Result<CharacterDocument>.Success(Saved[id]));
        public async Task<Result> SaveAsync(string dir, CharacterDocument doc, CancellationToken ct = default)
        {
            if (SaveGate is not null) await SaveGate.Task;
            if (!NextSaveResult.IsSuccess) return NextSaveResult;
            Saved[doc.Id] = doc;
            return Result.Success();
        }
        public Task<Result> DeleteAsync(string dir, Guid id, CancellationToken ct = default) { Saved.Remove(id); return Task.FromResult(Result.Success()); }
    }

    private sealed class MemoryRecents : IRecentProjectsStore
    {
        public Task<LoadRecentProjectsResult> GetAllAsync(CancellationToken ct = default) => Task.FromResult(new LoadRecentProjectsResult([]));
        public Task<Result> AddOrTouchAsync(RecentProjectEntry e, CancellationToken ct = default) => Task.FromResult(Result.Success());
        public Task<Result> RemoveAsync(string p, CancellationToken ct = default) => Task.FromResult(Result.Success());
    }

    [Fact]
    public async Task SaveAndReopen_RestoresExactCharacterAndVisualProfile()
    {
        var projRepo = new MemoryProjRepo();
        var charRepo = new MemoryCharRepo();
        var clock = new FakeClock();
        var ids = new FakeIds();
        var ws = new ProjectWorkspaceService(projRepo, new MemoryRecents(), clock, ids);

        var created = await ws.CreateProjectAsync("RoundTripM1", Path.GetTempPath());
        var dir = ws.CurrentState.ProjectDirectory!;
        var project = created.Value!.Document;
        var character = CharacterDocument.Create(Guid.NewGuid(), clock.UtcNow, clock.UtcNow, CharacterPose.Idle, CharacterAppearance.Default, CharacterSheet.Create("Dante", CharacterRole.Pc).Value!).Value!;
        await charRepo.SaveAsync(dir, character);

        var editor = new CharacterEditorService(ws, projRepo, charRepo, new ProjectLifecycleTests.TestAssetCatalog(), clock);
        editor.OpenCharacter(character, project);

        editor.ApplyCommand(new SelectSilhouetteCommand(Guid.NewGuid(), clock.UtcNow, null, project.Id, character.Id, BodySilhouetteId.BodyB));
        editor.ApplyCommand(new SetHeightScaleCommand(Guid.NewGuid(), clock.UtcNow, null, project.Id, character.Id, 1.08f));
        editor.ApplyCommand(new EquipGarmentCommand(Guid.NewGuid(), clock.UtcNow, null, project.Id, character.Id, ModularSlot.Hands, "core.m1.hands.leather_gloves"));
        editor.ApplyCommand(new AddFreeFieldCommand(Guid.NewGuid(), clock.UtcNow, null, project.Id, character.Id, Guid.NewGuid(), "PV", "30/30"));
        editor.ApplyCommand(new SetVisualProfileCommand(Guid.NewGuid(), clock.UtcNow, null, project.Id, VisualProfile.PsxSoft));

        Assert.True(editor.CurrentState.IsDirty);
        Assert.True((await editor.SaveAsync()).IsSuccess);
        Assert.False(editor.CurrentState.IsDirty);

        Assert.Equal(VisualProfile.PsxSoft, projRepo.Saved[dir].VisualProfile);
        Assert.Equal(BodySilhouetteId.BodyB, charRepo.Saved[character.Id].Appearance.SilhouetteId);
        Assert.Equal(1.08f, charRepo.Saved[character.Id].Appearance.HeightScale);
        Assert.Single(charRepo.Saved[character.Id].Sheet.FreeFields);
    }

    [Fact]
    public async Task SaveAsync_WhileSaving_BlocksDuplicateSave()
    {
        var projRepo = new MemoryProjRepo();
        var charRepo = new MemoryCharRepo { SaveGate = new TaskCompletionSource<bool>() };
        var clock = new FakeClock();
        var ws = new ProjectWorkspaceService(projRepo, new MemoryRecents(), clock, new FakeIds());
        var created = await ws.CreateProjectAsync("DoubleSaveM1", Path.GetTempPath());
        var character = CharacterDocument.Create(Guid.NewGuid(), clock.UtcNow, clock.UtcNow, CharacterPose.Idle, CharacterAppearance.Default, CharacterSheet.Create("Eva", CharacterRole.Pc).Value!).Value!;

        var editor = new CharacterEditorService(ws, projRepo, charRepo, new ProjectLifecycleTests.TestAssetCatalog(), clock);
        editor.OpenCharacter(character, created.Value!.Document);
        editor.ApplyCommand(new SetCharacterPoseCommand(Guid.NewGuid(), clock.UtcNow, null, created.Value.Document.Id, character.Id, CharacterPose.Walk));

        var first = editor.SaveAsync();
        Assert.True(editor.CurrentState.IsSaving);
        Assert.False((await editor.SaveAsync()).IsSuccess);

        charRepo.SaveGate.SetResult(true);
        Assert.True((await first).IsSuccess);
    }
}
