namespace BatchTrade;

/// <summary>
/// CN client 2026.11.25.0000.0000 only. Pointer comparisons, never dereferencing these unpublished members.
/// Static executable review identified InventoryManager's embedded AtkEventInterface receivers:
/// item quantity at +0x3708, final trade confirmation at +0x36E8, both event kind 0.
/// Verified executable SHA-256: 15A24E8E26491B0CD0CB210897B8CC3540B786CF9D982E4102F6681FEFDB3FB4.
/// Public InventoryManager layout: FFXIVClientStructs 7.58.1.9731, size 0x3730.
/// The constructor at RVA 0x895400 installs the two receiver vtables at 0x21941E0 and 0x2194210;
/// both field offsets are unchanged from the previous verified client.
/// See docs/game-2026-11-25-compatibility.md. A client update requires renewed verification, not a wildcard version.
/// </summary>
public static class GameCompatibility
{
    public const string RequiredVersion = "2026.11.25.0000.0000";
    public const int InventoryManagerSize = 0x3730;
    public const int QuantityReceiverOffset = 0x3708;
    public const int FinalReceiverOffset = 0x36E8;

    public static bool IsSupported(string? version, int layoutSize) =>
        string.Equals(version?.Trim(), RequiredVersion, StringComparison.Ordinal) && layoutSize == InventoryManagerSize;

    public static bool IsQuantityReceiver(nint manager, nint receiver, ulong eventKind) =>
        manager != 0 && receiver == manager + QuantityReceiverOffset && eventKind == 0;

    public static bool IsFinalReceiver(nint manager, nint receiver, ulong eventKind) =>
        manager != 0 && receiver == manager + FinalReceiverOffset && eventKind == 0;
}
