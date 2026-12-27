using System;
using System.Collections.Generic;

namespace GoodForBusiness.Logic
{
    /// <summary>Pure rules for a player's item slots. The TAB (utility) slot is not in ItemSlots. The game addresses it as slot 50.</summary>
    public static class HeldSlots
    {
        public const int UtilitySlot = 50;

        /// <summary>The slot that holds the target: an ItemSlots index, 50 for the utility slot, or -1.</summary>
        public static int Find<T>(IReadOnlyList<T?>? slots, T? utility, T target) where T : class
        {
            if (slots != null)
            {
                for (int i = 0; i < slots.Count; i++)
                    if (ReferenceEquals(slots[i], target)) return i;
            }
            return ReferenceEquals(utility, target) ? UtilitySlot : -1;
        }

        /// <summary>The slot name for logs: the HUD key (1-based), TAB, or ? when unknown.</summary>
        public static string Label(int slot)
            => slot == UtilitySlot ? "TAB" : slot >= 0 ? (slot + 1).ToString() : "?";

        /// <summary>Carry weight after an item leaves the hands. The game clamps it to 1..10.</summary>
        public static float WeightAfter(float carry, float itemWeight)
            => Math.Max(1f, Math.Min(10f, carry - (itemWeight - 1f)));

        /// <summary>True when the game left the carry weight alone for an item that weighs more than 1.</summary>
        public static bool NeedsWeightFix(float before, float after, float itemWeight)
            => itemWeight > 1f && Math.Abs(before - after) < 0.0001f;

        /// <summary>A ghost is a reference that is set but points at a destroyed object.</summary>
        public static bool IsGhost(bool referenceSet, bool alive) => referenceSet && !alive;
    }
}
