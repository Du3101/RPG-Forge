using RpgForge.Domain.Common;

namespace RpgForge.Domain.Characters;

public sealed record CharacterColorPalette
{
    public HexColor SkinHex { get; }
    public HexColor EyesHex { get; }
    public HexColor HairHex { get; }
    public HexColor UpperHex { get; }
    public HexColor LowerHex { get; }
    public HexColor HandsHex { get; }
    public HexColor FeetHex { get; }
    public HexColor AccessoryHex { get; }

    public static CharacterColorPalette Default { get; } = new(
        HexColor.FromKnown("#D4AD90"),
        HexColor.FromKnown("#3A2E26"),
        HexColor.FromKnown("#3B281E"),
        HexColor.FromKnown("#7A5236"),
        HexColor.FromKnown("#4A6588"),
        HexColor.FromKnown("#5C4A3C"),
        HexColor.FromKnown("#3C3028"),
        HexColor.FromKnown("#5C5442"));

    public CharacterColorPalette(
        HexColor skinHex,
        HexColor eyesHex,
        HexColor hairHex,
        HexColor upperHex,
        HexColor lowerHex,
        HexColor handsHex,
        HexColor feetHex,
        HexColor accessoryHex)
    {
        SkinHex = skinHex;
        EyesHex = eyesHex;
        HairHex = hairHex;
        UpperHex = upperHex;
        LowerHex = lowerHex;
        HandsHex = handsHex;
        FeetHex = feetHex;
        AccessoryHex = accessoryHex;
    }

    public static Result<CharacterColorPalette> Create(
        string? skinHex,
        string? eyesHex,
        string? hairHex,
        string? upperHex,
        string? lowerHex,
        string? handsHex,
        string? feetHex,
        string? accessoryHex)
    {
        var skin = HexColor.Create(skinHex);
        if (!skin.IsSuccess) return Result<CharacterColorPalette>.Failure(skin.Error!);
        var eyes = HexColor.Create(eyesHex);
        if (!eyes.IsSuccess) return Result<CharacterColorPalette>.Failure(eyes.Error!);
        var hair = HexColor.Create(hairHex);
        if (!hair.IsSuccess) return Result<CharacterColorPalette>.Failure(hair.Error!);
        var upper = HexColor.Create(upperHex);
        if (!upper.IsSuccess) return Result<CharacterColorPalette>.Failure(upper.Error!);
        var lower = HexColor.Create(lowerHex);
        if (!lower.IsSuccess) return Result<CharacterColorPalette>.Failure(lower.Error!);
        var hands = HexColor.Create(handsHex);
        if (!hands.IsSuccess) return Result<CharacterColorPalette>.Failure(hands.Error!);
        var feet = HexColor.Create(feetHex);
        if (!feet.IsSuccess) return Result<CharacterColorPalette>.Failure(feet.Error!);
        var acc = HexColor.Create(accessoryHex);
        if (!acc.IsSuccess) return Result<CharacterColorPalette>.Failure(acc.Error!);

        return Result<CharacterColorPalette>.Success(new CharacterColorPalette(
            skin.Value!,
            eyes.Value!,
            hair.Value!,
            upper.Value!,
            lower.Value!,
            hands.Value!,
            feet.Value!,
            acc.Value!));
    }
}
