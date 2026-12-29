using System.Globalization;

namespace GoodForBusiness.Logic
{
    /// <summary>
    /// Picks the growth cost of a kind. The [Grown Slime] values apply to every kind. A kind can set its own
    /// first step and stage list. Empty means use the all-slimes value. Any valid number is used as written.
    /// Pure logic, no game types.
    /// </summary>
    public static class GrowthCostRules
    {
        public const int DefaultGrowthCost = 100;

        private static bool TryWhole(string? text, out int n)
            => int.TryParse((text ?? "").Trim(), NumberStyles.Integer, CultureInfo.InvariantCulture, out n) && n > 0;

        /// <summary>The first step for a kind. Empty gives the all-slimes value. A bad entry gives it too, with bad set.</summary>
        public static int ResolveFirst(string? perKind, int all, out bool bad)
        {
            bad = false;
            if (string.IsNullOrWhiteSpace(perKind)) return all;
            if (TryWhole(perKind, out var n)) return n;
            bad = true;
            return all;
        }

        /// <summary>The stage costs for a kind. The list needs the same count as the all-slimes list.</summary>
        public static int[] ResolveStages(string? perKind, int[] all, out bool bad)
        {
            bad = false;
            if (string.IsNullOrWhiteSpace(perKind)) return all;
            var parts = perKind!.Split(',');
            var list = new int[parts.Length];
            for (int i = 0; i < parts.Length; i++)
                if (!TryWhole(parts[i], out list[i])) { bad = true; return all; }
            if (list.Length != all.Length) { bad = true; return all; }
            return list;
        }

        /// <summary>One plain sentence for a bad per-kind entry.</summary>
        public static string WarningText(string section, string key, string fallbackText, string reason)
            => $"{section}.{key} is not valid ({reason}). The all-slimes value {fallbackText} is used for this kind.";
    }
}
