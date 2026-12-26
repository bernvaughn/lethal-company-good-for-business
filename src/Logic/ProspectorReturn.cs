using System;
using System.Collections.Generic;

namespace GoodForBusiness.Logic
{
    /// <summary>Pure rules for the too-big Prospector Slime that returns a sold item. No game types.</summary>
    public static class ProspectorReturn
    {
        /// <summary>A sale of minItems or more always returns one. A smaller sale returns one with chancePerItem percent per item.</summary>
        public static bool ShouldReturn(int sold, int minItems, int chancePerItem, double roll01)
        {
            if (sold <= 0) return false;
            if (sold >= Math.Max(1, minItems)) return true;
            double chance = Math.Min(1.0, sold * Math.Max(0, chancePerItem) / 100.0);
            return roll01 < chance;
        }

        /// <summary>The top share of n items, rounded up, at least 1 and at most n. 0 for no items.</summary>
        public static int TopCount(int n, float share)
        {
            if (n <= 0) return 0;
            int top = (int)Math.Ceiling(n * (double)share - 1e-6);
            return Math.Min(n, Math.Max(1, top));
        }

        /// <summary>Picks one of the most valuable items at random. Returns its index in <paramref name="values"/>, or -1 for none.</summary>
        public static int Pick(IReadOnlyList<int> values, float share, double roll01)
        {
            if (values == null || values.Count == 0) return -1;
            var order = new List<int>(values.Count);
            for (int i = 0; i < values.Count; i++) order.Add(i);
            order.Sort((a, b) => values[a] != values[b] ? values[b].CompareTo(values[a]) : a.CompareTo(b));
            int top = TopCount(values.Count, share);
            int k = (int)Math.Floor(Math.Min(Math.Max(roll01, 0.0), 0.999999) * top);
            return order[Math.Min(k, top - 1)];
        }

        /// <summary>One return per day. -1 means never.</summary>
        public static bool AllowedToday(int lastReturnDay, int today) => lastReturnDay != today;
    }
}
