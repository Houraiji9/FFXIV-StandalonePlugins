using System;
using System.Collections.Generic;
using System.Linq;

namespace BatchTrade;

// Pure gates for the receiver-side auto-confirm path. No game access.
public static class AutoConfirmRules
{
    public static bool PartnerMatches(string? configuredName, ushort configuredWorld, string? actualName, ushort actualWorld) =>
        !string.IsNullOrWhiteSpace(configuredName) && configuredName.Length <= 64 &&
        string.Equals(configuredName, actualName, StringComparison.Ordinal) && configuredWorld == actualWorld;

    // The request prompt is accepted only while the native trade state is TradeRequestPending,
    // the prompt text is the inspected request row, and the observed window stayed the same.
    public static bool CanAcceptRequest(bool enabled, bool partnerMatches, bool tradeRequestPending,
        bool promptMatches, bool sameWindow, bool stable) =>
        enabled && partnerMatches && tradeRequestPending && promptMatches && sameWindow && stable;

    // Lock only after the remote side has already locked in, and only for a one-way receipt:
    // local items/gil must be empty, remote gil must be zero, remote items must be non-empty.
    public static bool CanLockTrade(bool partnerMatches, bool sameWindow, bool localEmpty, bool localGilZero,
        bool remoteHasItems, bool remoteGilZero, bool remoteLockedIn, bool stable) =>
        partnerMatches && sameWindow && localEmpty && localGilZero && remoteHasItems && remoteGilZero &&
        remoteLockedIn && stable;

    public static bool CanConfirmFinal(bool partnerMatches, bool sameWindow, bool promptMatches,
        bool ownerMatches, bool offersUnchanged, bool stable) =>
        partnerMatches && sameWindow && promptMatches && ownerMatches && offersUnchanged && stable;

    // The receiver must gain exactly the offered items. No existing item may decrease.
    public static bool ReceivedExpected(IReadOnlyDictionary<ItemKey, long> before,
        IReadOnlyDictionary<ItemKey, long> after, IEnumerable<BagSlot> expected)
    {
        var gains = expected.Where(x => x.Item.Id != 0 && x.Quantity > 0)
            .GroupBy(x => x.Item).ToDictionary(g => g.Key, g => g.Sum(x => (long)x.Quantity));
        if (gains.Count == 0) return false;
        foreach (var key in before.Keys.Concat(after.Keys).Distinct())
        {
            var delta = after.GetValueOrDefault(key) - before.GetValueOrDefault(key);
            var wanted = gains.GetValueOrDefault(key);
            if (wanted > 0 ? delta != wanted : delta < 0) return false;
        }
        return true;
    }
}
