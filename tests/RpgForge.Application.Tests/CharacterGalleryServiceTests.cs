using RpgForge.Application.Abstractions;
using RpgForge.Application.Services;
using RpgForge.Domain.Characters;
using RpgForge.Domain.Common;
using RpgForge.Domain.Projects;
using Xunit;

namespace RpgForge.Application.Tests;

public sealed class CharacterGalleryServiceTests
{
    private sealed class FakeClock : IClock
    {
        public DateTimeOffset UtcNow { get; set; } = new(2027, 1, 1, 12, 0, 0, TimeSpan.Zero);
    }

    private sealed class FakeIds : IIdGenerator
    {
        private int _i = 1;
        public Guid NewId() => Guid.Parse($"10000000-0000-0000-0000-{_i++:D12}");
    }

    private sealed class MemoryCharRepo : ICharacterRepository
    {
        public Dictionary<Guid, CharacterDocument> Items { get; } = [];
        public Task<Result<CharacterListResult>> ListAsync(string dir, CancellationToken ct = default) =>
            Task.FromResult(Result<CharacterListResult>.Success(new CharacterListResult(Items.Values.ToArray(), [])));
        public Task<Result<CharacterDocument>> LoadAsync(string dir, Guid id, CancellationToken ct = default) =>
            Items.TryGetValue(id, out var d)
                ? Task.FromResult(Result<CharacterDocument>.Success(d))
                : Task.FromResult(Result<CharacterDocument>.Failure(ErrorCode.CharacterNotFound));
        public Task<Result> SaveAsync(string dir, CharacterDocument doc, CancellationToken ct = default)
        {
            Items[doc.Id] = doc;
            return Task.FromResult(Result.Success());
        }
        public Task<Result> DeleteAsync(string dir, Guid id, CancellationToken ct = default)
        {
            Items.Remove(id);
            return Task.FromResult(Result.Success());
        }
    }

    private sealed class StubProjRepo : IProjectRepository
    {
        public Dictionary<string, ProjectDocument> Stored { get; } = new(StringComparer.OrdinalIgnoreCase);
        public OpenProjectResult? NextLoadOverride { get; set; }

        public Task<Result> CreateAsync(ProjectDocument doc, string dir, CancellationToken ct = default)
        {
            Stored[dir] = doc;
            return Task.FromResult(Result.Success());
        }

        public Task<Result<OpenProjectResult>> LoadAsync(string dir, CancellationToken ct = default)
        {
            if (NextLoadOverride is not null)
            {
                return Task.FromResult(Result<OpenProjectResult>.Success(NextLoadOverride));
            }

            return Stored.TryGetValue(dir, out var doc)
                ? Task.FromResult(Result<OpenProjectResult>.Success(new OpenProjectResult(doc, [])))
                : Task.FromResult(Result<OpenProjectResult>.Failure(ErrorCode.ProjectNotFound));
        }

        public Task<Result> SaveAsync(ProjectDocument doc, string dir, CancellationToken ct = default)
        {
            Stored[dir] = doc;
            return Task.FromResult(Result.Success());
        }
    }

    private sealed class StubRecents : IRecentProjectsStore
    {
        public Task<LoadRecentProjectsResult> GetAllAsync(CancellationToken ct = default) => Task.FromResult(new LoadRecentProjectsResult([]));
        public Task<Result> AddOrTouchAsync(RecentProjectEntry entry, CancellationToken ct = default) => Task.FromResult(Result.Success());
        public Task<Result> RemoveAsync(string dir, CancellationToken ct = default) => Task.FromResult(Result.Success());
    }

    [Fact]
    public async Task CreateDuplicateFilterDelete_FollowsDeterministicNamesAndOrdering()
    {
        var clock = new FakeClock();
        var ids = new FakeIds();
        var ws = new ProjectWorkspaceService(new StubProjRepo(), new StubRecents(), clock, ids);
        await ws.CreateProjectAsync("Galeria", Path.GetTempPath());

        var charRepo = new MemoryCharRepo();
        var gallery = new CharacterGalleryService(ws, charRepo, clock, ids);
        await gallery.RefreshAsync();

        var first = (await gallery.CreateAsync("Novo Personagem")).Value!;
        clock.UtcNow = clock.UtcNow.AddMinutes(1);
        var second = (await gallery.CreateAsync("Novo Personagem")).Value!;
        Assert.Equal("Novo Personagem", first.Sheet.Name);
        Assert.Equal("Novo Personagem 2", second.Sheet.Name);

        clock.UtcNow = clock.UtcNow.AddMinutes(1);
        var copy1 = (await gallery.DuplicateAsync(first.Id, "Cópia")).Value!;
        clock.UtcNow = clock.UtcNow.AddMinutes(1);
        var copy2 = (await gallery.DuplicateAsync(copy1.Id, "Cópia")).Value!;
        Assert.Equal("Novo Personagem (Cópia)", copy1.Sheet.Name);
        Assert.Equal("Novo Personagem (Cópia 2)", copy2.Sheet.Name);

        Assert.Equal(copy2.Id, gallery.CurrentSummaries[0].Id);
        Assert.Single(gallery.Filter("Cópia 2"));
        Assert.Equal(4, gallery.Filter(null, CharacterRole.Pc).Count);
        Assert.Empty(gallery.Filter(null, CharacterRole.Enemy));

        var del = await gallery.DeleteAsync(copy2.Id);
        Assert.True(del.IsSuccess);
        Assert.Equal(3, gallery.CurrentSummaries.Count);
    }

    [Fact]
    public async Task ReadOnlyMigratedProject_ShowsCharacterInMemoryAndRejectsWrites()
    {
        var clock = new FakeClock();
        var ids = new FakeIds();
        var projRepo = new StubProjRepo();
        var project = ProjectDocument.Create(Guid.NewGuid(), ProjectName.Create("RO").Value!, clock.UtcNow, clock.UtcNow, VisualProfile.Clean).Value!;
        var migrated = CharacterDocument.Create(
            Guid.NewGuid(),
            clock.UtcNow,
            clock.UtcNow,
            CharacterPose.Idle,
            CharacterAppearance.Default,
            CharacterSheet.Create("Personagem Migrado (M0)", CharacterRole.Pc).Value!).Value!;

        projRepo.NextLoadOverride = new OpenProjectResult(
            project,
            [new AppWarning(WarningCode.ProjectMigratedReadOnly)],
            migrated);

        var ws = new ProjectWorkspaceService(projRepo, new StubRecents(), clock, ids);
        await ws.OpenProjectAsync(Path.GetTempPath());

        var gallery = new CharacterGalleryService(ws, new MemoryCharRepo(), clock, ids);
        var listed = await gallery.RefreshAsync();

        Assert.True(listed.IsSuccess);
        Assert.Single(listed.Value!);
        Assert.Equal("Personagem Migrado (M0)", listed.Value![0].Name);

        Assert.Equal(ErrorCode.SaveFailedPermission, (await gallery.CreateAsync("Novo Personagem")).Error?.Code);
        Assert.Equal(ErrorCode.SaveFailedPermission, (await gallery.DuplicateAsync(migrated.Id, "Cópia")).Error?.Code);
        Assert.Equal(ErrorCode.SaveFailedPermission, (await gallery.DeleteAsync(migrated.Id)).Error?.Code);
    }

    [Fact]
    public void BuildSuffixedName_TruncatesBaseToRespect80Chars()
    {
        var longName = new string('X', 80);
        var result = CharacterGalleryService.BuildSuffixedName(longName, "Cópia", [], normalizePriorSuffix: true);
        Assert.Equal(80, result.Length);
        Assert.EndsWith(" (Cópia)", result);
    }
}
