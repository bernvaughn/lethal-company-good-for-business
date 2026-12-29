using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Text;

namespace GoodForBusiness.Logic
{
    /// <summary>What a typed line about the store egg asks for.</summary>
    public enum EggCommandKind { Buy, Info }

    public readonly struct EggCommand
    {
        public EggCommand(EggCommandKind kind, int amount) { Kind = kind; Amount = amount; }
        public EggCommandKind Kind { get; }
        public int Amount { get; }
    }

    /// <summary>The Slime Egg in the Company store. Pure rules, no game types.</summary>
    public static class SlimeEggStore
    {
        public const int MaxAmount = 10;
        /// <summary>The noun LethalLib adds to <c>buy</c> and <c>info</c> for the egg (the item name, lower case, spaces to dashes).</summary>
        public const string Noun = "slime-egg";

        /// <summary>True when the egg goes in the store: the setting is on and at least one kind can hatch.</summary>
        public static bool Listed(bool soldInStore, int hatchableKinds) => soldInStore && hatchableKinds > 0;

        public static int Price(int configured)
            => Math.Max(ConfigRules.StorePriceMin, Math.Min(ConfigRules.StorePriceMax, configured));

        public static string InfoText(int value)
            => "A slime egg. It hatches into a baby slime on the ship when the crew meets the quota. "
             + "The kind is random. Hold an item, look at the slime, and press E to feed it scrap so it grows.\n\n"
             + "It sells for about $" + value.ToString(CultureInfo.InvariantCulture) + " as scrap.\n\n";

        /// <summary>The scrap value of a bought egg: the same formula the game uses for a found one.</summary>
        public static int BoughtValue(int raw, float multiplier)
        {
            int v = (int)(raw * multiplier);
            return v < 1 ? 1 : v;
        }

        /// <summary>Reads <c>buy slime egg [n]</c>, <c>buy slimeegg</c>, <c>buy slime-egg</c>, <c>slime egg [n]</c> and <c>info slime egg</c>. Null for any other line.</summary>
        public static EggCommand? ParseCommand(string? typed)
        {
            if (string.IsNullOrWhiteSpace(typed)) return null;
            var clean = new StringBuilder();
            foreach (var c in typed!.ToLowerInvariant())
                clean.Append(char.IsLetterOrDigit(c) || char.IsWhiteSpace(c) ? c : ' ');
            var words = clean.ToString().Split(new[] { ' ', '\t', '\n', '\r' }, StringSplitOptions.RemoveEmptyEntries).ToList();
            if (words.Count == 0) return null;
            var kind = EggCommandKind.Buy;
            if (words[0] == "info") { kind = EggCommandKind.Info; words.RemoveAt(0); }
            else if (words[0] == "buy") words.RemoveAt(0);
            if (words.Count == 0) return null;
            if (words[0] == "slimeegg") words.RemoveAt(0);
            else if (words.Count >= 2 && words[0] == "slime" && (words[1] == "egg" || words[1] == "eggs")) words.RemoveRange(0, 2);
            else return null;
            int amount = 1;
            if (words.Count > 1) return null;
            if (words.Count == 1)
            {
                if (kind == EggCommandKind.Info || !int.TryParse(words[0], NumberStyles.None, CultureInfo.InvariantCulture, out amount)) return null;
            }
            amount = Math.Max(1, Math.Min(MaxAmount, amount));
            return new EggCommand(kind, amount);
        }
    }
}
