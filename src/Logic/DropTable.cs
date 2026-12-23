using System;
using System.Collections.Generic;
using Newtonsoft.Json;
using Newtonsoft.Json.Linq;

namespace GoodForBusiness.Logic
{
    public sealed class DropEntry
    {
        public string Item { get; }
        public int Weight { get; }

        public DropEntry(string item, int weight)
        {
            Item = item;
            Weight = weight;
        }
    }

    /// <summary>Parses and rolls the equipment slime drop table. No game types.</summary>
    public static class DropTable
    {
        public const string DefaultJson =
            "[{\"item\":\"Flashlight\",\"weight\":10},{\"item\":\"Shovel\",\"weight\":10},{\"item\":\"StunGrenade\",\"weight\":5},{\"item\":\"ProbeScanner\",\"weight\":5}]";

        public static IReadOnlyList<DropEntry> Default { get; } = new[]
        {
            new DropEntry("Flashlight", 10),
            new DropEntry("Shovel", 10),
            new DropEntry("StunGrenade", 5),
            new DropEntry("ProbeScanner", 5),
        };

        public static bool TryParse(string? json, out IReadOnlyList<DropEntry> entries)
        {
            entries = Array.Empty<DropEntry>();
            if (string.IsNullOrWhiteSpace(json))
                return false;

            try
            {
                if (!(JToken.Parse(json) is JArray array) || array.Count == 0)
                    return false;

                var result = new List<DropEntry>();
                foreach (var element in array)
                {
                    if (!(element is JObject obj))
                        return false;

                    var item = obj["item"];
                    if (item == null || item.Type != JTokenType.String)
                        return false;
                    var name = item.Value<string>();
                    if (string.IsNullOrWhiteSpace(name))
                        return false;

                    var weight = obj["weight"];
                    if (weight == null || weight.Type != JTokenType.Integer)
                        return false;
                    long w;
                    try { w = weight.Value<long>(); }
                    catch (OverflowException) { return false; }
                    if (w <= 0 || w > int.MaxValue)
                        return false;

                    result.Add(new DropEntry(name!, (int)w));
                }

                entries = result;
                return true;
            }
            catch (JsonException)
            {
                return false;
            }
        }

        public static IReadOnlyList<DropEntry> ParseOrDefault(string? json)
        {
            return TryParse(json, out var entries) ? entries : Default;
        }

        /// <summary>
        /// Weighted pick. <paramref name="nextInt"/>(n) must return a value in [0, n).
        /// Entries with weight 0 or less are never picked. Returns null if nothing can be picked.
        /// </summary>
        public static string? Pick(IReadOnlyList<DropEntry> entries, Func<int, int> nextInt)
        {
            long total = 0;
            foreach (var e in entries)
            {
                if (e.Weight > 0) total += e.Weight;
            }
            if (total <= 0)
                return null;
            if (total > int.MaxValue) total = int.MaxValue;

            int roll = nextInt((int)total);
            long cumulative = 0;
            foreach (var e in entries)
            {
                if (e.Weight <= 0) continue;
                cumulative += e.Weight;
                if (roll < cumulative)
                    return e.Item;
            }
            return null;
        }
    }
}
