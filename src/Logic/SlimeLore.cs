using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Text.RegularExpressions;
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
        /// <summary>The kind word a player types after <c>slime</c>.</summary>
        public string Keyword { get; }
        /// <summary>Text parts. A <c>{Key}</c> is a number that comes from the live config.</summary>
        public string Baby { get; }
        public string Grown { get; }
        public string TooBig { get; }

        /// <summary>The terminal text with the default numbers.</summary>
        public string Text() => Text(SlimeLore.Defaults);

        /// <summary>The terminal text. Numbers come from <paramref name="values"/>, else from the defaults.</summary>
        public string Text(IReadOnlyDictionary<string, string> values)
            => Title + "\n\n" + SlimeLore.Fill("Baby: " + Baby + "\n\nGrown: " + Grown + "\n\nToo big: " + TooBig, values) + "\n\n";
    }

    /// <summary>One data row per kind. A new kind adds one row and, for a new number, one default.</summary>
    public static class SlimeLore
    {
        public const string ListKeyword = "slimes";
        public const int MaxWords = 120;

        /// <summary>Every <c>{Key}</c> a row may use, with its default text.</summary>
        public static readonly IReadOnlyDictionary<string, string> Defaults = new Dictionary<string, string>
        {
            ["EquipmentCost"] = "300", ["BeeLoverCost"] = "400", ["LanternCost"] = "300", ["ScoutCost"] = "300",
            ["MedicCost"] = "300", ["SlimeBiteHeal"] = "3", ["ProspectorCost"] = "300", ["BatteryCost"] = "300",
            ["RescueCost"] = "300", ["PorterCost"] = "300", ["ScavengerCost"] = "300", ["CasinoCost"] = "300", ["DistractionCost"] = "300", ["CookingCost"] = "300", ["NoticeMeters"] = "40", ["ForagerCost"] = "300", ["ForageRangeMeters"] = "60", ["ForageRangeMetersTooBig"] = "120",
            ["DoorLimitStage"] = "2", ["TripSeconds"] = "60", ["BeehiveValue"] = "175",
            ["GrownLightMeters"] = "30", ["SearchlightMeters"] = "60", ["ScoutWaitSeconds"] = "30",
            ["BiteHeal"] = "20", ["BananaCalmSeconds"] = "90", ["BananaPeaceMeters"] = "30",
            ["RescueSeconds"] = "8", ["DigestSeconds"] = "120", ["HaulRangeMeters"] = "60", ["FacilityHaulMeters"] = "120",
            ["ReachSeconds"] = "20", ["RodRangeMeters"] = "25", ["PickupMeters"] = "8",
        };

        public static readonly IReadOnlyList<SlimeLoreEntry> All = new[]
        {
            new SlimeLoreEntry(SlimeType.Equipment, "EQUIPMENT SLIME", "equipment",
                "Blue, and hungry. It eats scrap and gives nothing back until it has had {EquipmentCost}.",
                "Each day we land on a moon it spits out one item from the store. Feed it more and the items get pricier.",
                "Past size {DoorLimitStage} it does not fit the door. It keeps its daily gift and drops it beside itself on the deck. It looks sad only while it floats outside the ship, in orbit or above the roof with no place to land. It is excited on the way down and lands on a moon with a happy little dance."),
            new SlimeLoreEntry(SlimeType.BeeLover, "BEE LOVER SLIME", "beelover",
                "Yellow and black, smells of honey. Feed it {BeeLoverCost} and it grows.",
                "Once a day it leaves for {TripSeconds} seconds. If a hive is still on the moon, it brings it back as a Slimed Beehive worth {BeehiveValue}. Do not ask how. A bigger one makes a pricier hive.",
                "One trip takes every free hive on the moon, one Slimed Beehive each. No hives, no work, and it sulks."),
            new SlimeLoreEntry(SlimeType.Lantern, "LANTERN SLIME", "lantern",
                "Amber, with a faint glow. Grows with {LanternCost}.",
                "It walks into the facility and lights about {GrownLightMeters} m around it. Bigger means brighter.",
                "Too big for the door, so it stays near the ship. While we are landed it sends a beam of light straight up, so you can find the ship from anywhere. Its thin red searchlight marks the monster closest to the ship, within {SearchlightMeters} m, and the doors glow warm."),
            new SlimeLoreEntry(SlimeType.Scout, "SCOUT SLIME", "scout",
                "Mint green and nosy. Grows with {ScoutCost}.",
                "It walks the facility to the main entrance and waits {ScoutWaitSeconds} seconds. Follow it out. Bigger means faster.",
                "It cannot go in. It sheds mint-green motes from the deck toward the facility, and a trail inside runs to the main entrance. Follow the motes home."),
            new SlimeLoreEntry(SlimeType.Medic, "MEDIC SLIME", "medic",
                "It looks like a cake. It is not a cake. Grows with {MedicCost}.",
                "Hurt? Press E on it with empty hands. One bite heals {BiteHeal} health and the Medic shrinks a little. It regrows on a moon. Bigger means more bites.",
                "Same bites, more of them. Other hurt slimes (not Medics) nibble it too, {SlimeBiteHeal} health a bite, and dance. It will not fit the door."),
            new SlimeLoreEntry(SlimeType.Prospector, "PROSPECTOR SLIME", "prospector",
                "A pup that sniffs at everything. Feed it {ProspectorCost} and it learns to find more scrap.",
                "It follows its nose into the facility. It stops in the nearest room that still holds scrap nobody has touched, and waits for you to follow.",
                "Too big for the ship, and good at the Company desk. Sell enough, and it will give one thing back."),
            new SlimeLoreEntry(SlimeType.Battery, "BATTERY SLIME", "battery",
                "A yellow-green jelly with a bright core. The core dims as the charge drops. Grows with {BatteryCost}.",
                "Hold a flashlight or other battery item and press E on it. The slime gives the item its charge. The charge grows back over a day on a moon. It waits inside the facility.",
                "A lightning rod. In a storm, strikes that would land within {RodRangeMeters} m of it hit the slime. It takes no damage and its charge becomes full."),
            new SlimeLoreEntry(SlimeType.Rescue, "RESCUE SLIME", "rescue",
                "A pale jelly with a dark stripe, like a thread of silk. Grows with {RescueCost}. Needs Hung to Dry.",
                "It hops to a teammate who is wrapped in web or hung up, waits beside them, and cuts them down after {RescueSeconds} seconds. It will not walk toward a spider that is too close.",
                "No friend of spiders. It eats a spider that attacks it or comes close, digests for {DigestSeconds} seconds, then spits out a Silk Bundle to sell."),
            new SlimeLoreEntry(SlimeType.Porter, "PORTER SLIME", "porter",
                "Tan, with a dark strap and a handle on top. Grows with {PorterCost}.",
                "It carries items to the ship: scrap lying within {PickupMeters} m of the main entrance, and the dropship delivery. Bigger means more items per trip.",
                "It carries more, and drops it beside the ship door because it cannot enter. It eats a trap safely. A grown one refuses a trapped delivery."),
            new SlimeLoreEntry(SlimeType.Scavenger, "SCAVENGER SLIME", "scavenger",
                "A dull bone-white jelly, with a bone or two inside. Grows with {ScavengerCost}. Needs Sell Bodies.",
                "While the ship is landed, it hauls dead monster bodies and Dead Slimes within {HaulRangeMeters} m to the floor by the door. With none outside, it goes into the facility for one, up to {FacilityHaulMeters} m from the door. The body can be sold. It turns back for live monsters.",
                "It brings back the fallen: the body and the items a dead crewmate held. For a death inside it waits at the main entrance and reaches in for {ReachSeconds} seconds."),
            new SlimeLoreEntry(SlimeType.Casino, "CASINO SLIME", "casino",
                "A deep-red jelly with white bands round it, like a poker chip. Grows with {CasinoCost}. Needs Lethal Casino.",
                "It loves a loser. Feed it an item worth 0, such as a busted casino item, or a key, and it takes a random amount of food instead. The tip reads \"I'm feeling lucky!\". A store tool is still refused.",
                "Lucky chips. Each time the ship lands at the Company, it spits out a bag of the casino's own chips, worth a random amount. The chips sell, or play at the casino like chips from the ATM."),
            new SlimeLoreEntry(SlimeType.Distraction, "DISTRACTION SLIME", "distraction",
                "Hazard orange with a bright cyan band, and loud on purpose. Grows with {DistractionCost}.",
                "While the ship is landed, a monster that attacks slimes within {NoticeMeters} m of the crew sends it out. It sings, hops away from the crew, and the monster follows. It might not come back.",
                "Too big to be eaten. Monsters that grab it find it inedible and put it down again."),
            new SlimeLoreEntry(SlimeType.Forager, "FORAGER SLIME", "forager",
                "A moss-green jelly with leaves and berries floating inside. Grows with {ForagerCost}.",
                "While the ship is landed, it fetches loose items from the ground within {ForageRangeMeters} m of the ship, one at a time, and drops them on the ship floor by the door. It leaves what a player held and the dropship brought.",
                "It reaches {ForageRangeMetersTooBig} m and carries several items a trip. It spits them through the ship doorway."),
            new SlimeLoreEntry(SlimeType.Cooking, "COOKING SLIME", "cooking",
                "A purple jelly with a cook's hat. Grows with {CookingCost}. Needs Farming and Cooking.",
                "A living crockpot. Feed it ingredients and it holds them without growing. When they make a Crockpot recipe, it cooks for ten seconds and spits out the dish. Other items still feed it.",
                "It forages. On each landing on a moon, not the Company, it brings back raw ingredients and drops them beside itself. A bigger one brings more."),
        };

        public static SlimeLoreEntry? Find(string keyword)
        {
            foreach (var e in All)
                if (string.Equals(e.Keyword, keyword, StringComparison.OrdinalIgnoreCase)) return e;
            return null;
        }

        public static SlimeLoreEntry? ForKind(SlimeType kind) => All.FirstOrDefault(e => e.Kind == kind);

        private static readonly Regex Slot = new Regex(@"\{(\w+)\}", RegexOptions.Compiled);

        /// <summary>The <c>{Key}</c> names a text uses.</summary>
        public static IEnumerable<string> KeysIn(string text) => Slot.Matches(text).Cast<Match>().Select(m => m.Groups[1].Value);

        /// <summary>Replace each <c>{Key}</c> with its live value, else its default. An unknown key stays as written.</summary>
        public static string Fill(string text, IReadOnlyDictionary<string, string>? values)
            => Slot.Replace(text, m =>
            {
                var key = m.Groups[1].Value;
                if (values != null && values.TryGetValue(key, out var v)) return v;
                return Defaults.TryGetValue(key, out var d) ? d : m.Value;
            });

        /// <summary>True when the typed line is the roster command. Case and extra spaces do not matter.</summary>
        public static bool IsRosterCommand(string? typed) => SlimeRoster.ParsePage(typed) != null;

        public static string LockedText(SlimeLoreEntry entry)
            => entry.Title + "\n\nNo data on this slime yet. Scan one, baby or grown.\n\n";

        /// <summary>The page for the <c>slimes</c> command.</summary>
        public static string ListText(IEnumerable<SlimeLoreEntry> rows, Func<SlimeLoreEntry, bool> isScanned)
        {
            var sb = new StringBuilder("SLIME FIELD NOTES\n\nScan a slime, baby or grown, to open its entry. Type slime <kind>, for example slime medic. Fall onto a grown slime and you bounce off it. No fall damage. For far trips a grown slime squeezes down, goes boing and flies there in one big jump.\n\n");
            sb.Append("> SLIMES LIST  see your crew's slimes\n");
            foreach (var e in rows)
                sb.Append("> ").Append(SlimeCommand.For(e).ToUpperInvariant()).Append(isScanned(e) ? "" : "  [no data]").Append('\n');
            return sb.Append('\n').ToString();
        }

        public static int WordCount(string text) => text.Split(new[] { ' ', '\n', '\t' }, StringSplitOptions.RemoveEmptyEntries).Length;

        /// <summary>The saved scans: kind names, comma separated.</summary>
        public static string WriteScans(IEnumerable<SlimeType> kinds) => string.Join(",", kinds.Distinct().Select(k => k.ToString()));

        public static List<SlimeType> ReadScans(string? text)
        {
            var list = new List<SlimeType>();
            if (string.IsNullOrWhiteSpace(text)) return list;
            foreach (var part in text!.Split(','))
                if (Enum.TryParse<SlimeType>(part.Trim(), true, out var k) && Enum.IsDefined(typeof(SlimeType), k) && !list.Contains(k)) list.Add(k);
            return list;
        }
    }
}
