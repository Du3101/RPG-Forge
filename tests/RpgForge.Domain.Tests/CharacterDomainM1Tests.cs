using RpgForge.Domain.Characters;
using RpgForge.Domain.Common;
using Xunit;

namespace RpgForge.Domain.Tests;

public sealed class CharacterDomainM1Tests
{
    [Theory]
    [InlineData("#a1b2c3", "#A1B2C3")]
    [InlineData("  #00ff88  ", "#00FF88")]
    public void HexColor_Create_NormalizesUppercase(string raw, string expected)
    {
        var res = HexColor.Create(raw);
        Assert.True(res.IsSuccess);
        Assert.Equal(expected, res.Value!.Value);
    }

    [Theory]
    [InlineData("")]
    [InlineData("#12345")]
    [InlineData("112233")]
    [InlineData("#GGGGGG")]
    public void HexColor_Create_RejectsInvalid(string raw)
    {
        var res = HexColor.Create(raw);
        Assert.False(res.IsSuccess);
        Assert.Equal(ErrorCode.InvalidColorFormat, res.Error?.Code);
    }

    [Theory]
    [InlineData(0.84f)]
    [InlineData(1.16f)]
    [InlineData(float.NaN)]
    [InlineData(float.PositiveInfinity)]
    public void CharacterAppearance_RejectsOutOfRangeHeightScale(float scale)
    {
        var res = CharacterAppearance.Default.WithHeightScale(scale);
        Assert.False(res.IsSuccess);
        Assert.Equal(ErrorCode.InvalidHeightScale, res.Error?.Code);
    }

    [Fact]
    public void CharacterAppearance_StructuralEqualityUsesSequenceEqual()
    {
        var a = CharacterAppearance.Default.WithAccessories(["core.m1.hair.short", "core.m0.acc.cap"]);
        var b = CharacterAppearance.Default.WithAccessories(["core.m0.acc.cap", "core.m1.hair.short"]);
        Assert.Equal(a, b);
        Assert.Equal(a.GetHashCode(), b.GetHashCode());
    }

    [Fact]
    public void CharacterAppearance_RejectsMoreThanFiveAccessories()
    {
        var res = CharacterAppearance.Create(
            BodySilhouetteId.BodyA,
            1.0f,
            FaceConfig.Default,
            CharacterAppearance.DefaultUpperPartId,
            CharacterAppearance.DefaultLowerPartId,
            CharacterAppearance.DefaultHandsPartId,
            CharacterAppearance.DefaultFeetPartId,
            ["a1", "a2", "a3", "a4", "a5", "a6"],
            CharacterColorPalette.Default);

        Assert.False(res.IsSuccess);
        Assert.Equal(ErrorCode.IncompatibleAsset, res.Error?.Code);
    }

    [Fact]
    public void CharacterSheet_And_FreeFieldEntry_EnforceLimits()
    {
        Assert.Equal(ErrorCode.FreeFieldKeyEmpty, FreeFieldEntry.Create(Guid.NewGuid(), "   ", "10").Error?.Code);
        Assert.Equal(ErrorCode.FreeFieldLimitExceeded, FreeFieldEntry.Create(Guid.NewGuid(), new string('k', 61), "10").Error?.Code);
        Assert.Equal(ErrorCode.FreeFieldLimitExceeded, FreeFieldEntry.Create(Guid.NewGuid(), "PV", new string('v', 241)).Error?.Code);

        var okField = FreeFieldEntry.Create(Guid.NewGuid(), " PV ", "24/30").Value!;
        Assert.Equal("PV", okField.Key);
        Assert.Equal("24/30", okField.Value);

        Assert.Equal(ErrorCode.CharacterNameEmpty, CharacterSheet.Create("   ", CharacterRole.Pc).Error?.Code);
        Assert.Equal(ErrorCode.CharacterNameTooLong, CharacterSheet.Create(new string('A', 81), CharacterRole.Pc).Error?.Code);

        var tooMany = Enumerable.Range(0, 51)
            .Select(i => FreeFieldEntry.Create(Guid.NewGuid(), $"K{i}", "V").Value!)
            .ToArray();
        Assert.Equal(ErrorCode.FreeFieldLimitExceeded, CharacterSheet.Create("Ana", CharacterRole.Pc, freeFields: tooMany).Error?.Code);
    }

    [Fact]
    public void CharacterSheet_StructuralEqualityIncludesFreeFieldsOrder()
    {
        var f1 = FreeFieldEntry.Create(Guid.NewGuid(), "PV", "10").Value!;
        var f2 = FreeFieldEntry.Create(Guid.NewGuid(), "CA", "15").Value!;
        var s1 = CharacterSheet.Create("Lucas", CharacterRole.Pc, freeFields: [f1, f2]).Value!;
        var s2 = CharacterSheet.Create("Lucas", CharacterRole.Pc, freeFields: [f2, f1]).Value!;
        var s3 = CharacterSheet.Create("Lucas", CharacterRole.Pc, freeFields: [f1, f2]).Value!;

        Assert.NotEqual(s1, s2);
        Assert.Equal(s1, s3);
    }

    [Fact]
    public void CharacterDocument_And_ExportPackage_ValidateContracts()
    {
        var now = DateTimeOffset.UtcNow;
        var sheet = CharacterSheet.Create("Helena", CharacterRole.Npc, occupation: "Detetive").Value!;
        var doc = CharacterDocument.Create(Guid.NewGuid(), now, now, CharacterPose.Idle, CharacterAppearance.Default, sheet).Value!;

        var summary = doc.ToSummary();
        Assert.Equal("Helena", summary.Name);
        Assert.Equal(CharacterRole.Npc, summary.Role);
        Assert.Equal("Detetive", summary.Occupation);

        Assert.Equal(ErrorCode.UnsupportedSchemaVersion, CharacterDocument.Create(Guid.NewGuid(), now, now, CharacterPose.Idle, CharacterAppearance.Default, sheet, 2).Error?.Code);
        Assert.Equal(ErrorCode.ImportFileInvalid, CharacterExportPackage.Create(doc, now, 1, "wrong-format").Error?.Code);
        Assert.Equal(ErrorCode.ImportFileInvalid, CharacterExportPackage.Create(doc, now, 99, CharacterExportPackage.ExpectedFormat).Error?.Code);
        Assert.True(CharacterExportPackage.Create(doc, now).IsSuccess);
    }
}
