using RpgForge.Domain.Characters;
using RpgForge.Domain.Common;
using Xunit;

namespace RpgForge.Domain.Tests;

public sealed class ModularCharacterConfigTests
{
    [Fact]
    public void Create_WhenCharacterIdIsEmpty_Fails()
    {
        var result = ModularCharacterConfig.Create(
            Guid.Empty,
            BodySilhouetteId.BodyA,
            "core.m0.upper.jacket",
            "core.m0.lower.jeans");

        Assert.False(result.IsSuccess);
        Assert.Equal(ErrorCode.ProjectFileCorrupted, result.Error?.Code);
    }

    [Fact]
    public void Create_DeduplicatesAndSortsAccessoriesDeterministically()
    {
        var result = ModularCharacterConfig.Create(
            Guid.NewGuid(),
            BodySilhouetteId.BodyA,
            "core.m0.upper.jacket",
            "core.m0.lower.jeans",
            ["core.m0.acc.cap", "core.m0.acc.backpack", "core.m0.acc.cap", "  "]);

        Assert.True(result.IsSuccess);
        Assert.Equal(["core.m0.acc.backpack", "core.m0.acc.cap"], result.Value!.ActiveAccessoryIds);
    }

    [Fact]
    public void WithMutations_ReturnsNewImmutableInstance()
    {
        var initial = ModularCharacterConfig.Create(
            Guid.NewGuid(),
            BodySilhouetteId.BodyA,
            "core.m0.upper.jacket",
            "core.m0.lower.jeans",
            ["core.m0.acc.cap"]).Value!;

        var updated = initial
            .WithSilhouette(BodySilhouetteId.BodyB)
            .WithGarment(ModularSlot.Upper, "core.m0.upper.tactical")
            .WithAccessories([]);

        Assert.Equal(BodySilhouetteId.BodyA, initial.SilhouetteId);
        Assert.Equal("core.m0.upper.jacket", initial.UpperPartId);
        Assert.Single(initial.ActiveAccessoryIds);

        Assert.Equal(BodySilhouetteId.BodyB, updated.SilhouetteId);
        Assert.Equal("core.m0.upper.tactical", updated.UpperPartId);
        Assert.Empty(updated.ActiveAccessoryIds);
    }

    [Fact]
    public void SlotNames_M1Contract_ReplacesHeadWithHeadwearHairFacewear()
    {
        Assert.False(SlotNames.TryParseAccessorySlot("head", out _));
        Assert.True(SlotNames.TryParseAccessorySlot("hair", out var hair) && hair == AccessorySlot.Hair);
        Assert.True(SlotNames.TryParseAccessorySlot("headwear", out var headwear) && headwear == AccessorySlot.Headwear);
        Assert.True(SlotNames.TryParseAccessorySlot("facewear", out var facewear) && facewear == AccessorySlot.Facewear);
        Assert.True(SlotNames.TryParseModularSlot("hands", out var hands) && hands == ModularSlot.Hands);
        Assert.True(SlotNames.TryParseModularSlot("feet", out var feet) && feet == ModularSlot.Feet);
    }
}
