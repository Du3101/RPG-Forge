namespace RpgForge.Domain.Characters;

public static class BodySilhouetteId
{
    public const string BodyA = "body_a";
    public const string BodyB = "body_b";

    public static readonly IReadOnlyList<string> Canonical = [BodyA, BodyB];

    public static bool IsCanonical(string? value) =>
        string.Equals(value, BodyA, StringComparison.Ordinal) ||
        string.Equals(value, BodyB, StringComparison.Ordinal);
}

public enum CharacterRole
{
    Pc,
    Npc,
    Enemy
}

public enum CharacterPose
{
    Idle,
    Walk,
    Neutral,
    Combat,
    Seated,
    Prone
}

public enum FaceLayerCategory
{
    Eyes,
    Eyebrows,
    Mouth,
    Detail
}

public enum ModularSlot
{
    Upper,
    Lower,
    Hands,
    Feet
}

public enum AccessorySlot
{
    Hair,
    Headwear,
    Facewear,
    Back,
    RightHand
}

public static class SlotNames
{
    public static bool TryParseModularSlot(string? value, out ModularSlot slot)
    {
        switch (value)
        {
            case "upper":
                slot = ModularSlot.Upper;
                return true;
            case "lower":
                slot = ModularSlot.Lower;
                return true;
            case "hands":
                slot = ModularSlot.Hands;
                return true;
            case "feet":
                slot = ModularSlot.Feet;
                return true;
            default:
                slot = default;
                return false;
        }
    }

    public static bool TryParseAccessorySlot(string? value, out AccessorySlot slot)
    {
        switch (value)
        {
            case "hair":
                slot = AccessorySlot.Hair;
                return true;
            case "headwear":
                slot = AccessorySlot.Headwear;
                return true;
            case "facewear":
                slot = AccessorySlot.Facewear;
                return true;
            case "back":
                slot = AccessorySlot.Back;
                return true;
            case "right_hand":
                slot = AccessorySlot.RightHand;
                return true;
            default:
                slot = default;
                return false;
        }
    }

    public static bool TryParseFaceLayerCategory(string? value, out FaceLayerCategory category)
    {
        switch (value)
        {
            case "eyes":
                category = FaceLayerCategory.Eyes;
                return true;
            case "eyebrows":
                category = FaceLayerCategory.Eyebrows;
                return true;
            case "mouth":
                category = FaceLayerCategory.Mouth;
                return true;
            case "detail":
                category = FaceLayerCategory.Detail;
                return true;
            default:
                category = default;
                return false;
        }
    }

    public static string ToWireValue(this ModularSlot slot) => slot switch
    {
        ModularSlot.Upper => "upper",
        ModularSlot.Lower => "lower",
        ModularSlot.Hands => "hands",
        ModularSlot.Feet => "feet",
        _ => throw new ArgumentOutOfRangeException(nameof(slot), slot, null)
    };

    public static string ToWireValue(this AccessorySlot slot) => slot switch
    {
        AccessorySlot.Hair => "hair",
        AccessorySlot.Headwear => "headwear",
        AccessorySlot.Facewear => "facewear",
        AccessorySlot.Back => "back",
        AccessorySlot.RightHand => "right_hand",
        _ => throw new ArgumentOutOfRangeException(nameof(slot), slot, null)
    };

    public static string ToWireValue(this FaceLayerCategory category) => category switch
    {
        FaceLayerCategory.Eyes => "eyes",
        FaceLayerCategory.Eyebrows => "eyebrows",
        FaceLayerCategory.Mouth => "mouth",
        FaceLayerCategory.Detail => "detail",
        _ => throw new ArgumentOutOfRangeException(nameof(category), category, null)
    };
}
