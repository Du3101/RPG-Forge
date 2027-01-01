using RpgForge.Application.Abstractions;
using RpgForge.Domain.Assets;
using RpgForge.Domain.Common;
using RpgForge.Domain.Scenes;
using RpgForge.Infrastructure.Persistence;
using Xunit;

namespace RpgForge.Infrastructure.Tests;

public sealed class JsonProjectImportRepositoryTests : IDisposable
{
    private readonly string _tempDir;
    private readonly string _sourceDir;
    private readonly string _projectDir;
    private readonly JsonProjectImportRepository _repo = new();

    public JsonProjectImportRepositoryTests()
    {
        _tempDir = Path.Combine(Path.GetTempPath(), $"rpgforge_imprepo_{Guid.NewGuid():N}");
        _sourceDir = Path.Combine(_tempDir, "src");
        _projectDir = Path.Combine(_tempDir, "proj");
        Directory.CreateDirectory(Path.Combine(_sourceDir, "textures"));
        Directory.CreateDirectory(_projectDir);
    }

    public void Dispose()
    {
        if (Directory.Exists(_tempDir))
        {
            Directory.Delete(_tempDir, recursive: true);
        }
    }

    [Fact]
    public async Task CopyValidatedModelAsync_CopiesSubfoldersAndSavesIndex()
    {
        var gltfPath = Path.Combine(_sourceDir, "prop.gltf");
        var texPath = Path.Combine(_sourceDir, "textures", "diff.png");
        await File.WriteAllTextAsync(gltfPath, "{}");
        await File.WriteAllBytesAsync(texPath, [1, 2, 3, 4]);

        var id = Guid.NewGuid();
        var meta = ImportedAssetDefinition.Create(
            id, "Crate", ImportedAssetClassification.SceneStaticObject,
            SceneStructuralSlot.Prop, ["urban"], $"models/{id:D}/prop.gltf",
            1.0f, true, ImportedAssetFinishMode.ApplyPsxModernized, 12, 1, 100, "gltf",
            DateTimeOffset.UtcNow).Value!;

        var report = new GltfValidationReport(gltfPath, "gltf", 100, 12, 1, ["textures/diff.png"]);
        var copyRes = await _repo.CopyValidatedModelAsync(_projectDir, report, meta);
        Assert.True(copyRes.IsSuccess, copyRes.Error?.ToString());

        var diskPath = _repo.ResolveModelDiskPath(_projectDir, copyRes.Value!)!;
        Assert.True(File.Exists(diskPath));
        Assert.True(File.Exists(Path.Combine(Path.GetDirectoryName(diskPath)!, "textures", "diff.png")));

        // Zero leftover .tmp-* directories
        var modelsDir = Path.Combine(_projectDir, "imports", "models");
        Assert.Empty(Directory.GetDirectories(modelsDir, ".tmp-*"));

        var saveIdx = await _repo.SaveIndexAsync(_projectDir, new ProjectImportsIndexDocument(1, [copyRes.Value!]));
        Assert.True(saveIdx.IsSuccess);

        var listed = await _repo.ListAsync(_projectDir);
        Assert.True(listed.IsSuccess);
        Assert.Single(listed.Value!.Items);

        var delRes = await _repo.DeleteModelFilesAsync(_projectDir, copyRes.Value!);
        Assert.True(delRes.IsSuccess);
        Assert.False(File.Exists(diskPath));
    }

    [Fact]
    public async Task CopyValidatedModelAsync_RollsBackTempDirOnFailure()
    {
        var gltfPath = Path.Combine(_sourceDir, "broken.gltf");
        await File.WriteAllTextAsync(gltfPath, "{}");

        var id = Guid.NewGuid();
        var meta = ImportedAssetDefinition.Create(
            id, "Broken", ImportedAssetClassification.SceneStaticObject,
            SceneStructuralSlot.Prop, ["urban"], $"models/{id:D}/broken.gltf",
            1.0f, true, ImportedAssetFinishMode.KeepOriginal, 1, 0, 10, "gltf",
            DateTimeOffset.UtcNow).Value!;

        var report = new GltfValidationReport(gltfPath, "gltf", 10, 1, 0, ["textures/does_not_exist.png"]);
        var res = await _repo.CopyValidatedModelAsync(_projectDir, report, meta);
        Assert.False(res.IsSuccess);

        var modelsDir = Path.Combine(_projectDir, "imports", "models");
        if (Directory.Exists(modelsDir))
        {
            Assert.Empty(Directory.GetDirectories(modelsDir, ".tmp-*"));
            Assert.Empty(Directory.GetDirectories(modelsDir, id.ToString("D")));
        }
    }

    [Fact]
    public async Task ListAsync_RecoversCorruptedIndexWithBackup()
    {
        var importsDir = Path.Combine(_projectDir, "imports");
        Directory.CreateDirectory(importsDir);
        await File.WriteAllTextAsync(Path.Combine(importsDir, "index.json"), "{ bad json");

        var res = await _repo.ListAsync(_projectDir);
        Assert.True(res.IsSuccess);
        Assert.Empty(res.Value!.Items);
        Assert.Contains(res.Value.Warnings, w => w.Code == WarningCode.ImportedAssetsIndexCorrupted);
        Assert.NotEmpty(Directory.GetFiles(importsDir, "index.json.corrupt-*"));
    }
}
