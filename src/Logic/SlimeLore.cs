using System.Collections.Generic;
using GoodForBusiness.Core;

namespace GoodForBusiness.Logic
{
    public sealed class SlimeLoreEntry
    {
        public SlimeLoreEntry(SlimeType kind, string title, string keyword, string baby, string grown, string tooBig)
        {
            Kind = kind; Title = title; Keyword = keyword; Baby = baby; Grown = grown; TooBig = tooBig;
        }

        public SlimeType Kind { get; }
        public string Title { get; }
        /// <summary>The word a player types at the terminal.</summary>
        public string Keyword { get; }
        public string Baby { get; }
        public string Grown { get; }
        public string TooBig { get; }

        /// <summary>The terminal text. Lines are short.</summary>
        public string Text()
            => Title + "\n\n" + "Baby: " + Baby + "\n\n" + "Grown: " + Grown + "\n\n" + "Too big: " + TooBig + "\n\n";
    }

    /// <summary>One data row per kind. One data row per kind that has lore. Other kinds add a row.</summary>
    public static class SlimeLore
    {
        public static readonly IReadOnlyList<SlimeLoreEntry> All = new[]
        {
            new SlimeLoreEntry(SlimeType.Casino, "CASINO SLIME", "casino",
                "A deep-red jelly with white bands round it, like a poker chip.",
                "It loves a loser. Feed it an item worth 0, such as a busted item from the casino, or a key, and it takes a random amount of food instead. The held item shows \"(lucky)\". Needs the mod Lethal Casino.",
                "Lucky chips. Each time the ship lands at the Company, it spits out a bag of the casino's own chips, worth a random amount. The chips sell, or play at the casino like chips from the ATM."),
            new SlimeLoreEntry(SlimeType.Scavenger, "SCAVENGER SLIME", "scavenger",
                "A dull bone-white jelly, grey-green at the edges. A bone or two float inside it.",
                "While the ship is landed, it hops out to a dead monster body near the ship, takes it in and carries it back to the floor by the door. The body can be sold. It turns back for live monsters.",
                "It brings back the fallen. When a crewmate dies it fetches the body and the items they held, and sets them on the deck. For a death inside the facility it waits at the main entrance and reaches in with a long tendril. Needs the mod Sell Bodies."),
            new SlimeLoreEntry(SlimeType.Battery, "BATTERY SLIME", "battery",
                "A yellow-green jelly with a bright core. The core dims as the charge drops.",
                "Hold a flashlight or other battery item and press the interact key on it. The slime gives the item its charge. The charge grows back over a day on a moon. It walks into the facility and waits there, so the crew can charge deep in a run.",
                "A lightning rod. In a storm, strikes that would land near it hit the slime. It takes no damage and its charge becomes full."),
            new SlimeLoreEntry(SlimeType.Rescue, "RESCUE SLIME", "rescue",
                "A pale jelly with a dark stripe, like a thread of silk. It needs the mod Hung to Dry.",
                "It hops to a teammate who is wrapped in web or hung up, waits beside them, and cuts them down. It will not walk toward a spider that is too close.",
                "Too big for the ship, and no friend of spiders. It eats a spider that attacks it or comes close, digests for a while, then spits out a Silk Bundle to sell."),
        };

        public static SlimeLoreEntry? Find(string keyword)
        {
            foreach (var e in All)
                if (string.Equals(e.Keyword, keyword, System.StringComparison.OrdinalIgnoreCase)) return e;
            return null;
        }
    }
}
