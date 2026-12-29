using System;
using System.Collections.Generic;
using System.Linq;

namespace GoodForBusiness.Logic
{
    public enum SelectionMode { Random, PriceWeighted }

    public sealed class PoolCandidate
    {
        public string ItemName { get; }
        public string? PrefabName { get; }
        public int Price { get; }
        /// <summary>Position in Terminal.buyableItemsList.</summary>
        public int Index { get; }

        public PoolCandidate(string itemName, string? prefabName, int price, int index)
        {
            ItemName = itemName;
            PrefabName = prefabName;
            Price = price;
            Index = index;
        }
    }

    public sealed class PoolResult
    {
        public IReadOnlyList<PoolCandidate> Items { get; }
        /// <summary>Config names that match no candidate.</summary>
        public IReadOnlyList<string> Unmatched { get; }

        public PoolResult(IReadOnlyList<PoolCandidate> items, IReadOnlyList<string> unmatched)
        {
            Items = items;
            Unmatched = unmatched;
        }
    }

    /// <summary>Builds and rolls the pool of store items an Equipment Slime can spit out. No game types.</summary>
    public static class ItemPool
    {
        public const string DefaultBlockedItems = "Clipboard, ToyCube";
        public const float DefaultPriceWeightFactor = 1f;
        public const string CompanyScene = "CompanyBuilding";

        public static bool IsCompanyScene(string? sceneName) => sceneName == CompanyScene;

        /// <summary>Lower case, letters and digits only.</summary>
        public static string Normalize(string? text)
        {
            if (string.IsNullOrEmpty(text)) return "";
            var chars = text!.Where(char.IsLetterOrDigit).Select(char.ToLowerInvariant).ToArray();
            return new string(chars);
        }

        public static IReadOnlyList<string> ParseNames(string? csv)
        {
            var result = new List<string>();
            if (string.IsNullOrWhiteSpace(csv)) return result;
            foreach (var part in csv!.Split(','))
            {
                var n = Normalize(part);
                if (n.Length > 0 && !result.Contains(n)) result.Add(n);
            }
            return result;
        }

        private static bool Matches(PoolCandidate c, string normalizedName) =>
            Normalize(c.ItemName) == normalizedName || (c.PrefabName != null && Normalize(c.PrefabName) == normalizedName);

        private static IEnumerable<string> RawNames(string? csv) =>
            (csv ?? "").Split(',').Select(s => s.Trim()).Where(s => Normalize(s).Length > 0);

        public static PoolResult Build(IReadOnlyList<PoolCandidate> all, string? allowed, string? blocked)
        {
            var allow = ParseNames(allowed);
            var block = ParseNames(blocked);

            var unmatched = new List<string>();
            var seen = new HashSet<string>();
            foreach (var raw in RawNames(allowed).Concat(RawNames(blocked)))
            {
                var n = Normalize(raw);
                if (!seen.Add(n)) continue;
                if (!all.Any(c => Matches(c, n))) unmatched.Add(raw);
            }

            IEnumerable<PoolCandidate> items = allow.Count > 0
                ? all.Where(c => allow.Any(n => Matches(c, n)))
                : all.Where(c => !block.Any(n => Matches(c, n)));
            // The store egg is never spat out, even when AllowedItems names it.
            items = items.Where(c => !Matches(c, "slimeegg"));
            return new PoolResult(items.ToList(), unmatched);
        }

        /// <summary>Unmatched names worth a warning. The mod's own default block names are dropped.</summary>
        public static IReadOnlyList<string> WarnableUnmatched(IReadOnlyList<string> unmatched)
        {
            var defaults = ParseNames(DefaultBlockedItems);
            return unmatched.Where(n => !defaults.Contains(Normalize(n))).ToList();
        }

        public static double Weight(int price, SelectionMode mode, float factor)
        {
            if (mode == SelectionMode.Random) return 1.0;
            return 1.0 / Math.Pow(Math.Max(price, 1), factor);
        }

        /// <summary>Returns the position in the pool, or -1 for an empty pool. roll01 is in [0, 1).</summary>
        public static int Pick(IReadOnlyList<PoolCandidate> pool, SelectionMode mode, float factor, double roll01)
        {
            if (pool.Count == 0) return -1;
            var weights = pool.Select(c => Weight(c.Price, mode, factor)).ToArray();
            var target = Math.Max(0.0, roll01) * weights.Sum();
            double acc = 0;
            for (int i = 0; i < weights.Length; i++)
            {
                acc += weights[i];
                if (target < acc) return i;
            }
            return weights.Length - 1;
        }
    }
}
