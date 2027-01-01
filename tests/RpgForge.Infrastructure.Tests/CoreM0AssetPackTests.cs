using RpgForge.Application.Abstractions;
using RpgForge.Application.Commands;
using RpgForge.Application.Services;
using RpgForge.Domain.Characters;
using RpgForge.Domain.Common;
using RpgForge.Domain.Projects;
using RpgForge.Infrastructure.Assets;
using RpgForge.Infrastructure.System;
using Xunit;

namespace RpgForge.Infrastructure.Tests;

public sealed class CoreM0AssetPackTests
{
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

    private static string LocateCorePackManifest()
    {
        var dir = new DirectoryInfo(AppContext.BaseDirectory);
        while (dir is not null)
        {
            var candidate = Path.Combine(dir.FullName, "src", "RpgForge.Presentation", "assets", "packs", "core-m0", "pack.json");
            if (File.Exists(candidate))
            {
                return candidate;
            }

            dir = dir.Parent;
        }

        throw new FileNotFoundException("Could not locate core-m0/pack.json from test base directory.");
    }

    [Fact]
    public async Task CoreM0Pack_AllReferencedModelsExist_AndAll32CombinationsAreValid()
    {
        var manifestPath = LocateCorePackManifest();
        var loaded = JsonAssetCatalog.LoadFromFile(manifestPath);
        Assert.True(loaded.IsSuccess, loaded.Error?.ToString());

        var catalog = loaded.Value!;
        var rigBasePath = Path.Combine(catalog.PackRootDirectory, "models", "humanoid_rig_base.glb");
        Assert.True(File.Exists(rigBasePath), $"Missing rig base: {rigBasePath}");

        foreach (var asset in catalog.Manifest.Assets)
        {
            foreach (var sil in asset.CompatibleSilhouettes)
            {
                var modelPath = catalog.ResolveModelPath(asset.Id, sil);
                Assert.NotNull(modelPath);
                Assert.True(File.Exists(modelPath), $"Missing model for {asset.Id}/{sil}: {modelPath}");
            }
        }

        var service = new ProjectWorkspaceService(new StubRepo(), new StubRecents(), catalog, new SystemClock(), new GuidGenerator());
        var created = await service.CreateProjectAsync("Matrix 32", Path.GetTempPath());
        Assert.True(created.IsSuccess);
        var projectId = created.Value!.Document.Id;

        var silhouettes = new[] { BodySilhouetteId.BodyA, BodySilhouetteId.BodyB };
        var uppers = catalog.GetSegments(ModularSlot.Upper, BodySilhouetteId.BodyA).Select(a => a.Id).ToArray();
        var lowers = catalog.GetSegments(ModularSlot.Lower, BodySilhouetteId.BodyA).Select(a => a.Id).ToArray();
        var accessories = catalog.GetAccessories(BodySilhouetteId.BodyA).Select(a => a.Id).ToArray();

        Assert.Equal(2, silhouettes.Length);
        Assert.True(uppers.Length >= 2);
        Assert.True(lowers.Length >= 2);
        Assert.True(accessories.Length >= 2);

        var count = 0;
        foreach (var sil in silhouettes)
        foreach (var up in uppers)
        foreach (var low in lowers)
        for (var mask = 0; mask < 4; mask++)
        {
            Assert.True(service.ApplyCommand(new SelectSilhouetteCommand(Guid.NewGuid(), DateTimeOffset.UtcNow, null, projectId, sil)).IsSuccess);
            Assert.True(service.ApplyCommand(new EquipGarmentCommand(Guid.NewGuid(), DateTimeOffset.UtcNow, null, projectId, ModularSlot.Upper, up)).IsSuccess);
            Assert.True(service.ApplyCommand(new EquipGarmentCommand(Guid.NewGuid(), DateTimeOffset.UtcNow, null, projectId, ModularSlot.Lower, low)).IsSuccess);
            Assert.True(service.ApplyCommand(new ToggleAccessoryCommand(Guid.NewGuid(), DateTimeOffset.UtcNow, null, projectId, accessories[0], (mask & 1) != 0)).IsSuccess);
            Assert.True(service.ApplyCommand(new ToggleAccessoryCommand(Guid.NewGuid(), DateTimeOffset.UtcNow, null, projectId, accessories[1], (mask & 2) != 0)).IsSuccess);
            count++;
        }

        Assert.Equal(32, count);
    }
}
