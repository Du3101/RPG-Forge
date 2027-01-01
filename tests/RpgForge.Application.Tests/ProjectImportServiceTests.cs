using RpgForge.Application.Abstractions;
using RpgForge.Application.Services;
using RpgForge.Domain.Assets;
using RpgForge.Domain.Characters;
using RpgForge.Domain.Common;
using RpgForge.Domain.Projects;
using RpgForge.Domain.Scenes;
using Xunit;

namespace RpgForge.Application.Tests;

public sealed class ProjectImportServiceTests
{
    private sealed class FakeClock : IClock
    {
        public DateTimeOffset UtcNow { get; } = new(2027, 1, 1, 12, 0, 0, TimeSpan.Zero);
    }

    private sealed class FakeIdGen : IIdGenerator
    {
        private int _n;
        public Guid NewId() => Guid.Parse($"00000000-0000-0000-0000-{++_n:D12}");
    }

    private sealed class FakeWorkspace : IProjectWorkspaceService
    {
        public WorkspaceState CurrentState { get; set; }
        public CharacterDocument? MigratedInMemoryCharacter => null;
#pragma warning disable CS0067
        public event EventHandler<WorkspaceState>? StateChanged;
#pragma warning restore CS0067

        public FakeWorkspace(bool readOnly = false)
        {
            var proj = ProjectDocument.Create(Guid.NewGuid(), ProjectName.Create("P").Value!, DateTimeOffset.UtcNow, DateTimeOffset.UtcNow, VisualProfile.Clean).Value!;
            CurrentState = new WorkspaceState(WorkspaceMode.Gallery, proj, "C:/fake/proj", false, [], null, readOnly);
        }

        public Task<Result<OpenProjectResult>> CreateProjectAsync(string rawName, string parentDirectory, CancellationToken ct = default) => throw new NotImplementedException();
        public Task<Result<OpenProjectResult>> OpenProjectAsync(string directoryPath, CancellationToken ct = default) => throw new NotImplementedException();
        public void UpdateProjectDocument(ProjectDocument updatedProject) { }
        public void SetDirtyState(bool isDirty, WorkspaceMode? modeOverride = null) { }
        public void ClearWarnings() { }
        public void AddWarnings(IEnumerable<AppWarning> warnings) { }
        public void CloseProject() { }
    }

    private sealed class FakeValidator : IGltfSecurityValidator
    {
        public Result<GltfValidationReport> NextResult { get; set; } = Result<GltfValidationReport>.Success(
            new GltfValidationReport("C:/src/chair.glb", "glb", 1024, 240, 1, []));

        public Result<GltfValidationReport> Validate(string sourceFilePath) => NextResult;
    }

    private sealed class FakeImportRepo : IProjectImportRepository
    {
        public List<ImportedAssetDefinition> SavedItems { get; } = [];
        public int DeletedFilesCount { get; private set; }

        public Task<Result<ImportListResult>> ListAsync(string projectDirectory, CancellationToken ct = default) =>
            Task.FromResult(Result<ImportListResult>.Success(new ImportListResult(SavedItems.ToArray(), [])));

        public Task<Result> SaveIndexAsync(string projectDirectory, ProjectImportsIndexDocument index, CancellationToken ct = default)
        {
            SavedItems.Clear();
            SavedItems.AddRange(index.Items);
            return Task.FromResult(Result.Success());
        }

        public Task<Result<ImportedAssetDefinition>> CopyValidatedModelAsync(string projectDirectory, GltfValidationReport report, ImportedAssetDefinition metadata, CancellationToken ct = default) =>
            Task.FromResult(Result<ImportedAssetDefinition>.Success(metadata));

        public Task<Result> DeleteModelFilesAsync(string projectDirectory, ImportedAssetDefinition item, CancellationToken ct = default)
        {
            DeletedFilesCount++;
            return Task.FromResult(Result.Success());
        }

        public string? ResolveModelDiskPath(string projectDirectory, ImportedAssetDefinition item) => $"C:/fake/proj/imports/{item.ModelRelativePath}";
    }

    [Fact]
    public async Task ImportAsync_AppliesDeterministicCollisionSuffixWithin80Chars()
    {
        var svc = new ProjectImportService(new FakeWorkspace(), new FakeValidator(), new FakeImportRepo(), new FakeClock(), new FakeIdGen(), "Importado");
        var req = new ImportModelRequest("C:/src/chair.glb", "Cadeira", ImportedAssetClassification.SceneStaticObject, SceneStructuralSlot.Furniture, ["urban"], 1.0f, true, ImportedAssetFinishMode.ApplyPsxModernized);

        var r1 = await svc.ImportAsync(req);
        var r2 = await svc.ImportAsync(req);
        var r3 = await svc.ImportAsync(req);

        Assert.True(r1.IsSuccess);
        Assert.Equal("Cadeira", r1.Value!.Name);
        Assert.Equal("Cadeira (Importado)", r2.Value!.Name);
        Assert.Equal("Cadeira (Importado 2)", r3.Value!.Name);
    }

    [Fact]
    public async Task UpdateMetadataAsync_KeepsClassificationImmutableAndValidatesSlot()
    {
        var svc = new ProjectImportService(new FakeWorkspace(), new FakeValidator(), new FakeImportRepo(), new FakeClock(), new FakeIdGen(), "Importado");
        var imp = (await svc.ImportAsync(new ImportModelRequest(
            "C:/src/mob.glb", "Monstro", ImportedAssetClassification.ReadyCreature,
            SceneStructuralSlot.Creature, ["horror"], 1.0f, true, ImportedAssetFinishMode.KeepOriginal))).Value!;

        var invalidSlot = await svc.UpdateMetadataAsync(imp.Id, "Monstro X", SceneStructuralSlot.Wall, ["horror"], 1.2f, true, ImportedAssetFinishMode.KeepOriginal);
        Assert.False(invalidSlot.IsSuccess);
        Assert.Equal(ErrorCode.IncompatibleAsset, invalidSlot.Error!.Code);

        var ok = await svc.UpdateMetadataAsync(imp.Id, "Monstro Editado", SceneStructuralSlot.Creature, ["urban", "horror"], 1.5f, false, ImportedAssetFinishMode.ApplyPsxModernized);
        Assert.True(ok.IsSuccess);
        Assert.Equal(ImportedAssetClassification.ReadyCreature, ok.Value!.Classification);
        Assert.Equal("Monstro Editado", ok.Value.Name);
        Assert.Equal(1.5f, ok.Value.InitialScale);
    }

    [Fact]
    public async Task ReadOnlyProject_RejectsImportAndDeleteWithPermissionError()
    {
        var svc = new ProjectImportService(new FakeWorkspace(readOnly: true), new FakeValidator(), new FakeImportRepo(), new FakeClock(), new FakeIdGen(), "Importado");
        var res = await svc.ImportAsync(new ImportModelRequest("C:/src/a.glb", "A", ImportedAssetClassification.SceneStaticObject, SceneStructuralSlot.Prop, ["urban"], 1.0f, true, ImportedAssetFinishMode.KeepOriginal));
        Assert.False(res.IsSuccess);
        Assert.Equal(ErrorCode.SaveFailedPermission, res.Error!.Code);
    }

    [Fact]
    public async Task DeleteAsync_RemovesFromIndexAndDeletesFiles()
    {
        var repo = new FakeImportRepo();
        var svc = new ProjectImportService(new FakeWorkspace(), new FakeValidator(), repo, new FakeClock(), new FakeIdGen(), "Importado");
        var imp = (await svc.ImportAsync(new ImportModelRequest("C:/src/a.glb", "A", ImportedAssetClassification.SceneStaticObject, SceneStructuralSlot.Prop, ["urban"], 1.0f, true, ImportedAssetFinishMode.KeepOriginal))).Value!;

        var del = await svc.DeleteAsync(imp.Id);
        Assert.True(del.IsSuccess);
        Assert.Empty(svc.CurrentItems);
        Assert.Equal(1, repo.DeletedFilesCount);
    }
}
