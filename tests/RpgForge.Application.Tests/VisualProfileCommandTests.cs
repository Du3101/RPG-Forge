using System.Text.Json;
using RpgForge.Application.Abstractions;
using RpgForge.Application.Commands;
using RpgForge.Application.Services;
using RpgForge.Domain.Characters;
using RpgForge.Domain.Common;
using RpgForge.Domain.Projects;
using Xunit;

namespace RpgForge.Application.Tests;

public sealed class VisualProfileCommandTests
{
    private sealed class FakeClock : IClock { public DateTimeOffset UtcNow { get; set; } = DateTimeOffset.UtcNow; }
    private sealed class FakeIds : IIdGenerator { private int _i = 1; public Guid NewId() => Guid.Parse($"00000000-0000-0000-0000-{_i++:D12}"); }
    private sealed class StubProjRepo : IProjectRepository
    {
        public Task<Result> CreateAsync(ProjectDocument d, string p, CancellationToken ct = default) => Task.FromResult(Result.Success());
        public Task<Result<OpenProjectResult>> LoadAsync(string p, CancellationToken ct = default) => throw new NotSupportedException();
        public Task<Result> SaveAsync(ProjectDocument d, string p, CancellationToken ct = default) => Task.FromResult(Result.Success());
    }
    private sealed class StubCharRepo : ICharacterRepository
    {
        public Task<Result<CharacterListResult>> ListAsync(string p, CancellationToken ct = default) => Task.FromResult(Result<CharacterListResult>.Success(new CharacterListResult([], [])));
        public Task<Result<CharacterDocument>> LoadAsync(string p, Guid id, CancellationToken ct = default) => throw new NotSupportedException();
        public Task<Result> SaveAsync(string p, CharacterDocument d, CancellationToken ct = default) => Task.FromResult(Result.Success());
        public Task<Result> DeleteAsync(string p, Guid id, CancellationToken ct = default) => Task.FromResult(Result.Success());
    }
    private sealed class StubRecents : IRecentProjectsStore
    {
        public Task<LoadRecentProjectsResult> GetAllAsync(CancellationToken ct = default) => Task.FromResult(new LoadRecentProjectsResult([]));
        public Task<Result> AddOrTouchAsync(RecentProjectEntry e, CancellationToken ct = default) => Task.FromResult(Result.Success());
        public Task<Result> RemoveAsync(string p, CancellationToken ct = default) => Task.FromResult(Result.Success());
    }

    [Fact]
    public async Task SetVisualProfileCommand_TransitionsBetweenAllProfilesAndSerializes()
    {
        var clock = new FakeClock();
        var ws = new ProjectWorkspaceService(new StubProjRepo(), new StubRecents(), clock, new FakeIds());
        await ws.CreateProjectAsync("Visual Test", Path.GetTempPath());
        var project = ws.CurrentState.CurrentProject!;
        var character = CharacterDocument.Create(Guid.NewGuid(), clock.UtcNow, clock.UtcNow, CharacterPose.Idle, CharacterAppearance.Default, CharacterSheet.Create("Iris", CharacterRole.Pc).Value!).Value!;

        var editor = new CharacterEditorService(ws, new StubProjRepo(), new StubCharRepo(), new ProjectLifecycleTests.TestAssetCatalog(), clock);
        editor.OpenCharacter(character, project);
        var events = 0;
        editor.StateChanged += (_, _) => events++;

        foreach (var profile in new[] { VisualProfile.PsxSoft, VisualProfile.PsxClassic, VisualProfile.Clean })
        {
            IAppCommand cmd = new SetVisualProfileCommand(Guid.NewGuid(), DateTimeOffset.UtcNow, null, project.Id, profile);
            var json = JsonSerializer.Serialize(cmd);
            Assert.Contains("\"set_visual_profile\"", json);
            Assert.Equal(cmd, JsonSerializer.Deserialize<IAppCommand>(json));

            var result = editor.ApplyCommand(cmd);
            Assert.True(result.IsSuccess);
            Assert.Equal(profile, editor.CurrentState.CurrentVisualProfile);
        }

        Assert.Equal(3, events);
    }
}
