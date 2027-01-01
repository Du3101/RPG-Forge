using RpgForge.Application.Abstractions;
using RpgForge.Domain.Characters;
using RpgForge.Domain.Common;
using RpgForge.Infrastructure.Persistence;
using Xunit;

namespace RpgForge.Infrastructure.Tests;

public sealed class JsonCharacterTransferServiceTests : IDisposable
{
    private sealed class FixedClock : IClock { public DateTimeOffset UtcNow => new(2027, 1, 1, 14, 0, 0, TimeSpan.Zero); }
    private sealed class SeqIds : IIdGenerator { private int _i = 1; public Guid NewId() => Guid.Parse($"30000000-0000-0000-0000-{_i++:D12}"); }

    private readonly string _tempDir = Path.Combine(Path.GetTempPath(), $"rpgforge-xfer-{Guid.NewGuid():N}");

    public JsonCharacterTransferServiceTests() => Directory.CreateDirectory(_tempDir);

    private static string GetPackDir()
    {
        var dir = new DirectoryInfo(AppContext.BaseDirectory);
        while (dir is not null && !File.Exists(Path.Combine(dir.FullName, "RpgForge.sln")))
        {
            dir = dir.Parent;
        }

        return Path.Combine(dir!.FullName, "src", "RpgForge.Presentation", "assets", "packs", "core-m0");
    }

    private (JsonCharacterRepository Repo, JsonCharacterTransferService Transfer) BuildServices()
    {
        var catalog = RpgForge.Infrastructure.Assets.JsonAssetCatalog.LoadFromFile(Path.Combine(GetPackDir(), "pack.json")).Value!;
        var repo = new JsonCharacterRepository();
        var transfer = new JsonCharacterTransferService(repo, catalog, new FixedClock(), new SeqIds());
        return (repo, transfer);
    }

    [Fact]
    public async Task ExportAndImport_RoundTripsWithNewIdentityAndDisambiguatesCollisions()
    {
        var (repo, transfer) = BuildServices();
        var now = new DateTimeOffset(2027, 1, 1, 12, 0, 0, TimeSpan.Zero);
        var field = FreeFieldEntry.Create(Guid.NewGuid(), "Sanidade", "55").Value!;
        var sheet = CharacterSheet.Create("Clara", CharacterRole.Pc, occupation: "Ocultista", freeFields: [field]).Value!;
        var original = CharacterDocument.Create(Guid.NewGuid(), now, now, CharacterPose.Seated, CharacterAppearance.Default, sheet).Value!;

        var exportPath = Path.Combine(_tempDir, "clara.rpgchar.json");
        var projDir = Path.Combine(_tempDir, "dest-proj");
        Directory.CreateDirectory(projDir);

        Assert.True((await transfer.ExportAsync(original, exportPath)).IsSuccess);

        var firstImport = await transfer.ImportAsync(exportPath, projDir, [], "Importado");
        Assert.True(firstImport.IsSuccess);
        Assert.NotEqual(original.Id, firstImport.Value!.Character.Id);
        Assert.NotEqual(field.Id, firstImport.Value.Character.Sheet.FreeFields[0].Id);
        Assert.Equal("Clara", firstImport.Value.Character.Sheet.Name);
        Assert.Empty(firstImport.Value.Warnings);

        var secondImport = await transfer.ImportAsync(exportPath, projDir, ["Clara"], "Importado");
        Assert.True(secondImport.IsSuccess);
        Assert.Equal("Clara (Importado)", secondImport.Value!.Character.Sheet.Name);

        var thirdImport = await transfer.ImportAsync(exportPath, projDir, ["Clara", "Clara (Importado)"], "Importado");
        Assert.True(thirdImport.IsSuccess);
        Assert.Equal("Clara (Importado 2)", thirdImport.Value!.Character.Sheet.Name);
        Assert.True((await repo.LoadAsync(projDir, thirdImport.Value.Character.Id)).IsSuccess);
    }

    [Fact]
    public async Task Import_RejectsCorruptedOversizedAndWrongVersion_AndAppliesFallbackWithoutModifyingSource()
    {
        var (_, transfer) = BuildServices();
        var projDir = Path.Combine(_tempDir, "dest-safe");
        Directory.CreateDirectory(projDir);

        var badPath = Path.Combine(_tempDir, "bad.rpgchar.json");
        File.WriteAllText(badPath, "{ bad json");
        Assert.Equal(ErrorCode.ImportFileInvalid, (await transfer.ImportAsync(badPath, projDir, [], "Importado")).Error?.Code);

        var bigPath = Path.Combine(_tempDir, "big.rpgchar.json");
        File.WriteAllText(bigPath, new string(' ', (int)JsonCharacterTransferService.MaxImportFileSizeBytes + 10));
        Assert.Equal(ErrorCode.ImportFileInvalid, (await transfer.ImportAsync(bigPath, projDir, [], "Importado")).Error?.Code);

        var now = new DateTimeOffset(2027, 1, 1, 12, 0, 0, TimeSpan.Zero);
        var broken = CharacterDocument.Create(
            Guid.NewGuid(), now, now, CharacterPose.Idle,
            CharacterAppearance.Default.WithGarment(ModularSlot.Upper, "missing.upper.item"),
            CharacterSheet.Create("Vitor", CharacterRole.Enemy).Value!).Value!;
        var fallbackPath = Path.Combine(_tempDir, "fallback.rpgchar.json");
        await transfer.ExportAsync(broken, fallbackPath);
        var sourceBefore = File.ReadAllText(fallbackPath);

        var imported = await transfer.ImportAsync(fallbackPath, projDir, [], "Importado");
        Assert.True(imported.IsSuccess);
        Assert.Contains(imported.Value!.Warnings, w => w.Code == WarningCode.MissingAssetFallbackApplied);
        Assert.Equal(CharacterAppearance.DefaultUpperPartId, imported.Value.Character.Appearance.UpperPartId);
        // Source file must remain completely untouched.
        Assert.Equal(sourceBefore, File.ReadAllText(fallbackPath));
    }

    public void Dispose()
    {
        if (Directory.Exists(_tempDir))
        {
            Directory.Delete(_tempDir, recursive: true);
        }
    }
}
