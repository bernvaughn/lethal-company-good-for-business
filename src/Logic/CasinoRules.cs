using System;
using System.Collections.Generic;
using GoodForBusiness.Core;

namespace GoodForBusiness.Logic
{
    /// <summary>Pure rules for the Casino Slime: value ranges per size stage, the lucky feed and the key rule. No game types.</summary>
    public static class CasinoRules
    {
        public const string DefaultFeedRanges = "10-40,20-60,30-80,40-100";
        public const string DefaultChipRanges = "0-0,0-0,50-150,100-300";
        public const int ValueCap = 10000;
        public const string KeyEntry = "key";
        public const string LuckyTip = "I'm feeling lucky! (feed): Hold [E]";
        public const string LuckyScanBaby = "Lucky feeds start when grown";
        public const string LuckyScanGrown = "Lucky feed: key or worthless";
        public const string LuckyScanGrownNoKeys = "Lucky feed: worthless item";
        public const string LuckyScanTooBig = "Lucky feed + Company chips";
        public const string ChipsScanTooBig = "Spits chips at the Company";

        /// <summary>
        /// The Casino line of the scan tag for one stage. Empty when there is nothing true to say.
        /// A baby says when lucky feeds start. A grown slime says what to feed. A too-big slime says it still takes a lucky feed and spits chips at the Company.
        /// </summary>
        public static string LuckyScanLine(bool grown, bool tooBig, bool paysChips, bool eatsKeys, bool spitsChips)
        {
            string feed = eatsKeys ? LuckyScanGrown : LuckyScanGrownNoKeys;
            if (!grown) return paysChips ? LuckyScanBaby : "";
            if (!tooBig) return paysChips ? feed : "";
            if (paysChips) return spitsChips ? LuckyScanTooBig : feed;
            return spitsChips ? ChipsScanTooBig : "";
        }

        public static string LuckyReason(SlimeType kind, bool grown, FeedVerdict verdict, bool shown)
        {
            if (shown) return "shown";
            if (kind != SlimeType.Casino) return "hidden (other kind)";
            if (!grown) return "hidden (baby)";
            if (verdict != FeedVerdict.Ok) return $"hidden ({verdict})";
            return "hidden (needs a key or scrap worth 0)";
        }

        private static int Clamp(int v) => v < 0 ? 0 : v > ValueCap ? ValueCap : v;

        /// <summary>Reads "a-b" or one number. Null for bad text. A reversed pair swaps. Both ends clamp to 0..10000.</summary>
        public static (int Min, int Max)? ParseOne(string? text)
        {
            if (text == null) return null;
            var t = text.Trim();
            if (t.Length == 0) return null;
            var parts = t.Split('-');
            if (parts.Length == 1 && int.TryParse(parts[0].Trim(), out int one)) return (Clamp(one), Clamp(one));
            if (parts.Length == 2 && int.TryParse(parts[0].Trim(), out int a) && int.TryParse(parts[1].Trim(), out int b))
            {
                if (a > b) { int s = a; a = b; b = s; }
                return (Clamp(a), Clamp(b));
            }
            return null;
        }

        /// <summary>
        /// One range per stage. A bad entry takes that stage's default. A short list takes the defaults for the missing stages.
        /// Parsed from comma-separated "min-max" text.
        /// </summary>
        public static (int Min, int Max)[] ParseRanges(string? text, string defaultText)
        {
            var defaults = ParseDefaults(defaultText);
            var parts = text == null ? new string[0] : text.Split(',');
            var result = new (int Min, int Max)[defaults.Length];
            for (int i = 0; i < result.Length; i++)
                result[i] = i < parts.Length ? ParseOne(parts[i]) ?? defaults[i] : defaults[i];
            // A longer list keeps its extra entries.
            if (parts.Length > result.Length)
            {
                var list = new List<(int Min, int Max)>(result);
                for (int i = result.Length; i < parts.Length; i++)
                    list.Add(ParseOne(parts[i]) ?? defaults[defaults.Length - 1]);
                return list.ToArray();
            }
            return result;
        }

        private static (int Min, int Max)[] ParseDefaults(string defaultText)
        {
            var parts = defaultText.Split(',');
            var r = new (int Min, int Max)[parts.Length];
            for (int i = 0; i < parts.Length; i++) r[i] = ParseOne(parts[i]) ?? (0, 0);
            return r;
        }

        /// <summary>The range for a size stage. A stage past the list uses the last entry. A stage below 0 uses the first.</summary>
        public static (int Min, int Max) RangeFor((int Min, int Max)[] ranges, int stage)
        {
            if (ranges == null || ranges.Length == 0) return (0, 0);
            int s = Math.Max(0, Math.Min(stage, ranges.Length - 1));
            return ranges[s];
        }

        /// <summary>The value for a roll in 0..1.</summary>
        public static int Roll((int Min, int Max) range, double roll)
        {
            if (double.IsNaN(roll) || roll < 0) roll = 0;
            if (roll > 1) roll = 1;
            return Clamp(range.Min + (int)Math.Round((range.Max - range.Min) * roll));
        }

        /// <summary>
        /// True when a Casino Slime that is fed this item gets a random amount. Only a grown Casino Slime does.
        /// The item must be worth 0: scrap with no value, or a key. A store tool is not scrap, so it still feeds 0.
        /// </summary>
        public static bool IsLucky(SlimeType kind, bool grown, bool isScrap, int scrapValue, bool isKey)
            => kind == SlimeType.Casino && grown && (isKey || (isScrap && scrapValue <= 0));

        /// <summary>The never-eat entries for a slime. A Casino Slime that eats keys drops the key entry.</summary>
        public static string[] NeverEatEntries(string[] entries, bool casino, bool eatsKeys)
        {
            if (entries == null) return new string[0];
            if (!casino || !eatsKeys) return entries;
            var list = new List<string>();
            foreach (var e in entries) if (e != KeyEntry) list.Add(e);
            return list.ToArray();
        }
    }
}
