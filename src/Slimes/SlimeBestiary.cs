using System.Collections.Generic;
using System.Globalization;
using GoodForBusiness.Configuration;
using GoodForBusiness.Core;
using GoodForBusiness.Logic;

namespace GoodForBusiness.Slimes
{
    /// <summary>The bestiary file id of each kind's lore entry, and the live numbers for the text.</summary>
    public static class SlimeBestiary
    {
        public const string NodePrefix = "GfbLore_";
        public const string SaveKey = "GoodForBusiness_LoreScans";

        private static readonly Dictionary<SlimeType, int> FileIds = new Dictionary<SlimeType, int>();
        public static TerminalNode? ListNode { get; set; }
        public static TerminalNode? RosterNode { get; set; }
        /// <summary>The page the last <c>slimes list N</c> asked for (plain terminal).</summary>
        public static int RosterPage { get; set; } = 1;
        public static readonly Dictionary<TerminalNode, SlimeLoreEntry> Nodes = new Dictionary<TerminalNode, SlimeLoreEntry>();

        public static void Reset() { FileIds.Clear(); Nodes.Clear(); ListNode = null; RosterNode = null; RosterPage = 1; }
        public static void Set(SlimeType kind, int fileId) => FileIds[kind] = fileId;

        /// <summary>The file id, or -1 when the kind has no entry.</summary>
        public static int FileId(SlimeType kind) => FileIds.TryGetValue(kind, out var id) ? id : -1;

        public static bool IsScanned(Terminal terminal, SlimeType kind)
        {
            int id = FileId(kind);
            return id >= 0 && terminal.scannedEnemyIDs != null && terminal.scannedEnemyIDs.Contains(id);
        }

        /// <summary>The entry node of a kind, or null when the kind has none (its required mod is missing).</summary>
        public static TerminalNode? NodeFor(SlimeType kind)
        {
            foreach (var pair in Nodes) if (pair.Value.Kind == kind) return pair.Key;
            return null;
        }

        private static string N(float v) => v.ToString("0.##", CultureInfo.InvariantCulture);

        /// <summary>The live number for each key in <see cref="SlimeLore.Defaults"/>.</summary>
        public static Dictionary<string, string> Values(PluginConfig c)
        {
            var v = new Dictionary<string, string>();
            foreach (var key in SlimeLore.Defaults.Keys)
            {
                var s = Live(c, key);
                if (s != null) v[key] = s;
                else GoodForBusinessPlugin.Log.LogDebug("[GoodForBusiness] Lore number " + key + " has no config entry. The default shows.");
            }
            return v;
        }

        private static string? Live(PluginConfig c, string key)
        {
            switch (key)
            {
                case "EquipmentCost": return N(c.GrowthCostFor(SlimeType.Equipment));
                case "BeeLoverCost": return N(c.GrowthCostFor(SlimeType.BeeLover));
                case "LanternCost": return N(c.GrowthCostFor(SlimeType.Lantern));
                case "ScoutCost": return N(c.GrowthCostFor(SlimeType.Scout));
                case "MedicCost": return N(c.GrowthCostFor(SlimeType.Medic));
                case "ProspectorCost": return N(c.GrowthCostFor(SlimeType.Prospector));
                case "BatteryCost": return N(c.GrowthCostFor(SlimeType.Battery));
                case "RescueCost": return N(c.GrowthCostFor(SlimeType.Rescue));
                case "ForagerCost": return N(c.GrowthCostFor(SlimeType.Forager));
                case "ForageRangeMeters": return N(c.ForageRangeMeters.Value);
                case "ForageRangeMetersTooBig": return N(c.ForageRangeMetersTooBig.Value);
                case "PorterCost": return N(c.GrowthCostFor(SlimeType.Porter));
                case "ScavengerCost": return N(c.GrowthCostFor(SlimeType.Scavenger));
                case "CasinoCost": return N(c.GrowthCostFor(SlimeType.Casino));
                case "DistractionCost": return N(c.GrowthCostFor(SlimeType.Distraction));
                case "NoticeMeters": return N(c.DistractionNoticeMeters.Value);
                case "CookingCost": return N(c.GrowthCostFor(SlimeType.Cooking));
                case "DoorLimitStage": return N(c.DoorLimitStage.Value);
                case "TripSeconds": return N(c.BeeLoverTripSeconds.Value);
                case "BeehiveValue": return N(c.SlimedBeehiveValue.Value);
                case "GrownLightMeters": return N(c.LanternGrownLightRange.Value);
                case "SearchlightMeters": return N(c.SearchlightMeters.Value);
                case "ScoutWaitSeconds": return N(c.ScoutWaitSeconds.Value);
                case "BiteHeal": return N(c.MedicBiteHeal.Value);
                case "SlimeBiteHeal": return N(c.MedicSlimeBiteHeal.Value);
                case "RescueSeconds": return N(c.RescueSeconds.Value);
                case "DigestSeconds": return N(c.RescueDigestSeconds.Value);
                case "HaulRangeMeters": return N(c.ScavengerHaulRangeMeters.Value);
                case "FacilityHaulMeters": return N(c.ScavengerFacilityHaulMeters.Value);
                case "ReachSeconds": return N(c.ScavengerReachSeconds.Value);
                case "RodRangeMeters": return N(c.BatteryRodRangeMeters.Value);
                case "PickupMeters": return N(c.PorterPickupMeters.Value);
                default: return null;
            }
        }
    }
}
