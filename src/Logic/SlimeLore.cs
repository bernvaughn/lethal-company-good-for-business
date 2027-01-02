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
        public SlimeLoreEntry(SlimeType kind, string title, string keyword, string baby, string grown, string tooBig, string hatched = "")
        {
            Hatched = hatched; Kind = kind; Title = title; Keyword = keyword; Baby = baby; Grown = grown; TooBig = tooBig;
        }

        public SlimeType Kind { get; }
        /// <summary>One short line for the hatch tip. No <c>{Key}</c>.</summary>
        public string Hatched { get; }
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
        public string Text(IReadOnlyDictionary<string, string> values, bool classic = false)
            => Title + "\n\n" + SlimeLore.Fill("Baby: " + (classic && SlimeLore.ClassicBaby.TryGetValue(Kind, out var old) ? old : Baby) + "\n\nGrown: " + Grown + "\n\nToo big: " + TooBig, values) + "\n\n";
    }

    /// <summary>One data row per kind. A new kind adds one row and, for a new number, one default.</summary>
    public static class SlimeLore
    {
        public const string ListKeyword = "slimes";
        /// <summary>Every <c>{Key}</c> a row may use, with its default text.</summary>
        public static readonly IReadOnlyDictionary<string, string> Defaults = new Dictionary<string, string>
        {
            ["EquipmentCost"] = "100", ["BeeLoverCost"] = "100", ["LanternCost"] = "100", ["ScoutCost"] = "100",
            ["MedicCost"] = "100", ["MedicHurt"] = "50", ["SlimeBiteHeal"] = "3",
            ["RescueCost"] = "100", ["PorterCost"] = "100", ["ScavengerCost"] = "100", ["CasinoCost"] = "100", ["DistractionCost"] = "100", ["CookingCost"] = "100", ["NoticeMeters"] = "40", ["ForagerCost"] = "100", ["ForageRangeMeters"] = "350", ["ForageRangeMetersTooBig"] = "500",
            ["DoorLimitStage"] = "2", ["TripSeconds"] = "60", ["BeehiveValue"] = "175",
            ["GrownLightMeters"] = "30", ["SearchlightMeters"] = "60", ["ScoutWaitSeconds"] = "30",
            ["BiteHeal"] = "20",
            ["RescueSeconds"] = "8", ["DigestSeconds"] = "120", ["HaulRangeMeters"] = "350", ["HaulRangeMetersTooBig"] = "500", ["FacilityHaulMeters"] = "120",
            ["ReachSeconds"] = "20", ["PickupMeters"] = "8",
        };

        public static readonly IReadOnlyList<SlimeLoreEntry> All = new[]
        {
            new SlimeLoreEntry(SlimeType.Equipment, "EQUIPMENT SLIME", "equipment",
                "Blue, in a navy courier cap, and hungry. It eats scrap and gives nothing back until it has had {EquipmentCost}.",
                "Each day we land on a moon it spits out one item from the store. Feed it more and the items get pricier.",
                "Past size {DoorLimitStage} it does not fit the door. It keeps its daily gift and drops it beside itself on the deck. It looks sad only while it floats outside the ship, in orbit or above the roof with no place to land. It is excited on the way down and lands on a moon with a happy little dance.",
                "It spits out store items."),
            new SlimeLoreEntry(SlimeType.BeeLover, "BEE LOVER SLIME", "beelover",
                "Yellow with black stripes, feelers and little wings. Smells of honey. Feed it {BeeLoverCost} and it grows.",
                "Once a day it leaves for {TripSeconds} seconds. If a hive is still on the moon, it brings it back as a Slimed Beehive worth {BeehiveValue}. Do not ask how. A bigger one makes a pricier hive.",
                "One trip takes every free hive on the moon, one Slimed Beehive each. No hives, no work, and it sulks.",
                "It fetches beehives."),
            new SlimeLoreEntry(SlimeType.Lantern, "LANTERN SLIME", "lantern",
                "Amber, with a faint glow, in a dark iron cage. Grows with {LanternCost}.",
                "It walks into the facility and lights about {GrownLightMeters} m around it. Bigger means brighter.",
                "Too big for the door, so it stays near the ship. While we are landed it sends a beam of light straight up, so you can find the ship from anywhere. Its thin red searchlight marks the monster closest to the ship, within {SearchlightMeters} m, and the doors glow warm.",
                "It lights the way."),
            new SlimeLoreEntry(SlimeType.Scout, "SCOUT SLIME", "scout",
                "Mint green, in a tan ranger hat, and nosy. Grows with {ScoutCost}.",
                "It goes in by a fire exit and walks to the main entrance, then waits {ScoutWaitSeconds} seconds. It opens locked doors and picks up keys on the way, and drops the keys on the ship floor when it comes home. Bigger means faster.",
                "It cannot go in. It sheds mint-green motes from the deck toward the facility, and a trail inside runs to the main entrance. Follow the motes home.",
                "It shows the way out."),
            new SlimeLoreEntry(SlimeType.Medic, "MEDIC SLIME", "medic",
                "It looks like a party cake, cherry and sprinkles and all. It is not a cake. Grows with {MedicCost}.",
                "Hurt? Press E on it with empty hands. A badly hurt player outside (under {MedicHurt} health) gets a visit: it jumps over and waits, and it comes into the facility for one. One bite heals {BiteHeal} health and the Medic shrinks a little. It regrows on a moon. Bigger means more bites.",
                "Same bites, more of them. Other hurt slimes (not Medics) nibble it too, {SlimeBiteHeal} health a bite, and dance. It will not fit the door: it waits there for a hurt player.",
                "It heals the hurt."),
            new SlimeLoreEntry(SlimeType.Rescue, "RESCUE SLIME", "rescue",
                "A pale jelly with a dark stripe, like a thread of silk, in a red rescue helmet with a lamp. Grows with {RescueCost}. Needs Hung to Dry.",
                "It hops to a teammate who is wrapped in web or hung up, waits beside them, and cuts them down after {RescueSeconds} seconds. It will not walk toward a spider that is too close. A big one can go far. It goes in for a Snare Flea on a teammate inside.",
                "No friend of spiders. It eats a spider that attacks it or comes close, digests for {DigestSeconds} seconds, then spits out a Silk Bundle to sell.",
                "It cuts down trapped crew."),
            new SlimeLoreEntry(SlimeType.Porter, "PORTER SLIME", "porter",
                "An olive backpack with two shoulder straps and a bedroll on top. Its front pocket bulges when it carries scrap. Grows with {PorterCost}.",
                "It carries items to the ship: scrap lying within {PickupMeters} m of the main entrance, and the dropship delivery. Bigger means more items per trip.",
                "It carries more, and drops it beside the ship door because it cannot enter. It eats a trap safely. A grown one refuses a trapped delivery.",
                "It packs your scrap for the trip!"),
            new SlimeLoreEntry(SlimeType.Scavenger, "SCAVENGER SLIME", "scavenger",
                "A grey-green body bag with a zipper and a toe tag on a string. Grows with {ScavengerCost}. Needs Sell Bodies.",
                "While the ship is landed, it hauls dead monster bodies and Dead Slimes within {HaulRangeMeters} m to the floor by the door. With none outside, it goes into the facility for one, up to {FacilityHaulMeters} m from the door. The body can be sold. It turns back for live monsters.",
                "It hauls bodies within {HaulRangeMetersTooBig} m, and brings back the fallen: the body and the items a dead crewmate held. For a death inside it waits at the main entrance and reaches in for {ReachSeconds} seconds.",
                "It hauls back the fallen."),
            new SlimeLoreEntry(SlimeType.Casino, "CASINO SLIME", "casino",
                "A deep-red high roller in a little black tux and bow tie. White diamonds sit above the jacket. A gold band circles its black top hat. Grows with {CasinoCost}. Needs Lethal Casino.",
                "Lucky feeds start when grown, even at top size. Hold [E] to feed it a key or scrap worth 0 for a random amount of food. It refuses store tools.",
                "Lucky chips. Each time the ship lands at the Company, it spits out a bag of the casino's own chips, worth a random amount. The chips sell, or play at the casino like chips from the ATM.",
                "In a tux, it spits out lucky chips."),
            new SlimeLoreEntry(SlimeType.Distraction, "DISTRACTION SLIME", "distraction",
                "Hazard orange with a yellow and black striped band and a beacon on top that flashes while it works, and loud on purpose. Grows with {DistractionCost}.",
                "While the ship is landed, a monster that attacks slimes within {NoticeMeters} m of the crew sends it out. It sings, hops away from the crew, and the monster follows. It might not come back.",
                "Too big to be eaten. Monsters that grab it find it inedible and put it down again.",
                "It lures monsters away."),
            new SlimeLoreEntry(SlimeType.Forager, "FORAGER SLIME", "forager",
                "A tan wicker basket with a woven pattern and an arched handle, with berries and a leaf on top. Grows with {ForagerCost}.",
                "While the ship is landed, it fetches loose items from the ground within {ForageRangeMeters} m of the ship, one at a time, and drops them on the ship floor by the door. It leaves what a player held and the dropship brought.",
                "It reaches {ForageRangeMetersTooBig} m and carries several items a trip. It spits them through the ship doorway.",
                "It fetches loose items."),
            new SlimeLoreEntry(SlimeType.Cooking, "COOKING SLIME", "cooking",
                "A purple pot with side handles, a cook's hat and a little steam. Grows with {CookingCost}. Needs Farming and Cooking.",
                "A living crockpot. Feed it ingredients and it holds them without growing. When they make a Crockpot recipe, it cooks for ten seconds and spits out the dish. Other items still feed it.",
                "It forages. On each landing on a moon, not the Company, it brings back raw ingredients and drops them beside itself. A bigger one brings more.",
                "It cooks what you feed it."),
        };

        /// <summary>The Baby line before the owner's new looks. <c>[Visuals] ClassicLooks</c> shows these.</summary>
        public static readonly IReadOnlyDictionary<SlimeType, string> ClassicBaby = new Dictionary<SlimeType, string>
        {
            [SlimeType.Equipment] = "Blue, and hungry. It eats scrap and gives nothing back until it has had {EquipmentCost}.",
            [SlimeType.BeeLover] = "Yellow and black, smells of honey. Feed it {BeeLoverCost} and it grows.",
            [SlimeType.Lantern] = "Amber, with a faint glow. Grows with {LanternCost}.",
            [SlimeType.Scout] = "Mint green and nosy. Grows with {ScoutCost}.",
            [SlimeType.Medic] = "It looks like a cake. It is not a cake. Grows with {MedicCost}.",
            [SlimeType.Rescue] = "A pale jelly with a dark stripe, like a thread of silk. Grows with {RescueCost}. Needs Hung to Dry.",
            [SlimeType.Porter] = "Tan, with a dark strap and a handle on top. Grows with {PorterCost}.",
            [SlimeType.Scavenger] = "A dull bone-white jelly, with a bone or two inside. Grows with {ScavengerCost}. Needs Sell Bodies.",
            [SlimeType.Casino] = "A deep-red jelly with white bands round it, like a poker chip. Grows with {CasinoCost}. Needs Lethal Casino.",
            [SlimeType.Distraction] = "Hazard orange with a bright cyan band, and loud on purpose. Grows with {DistractionCost}.",
            [SlimeType.Forager] = "A moss-green jelly with leaves and berries floating inside. Grows with {ForagerCost}.",
            [SlimeType.Cooking] = "A purple jelly with a cook's hat. Grows with {CookingCost}. Needs Farming and Cooking.",
        };

        public static SlimeLoreEntry? Find(string keyword)
        {
            foreach (var e in All)
                if (string.Equals(e.Keyword, keyword, StringComparison.OrdinalIgnoreCase)) return e;
            return null;
        }

        public static string HatchLine(SlimeType kind) => ForKind(kind)?.Hatched ?? "";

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

        public static string LockedText(SlimeLoreEntry entry)
            => entry.Title + "\n\nNo data on this slime yet. Scan one, baby or grown.\n\n";

        public const string NoEntriesLine = "No entries yet. Scan a slime to add one.";

        /// <summary>The page for the <c>slimes</c> command. Only kinds with data get a line.</summary>
        public static string ListText(IEnumerable<SlimeLoreEntry> rows, Func<SlimeLoreEntry, bool> isScanned)
        {
            var sb = new StringBuilder("SLIME FIELD NOTES\n\nSlimes are company-sanctioned assistants to help you on your travels. A slime eats scrap, keys and food, and a grown one eats a baby Maneater.\n\nType one of the commands below for more info.\n\n");
            sb.Append("> SLIMES LIST  see your crew's slimes\n");
            bool any = false;
            foreach (var e in rows)
            {
                if (!isScanned(e)) continue;
                any = true;
                sb.Append("> ").Append(SlimeCommand.For(e).ToUpperInvariant()).Append('\n');
            }
            if (!any) sb.Append(NoEntriesLine).Append('\n');
            return sb.Append('\n').ToString();
        }

        /// <summary>The saved scans: kind names, comma separated.</summary>
        public static string WriteScans(IEnumerable<SlimeType> kinds) => string.Join(",", kinds.Distinct().Select(k => k.ToString()));

        public static List<SlimeType> ReadScans(string? text)
        {
            var list = new List<SlimeType>();
            if (string.IsNullOrWhiteSpace(text)) return list;
            foreach (var part in text!.Split(','))
                { var name = part.Trim(); if (name.Length > 0 && !char.IsDigit(name[0]) && name[0] != '-' && Enum.TryParse<SlimeType>(name, true, out var k) && k != SlimeType.None && Enum.IsDefined(typeof(SlimeType), k) && !list.Contains(k)) list.Add(k); }
            return list;
        }
    }
}
