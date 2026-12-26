using System;

namespace GoodForBusiness.Logic
{
    /// <summary>Pure rules for the Dead Slime scrap item. No game types.</summary>
    public static class DeadSlimeRules
    {
        public const string ItemName = "Dead Slime";

        /// <summary>Scrap value: a share of everything the slime was fed, rounded down. 0 means no item.</summary>
        public static int Value(int lifetimeFed, float share)
        {
            if (lifetimeFed <= 0 || float.IsNaN(share) || share <= 0f) return 0;
            if (share > 1f) share = 1f;
            // Round first: 0.7f * 100 is 69.99999 in float, and must give 70.
            double s = Math.Round((double)share, 4);
            return (int)Math.Floor(lifetimeFed * s + 1e-9);
        }

        /// <summary>Only a grown slime with a value above 0 leaves an item.</summary>
        public static bool LeavesItem(bool grown, int value) => grown && value > 0;

        /// <summary>The saved total, or the current fill when an old save has none. Never below 0.</summary>
        public static int LifetimeFromSave(int savedLifetime, int fed)
        {
            return Math.Max(Math.Max(savedLifetime, fed), 0);
        }

        /// <summary>Add to the running total. Saturates. A negative amount is ignored.</summary>
        public static int Add(int lifetime, int amount) => Growth.AddFed(lifetime, amount);
    }
}
