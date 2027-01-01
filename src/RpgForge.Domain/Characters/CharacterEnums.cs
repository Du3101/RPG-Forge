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

public enum ModularSlot
{
    Upper,
    Lower
}

public enum AccessorySlot
{
    Head,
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
            default:
                slot = default;
                return false;
        }
    }

    public static bool TryParseAccessorySlot(string? value, out AccessorySlot slot)
    {
        switch (value)
        {
            case "head":
                slot = AccessorySlot.Head;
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

    public static string ToWireValue(this ModularSlot slot) => slot switch
    {
        ModularSlot.Upper => "upper",
        ModularSlot.Lower => "lower",
        _ => throw new ArgumentOutOfRangeException(nameof(slot), slot, null)
    };

    public static string ToWireValue(this AccessorySlot slot) => slot switch
    {
        AccessorySlot.Head => "head",
        AccessorySlot.Back => "back",
        AccessorySlot.RightHand => "right_hand",
        _ => throw new ArgumentOutOfRangeException(nameof(slot), slot, null)
    };
}
