using System;
using System.Collections.Generic;

namespace GoodForBusiness.Logic
{
    /// <summary>One Crockpot recipe, read from the Farming and Cooking mod. Plain data, no game types.</summary>
    public sealed class RecipeDef
    {
        public RecipeDef(int[][] needs, int min, int max, bool needsTools, int productCount, int quantity, int minValue, float maxValue, string name = "")
        {
            Needs = needs;
            Min = min;
            Max = max;
            NeedsTools = needsTools;
            ProductCount = productCount;
            Quantity = quantity;
            MinValue = minValue;
            MaxValue = maxValue;
            Name = name;
        }

        /// <summary>Each entry is [ingredient id, count]. A one-entry array means a count of 1.</summary>
        public int[][] Needs { get; }
        public int Min { get; }
        public int Max { get; }
        public bool NeedsTools { get; }
        public int ProductCount { get; }
        public int Quantity { get; }
        public int MinValue { get; }
        public float MaxValue { get; }
        public string Name { get; }
    }

    /// <summary>A candidate item for the forager pool.</summary>
    public sealed class ForageCandidate
    {
        public ForageCandidate(string name, int[] ids, bool isScrap, int tool, bool isDish)
        {
            Name = name;
            Ids = ids;
            IsScrap = isScrap;
            Tool = tool;
            IsDish = isDish;
        }

        public string Name { get; }
        public int[] Ids { get; }
        public bool IsScrap { get; }
        public int Tool { get; }
        public bool IsDish { get; }
    }

    /// <summary>An item the forager can bring back, with the ingredient type it stands for.</summary>
    public sealed class ForageItem
    {
        public ForageItem(int index, string name, int type)
        {
            Index = index;
            Name = name;
            Type = type;
        }

        /// <summary>Index into the candidate list the pool was built from.</summary>
        public int Index { get; }
        public string Name { get; }
        public int Type { get; }
    }

    /// <summary>
    /// Rules for the Cooking Slime. They copy how the Farming and Cooking mod matches a Crockpot recipe.
    /// Pure logic: no BepInEx or Unity types.
    /// </summary>
    public static class CookingRules
    {
        public const float CookSeconds = 10f;
        public const int MinCap = 2, MaxCap = 4, FallbackCap = 3, FallbackNeeded = 3;
        public const string DefaultForageCounts = StageBonus.DefaultForageCounts;

        /// <summary>Ingredient type ids used when the recipes cannot be read (food types of the Crafting Core).</summary>
        private static readonly HashSet<int> FallbackFoodIds = new HashSet<int>
        {
            2, 3, 5, 7, 8, 9, 10, 12, 13, 14, 15, 16, 17, 18, 23, 29, 42, 44, 45, 46, 47, 70, 71, 72, 73, 74, 75, 76
        };

        private static int CountOf(int[] need) => need.Length > 1 ? need[1] : 1;

        /// <summary>
        /// Index of the first recipe the held items make, or -1. Counts every ingredient id over all held items
        /// (one item may give several). Recipes that need tools are skipped, because a slime has no tools.
        /// </summary>
        public static int Match(IReadOnlyList<RecipeDef> recipes, IReadOnlyList<int[]> held)
        {
            if (held.Count == 0) return -1;
            var counts = new Dictionary<int, int>();
            foreach (var ids in held)
                foreach (var id in ids)
                    counts[id] = counts.TryGetValue(id, out var n) ? n + 1 : 1;
            for (int i = 0; i < recipes.Count; i++)
            {
                var r = recipes[i];
                if (r.NeedsTools || held.Count < r.Min || held.Count > r.Max) continue;
                bool ok = true;
                foreach (var need in r.Needs)
                {
                    if (need.Length == 0) continue;
                    if (!counts.TryGetValue(need[0], out var have) || have < CountOf(need)) { ok = false; break; }
                }
                if (ok) return i;
            }
            return -1;
        }

        /// <summary>Fallback rule: any 3 or more ingredients make a random dish.</summary>
        public static bool FallbackMatches(int heldCount) => heldCount >= FallbackNeeded;

        public static bool IsFallbackIngredient(IReadOnlyList<int> ids)
        {
            foreach (var id in ids)
                if (FallbackFoodIds.Contains(id)) return true;
            return false;
        }

        /// <summary>The most items a Cooking Slime holds. The largest tool-free recipe size, clamped to 2..4.</summary>
        public static int HeldCap(IReadOnlyList<RecipeDef>? recipes)
        {
            if (recipes == null) return FallbackCap;
            int max = 0;
            foreach (var r in recipes)
                if (!r.NeedsTools && r.Max > max) max = r.Max;
            if (max == 0) return FallbackCap;
            return Math.Max(MinCap, Math.Min(MaxCap, max));
        }

        /// <summary>The "of m" part of the scan text: the smallest recipe size above what it holds, else the cap.</summary>
        public static int Target(IReadOnlyList<RecipeDef>? recipes, int held)
        {
            if (recipes == null) return Math.Max(FallbackNeeded, held);
            int best = int.MaxValue;
            foreach (var r in recipes)
                if (!r.NeedsTools && r.Min > held && r.Min < best) best = r.Min;
            int cap = HeldCap(recipes);
            return best == int.MaxValue ? Math.Max(cap, held) : Math.Min(best, Math.Max(cap, held));
        }

        public const float NoRecipeSeconds = 4f;
        public const string NoRecipeLine = "cooking: no recipe";

        public enum CookResult { Dish, NoRecipe }

        /// <summary>What a cook ends as. A dish only when a recipe (or the fallback) matched and products exist.</summary>
        public static CookResult Outcome(int recipeIndex, bool fallback, int productCount)
            => (recipeIndex >= 0 || fallback) && productCount > 0 ? CookResult.Dish : CookResult.NoRecipe;

        /// <summary>What the slime shows and plays for a result.</summary>
        public struct CookShow
        {
            public bool CookSound;
            public bool Dance;
            public bool NoSound;
            public float SadSeconds;
        }

        public static CookShow Show(CookResult result)
            => result == CookResult.Dish
                ? new CookShow { CookSound = true, Dance = true }
                : new CookShow { NoSound = true, SadSeconds = NoRecipeSeconds };

        public static string ScanLine(int held, int target, bool cooking, bool noRecipe = false)
        {
            if (noRecipe) return NoRecipeLine;
            if (held <= 0) return "";
            return cooking ? "cooking..." : $"cooking: {held} of {target}";
        }

        /// <summary>
        /// Value of one dish: the ingredient values plus a random bonus between the recipe's minimum and
        /// sum x its maximum factor, shared by the dish count. Never below 1. <paramref name="roll01"/> is 0..1.
        /// </summary>
        public static int DishValue(int ingredientSum, int minValue, float maxValue, int quantity, float roll01)
        {
            if (ingredientSum < 0) ingredientSum = 0;
            roll01 = Math.Max(0f, Math.Min(1f, roll01));
            double hi = Math.Max(minValue, ingredientSum * (double)maxValue);
            double bonus = minValue + (hi - minValue) * roll01;
            double total = (ingredientSum + bonus) / Math.Max(1, quantity);
            return Math.Max(1, (int)Math.Round(total));
        }

        /// <summary>True when one id is used by a tool-free recipe.</summary>
        public static bool IsCookingIngredient(IReadOnlyList<int> ids, IReadOnlyList<RecipeDef> recipes)
        {
            foreach (var r in recipes)
            {
                if (r.NeedsTools) continue;
                foreach (var need in r.Needs)
                {
                    if (need.Length == 0) continue;
                    foreach (var id in ids)
                        if (id == need[0]) return true;
                }
            }
            return false;
        }

        public const string CookTip = "Cook: [E]";
        public const string BusyTip = "Busy cooking";

        // ---- Forager ----

        /// <summary>Raw ingredients to bring back for a size stage. Same list rules as the other per-stage settings.</summary>
        public static int ForageCount(string? perStageList, int stage)
        {
            var table = StageBonus.Parse(perStageList, DefaultForageCounts, 0f, 50f);
            var defaults = StageBonus.Parse(DefaultForageCounts, DefaultForageCounts, 0f, 50f);
            return Math.Max(0, (int)Math.Round(StageBonus.ForStage(table, defaults, stage)));
        }

        /// <summary>
        /// Items the forager may bring: scrap with no tool use, with an ingredient id a recipe uses, that is not a dish.
        /// Each entry stands for the first such id (its type).
        /// </summary>
        public static List<ForageItem> ForagePool(IReadOnlyList<ForageCandidate> candidates, IReadOnlyList<RecipeDef> recipes)
        {
            var used = new HashSet<int>();
            foreach (var r in recipes)
                foreach (var need in r.Needs)
                    if (need.Length > 0) used.Add(need[0]);
            var pool = new List<ForageItem>();
            for (int i = 0; i < candidates.Count; i++)
            {
                var c = candidates[i];
                if (!c.IsScrap || c.Tool != -1 || c.IsDish) continue;
                foreach (var id in c.Ids)
                {
                    if (id == 0 || !used.Contains(id)) continue;
                    pool.Add(new ForageItem(i, c.Name, id));
                    break;
                }
            }
            return pool;
        }

        /// <summary>
        /// Pick a type at random, then an item of that type, so a common type does not crowd out the rest.
        /// Returns an index into <paramref name="pool"/>, or -1 for an empty pool. Rolls are any non-negative numbers.
        /// </summary>
        public static int PickForage(IReadOnlyList<ForageItem> pool, int typeRoll, int itemRoll)
        {
            if (pool.Count == 0) return -1;
            var types = new List<int>();
            foreach (var p in pool)
                if (!types.Contains(p.Type)) types.Add(p.Type);
            int type = types[Math.Abs(typeRoll % types.Count)];
            var ofType = new List<int>();
            for (int i = 0; i < pool.Count; i++)
                if (pool[i].Type == type) ofType.Add(i);
            return ofType[Math.Abs(itemRoll % ofType.Count)];
        }
    }
}
