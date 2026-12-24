using System;
using System.Collections.Generic;
using System.Text;

namespace GoodForBusiness.Logic
{
    /// <summary>The four config lists that decide whether an item is food.</summary>
    public sealed class FoodLists
    {
        public string[] FoodNames { get; }
        public string[] DawnTags { get; }
        public string[] LllTags { get; }
        public string[] NotFoodNames { get; }

        public FoodLists(string foodNames, string dawnTags, string lllTags, string notFoodNames)
        {
            FoodNames = FoodRules.ParseNames(foodNames);
            DawnTags = FoodRules.ParseTags(dawnTags);
            LllTags = FoodRules.ParseTags(lllTags);
            NotFoodNames = FoodRules.ParseNames(notFoodNames);
        }

        public static FoodLists Defaults()
            => new FoodLists(FoodRules.DefaultFoodNames, FoodRules.DefaultDawnTags, FoodRules.DefaultLllTags, FoodRules.DefaultNotFoodNames);
    }

    /// <summary>Decides whether an item is food and how much it feeds. Pure logic.</summary>
    public static class FoodRules
    {
        public const string DefaultFoodNames =
            "apple, banana, candy, cookies, pickles, cheese, coconut, grape, mango, papaya, pumpkin, watermelon, corn, meat, clam, soda, "
            + "bread, baguette, flour, jam, honey jar, milk, egg carton, cooking oil, carrots, potato, wheat bundle, garlic, onion, tomato, "
            + "burstberry, anglowberry, mandrake, stew, soup, fruit tart, burger, slider, bruschetta, skewer, fish sticks, meatloaf, juice, "
            + "smoothie, popsicle, wine, cider, beer, vodka, mead, mossy squirt, muddy pleader, twilight scribbler, big bibbler, lockjaw, mauler";
        public const string DefaultDawnTags = "food";
        public const string DefaultLllTags = "food";
        public const string DefaultNeverEatNames = "Apparatus, Shopping Cart, Belt bag, Utility Belt, Key";
        public const string DefaultNotFoodNames =
            "seed, fishing pole, hive frame, queen, beeswax, fertilizer, bait, candle, keg, pacifier";

        /// <summary>Lower case, letters and digits only.</summary>
        public static string Normalise(string? text)
        {
            if (string.IsNullOrEmpty(text)) return "";
            var sb = new StringBuilder(text!.Length);
            foreach (char c in text)
            {
                char l = char.ToLowerInvariant(c);
                if ((l >= 'a' && l <= 'z') || (l >= '0' && l <= '9')) sb.Append(l);
            }
            return sb.ToString();
        }

        public static string[] ParseNames(string? text)
        {
            var list = new List<string>();
            if (text == null) return list.ToArray();
            foreach (var part in text.Split(','))
            {
                var n = Normalise(part);
                if (n.Length > 0) list.Add(n);
            }
            return list.ToArray();
        }

        public static string[] ParseTags(string? text)
        {
            var list = new List<string>();
            if (text == null) return list.ToArray();
            foreach (var part in text.Split(','))
            {
                var t = part.Trim().ToLowerInvariant();
                if (t.Length > 0) list.Add(t);
            }
            return list.ToArray();
        }

        /// <summary>True when any normalised name contains any entry.</summary>
        public static bool NameMatches(string[] entries, params string?[] names)
        {
            foreach (var raw in names)
            {
                var n = Normalise(raw);
                if (n.Length == 0) continue;
                foreach (var e in entries)
                    if (e.Length > 0 && n.Contains(e)) return true;
            }
            return false;
        }

        /// <summary>Item tags are "namespace:key". A config entry with a colon needs an exact match. A bare entry matches the key in any namespace.</summary>
        public static bool DawnTagMatches(string[] configTags, IEnumerable<string>? itemTags)
        {
            if (itemTags == null) return false;
            foreach (var tag in itemTags)
            {
                var t = tag.Trim().ToLowerInvariant();
                int colon = t.IndexOf(':');
                string key = colon >= 0 ? t.Substring(colon + 1) : t;
                foreach (var c in configTags)
                {
                    if (c.Contains(":") ? c == t : c == key) return true;
                }
            }
            return false;
        }

        public static bool LllTagMatches(string[] configTags, IEnumerable<string>? itemTags)
        {
            if (itemTags == null) return false;
            foreach (var tag in itemTags)
            {
                var t = tag.Trim().ToLowerInvariant();
                foreach (var c in configTags) if (c == t) return true;
            }
            return false;
        }

        public static bool IsFood(string? itemName, string? prefabName, IEnumerable<string>? dawnTags, IEnumerable<string>? lllTags, FoodLists lists)
        {
            if (NameMatches(lists.NotFoodNames, itemName, prefabName)) return false;
            return NameMatches(lists.FoodNames, itemName, prefabName)
                || DawnTagMatches(lists.DawnTags, dawnTags)
                || LllTagMatches(lists.LllTags, lllTags);
        }

        /// <summary>Growth added for one feed. A multiplier below 1 counts as 1. Clamped at int.MaxValue.</summary>
        public static int FedAmount(int scrapValue, bool isFood, int multiplier)
        {
            if (scrapValue <= 0) return 0;
            if (!isFood || multiplier <= 1) return scrapValue;
            long total = (long)scrapValue * multiplier;
            return total > int.MaxValue ? int.MaxValue : (int)total;
        }

        public static bool BonusApplies(bool isFood, int multiplier) => isFood && multiplier > 1;
    }
}
