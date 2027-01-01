using System.Text.Json;
using RpgForge.Application.Abstractions;
using RpgForge.Application.Commands;
using RpgForge.Application.Services;
using RpgForge.Domain.Common;
using RpgForge.Domain.Projects;
using Xunit;

namespace RpgForge.Application.Tests;

public sealed class VisualProfileCommandTests
{
    private sealed class FakeClock : IClock { public DateTimeOffset UtcNow { get; set; } = DateTimeOffset.UtcNow; }
    private sealed class FakeIds : IIdGenerator { private int _i = 1; public Guid NewId() => Guid.Parse($"00000000-0000-0000-0000-{_i++:D12}"); }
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

    [Fact]
    public async Task SetVisualProfileCommand_TransitionsBetweenAllProfilesAndSerializes()
    {
        var service = new ProjectWorkspaceService(
            new StubRepo(),
            new StubRecents(),
            new ProjectLifecycleTests.TestAssetCatalog(),
            new FakeClock(),
            new FakeIds());

        await service.CreateProjectAsync("Visual Test", Path.GetTempPath());
        var projectId = service.CurrentState.CurrentProject!.Id;
        var events = 0;
        service.StateChanged += (_, _) => events++;

        foreach (var profile in new[] { VisualProfile.PsxSoft, VisualProfile.PsxClassic, VisualProfile.Clean })
        {
            IAppCommand cmd = new SetVisualProfileCommand(Guid.NewGuid(), DateTimeOffset.UtcNow, null, projectId, profile);
            var json = JsonSerializer.Serialize(cmd);
            Assert.Contains("\"set_visual_profile\"", json);
            var deserialized = JsonSerializer.Deserialize<IAppCommand>(json);
            Assert.Equal(cmd, deserialized);

            var result = service.ApplyCommand(cmd);
            Assert.True(result.IsSuccess);
            Assert.Equal(profile, service.CurrentState.CurrentProject.VisualProfile);
            Assert.True(service.CurrentState.IsDirty);
        }

        Assert.Equal(3, events);
    }
}
