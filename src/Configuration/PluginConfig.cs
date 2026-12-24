using BepInEx.Configuration;
using GoodForBusiness.Logic;
using UnityEngine;

namespace GoodForBusiness.Configuration
{
    public class PluginConfig
    {
        private readonly ConfigFile _config;

        // General
        public ConfigEntry<bool> EnableMod { get; }
        public ConfigEntry<bool> DebugLogging { get; }

        // Slime egg
        public ConfigEntry<int> EggRarity { get; }
        public ConfigEntry<string> EggRarityOverrides { get; }
        public ConfigEntry<int> EggValue { get; }

        // Equipment slime
        public ConfigEntry<bool> EnableEquipmentSlime { get; }
        public ConfigEntry<int> EquipmentSlimeWeight { get; }
        public ConfigEntry<int> EquipmentSlimeGrowthCost { get; }
        public ConfigEntry<string> EquipmentDropTable { get; }

        // Equipment crate
        public ConfigEntry<bool> EquipmentCrateAutoPickup { get; }
        public ConfigEntry<bool> EquipmentCrateVisualFeedback { get; }

        // Bee lover slime
        public ConfigEntry<bool> EnableBeeLoverSlime { get; }
        public ConfigEntry<int> BeeLoverSlimeWeight { get; }
        public ConfigEntry<int> BeeLoverSlimeGrowthCost { get; }
        public ConfigEntry<int> SlimedBeehiveValue { get; }
        public ConfigEntry<float> BeeDetectionRange { get; }
        public ConfigEntry<float> BeeLoverSlimeAttackRange { get; }
        public ConfigEntry<float> BeeLoverSlimePathfindingTimeout { get; }
        public ConfigEntry<bool> BeeLoverSlimeTeleportFallbackEnabled { get; }

        // Medic slime
        public ConfigEntry<bool> EnableMedicSlime { get; }
        public ConfigEntry<int> MedicSlimeWeight { get; }
        public ConfigEntry<int> MedicSlimeGrowthCost { get; }
        public ConfigEntry<int> MedicBiteHeal { get; }
        public ConfigEntry<int> MedicBiteSteps { get; }

        /// <summary>Growth cost for a slime kind, from config.</summary>
        public int GrowthCostFor(Core.SlimeType kind)
            => Logic.Growth.CostFor(kind, EquipmentSlimeGrowthCost.Value, BeeLoverSlimeGrowthCost.Value, MedicSlimeGrowthCost.Value);

        // Grown slime
        public ConfigEntry<string> GrownSlimeHealthPerSizeStage { get; }

        // Feeding
        public ConfigEntry<bool> AllowSlimedBeehive { get; }

        // Visuals
        public ConfigEntry<bool> SlimesFacePlayers { get; }
        public ConfigEntry<float> SlimeBobAmount { get; }
        public ConfigEntry<int> SizeVariation { get; }

        // Behaviour
        public ConfigEntry<bool> SlimesHop { get; }
        public ConfigEntry<float> IdleMinSeconds { get; }
        public ConfigEntry<float> IdleMaxSeconds { get; }
        public ConfigEntry<int> HopsMin { get; }
        public ConfigEntry<int> HopsMax { get; }

        public PluginConfig(ConfigFile config)
        {
            _config = config;

            // General
            EnableMod = config.Bind("General", "EnableMod", true, "Enable the GoodForBusiness mod.");
            DebugLogging = config.Bind("General", "DebugLogging", false, "Enable debug logging.");

            // Slime egg
            EggRarity = config.Bind("Slime Egg", "Rarity", 15,
                new ConfigDescription("How often the egg spawns as scrap, on every moon. Higher is more often. 0 turns it off.",
                    new AcceptableValueRange<int>(ConfigRules.RarityMin, int.MaxValue)));
            EggRarityOverrides = config.Bind("Slime Egg", "RarityOverrides", "",
                "Per-moon rarity that replaces Rarity. Comma-separated Moon:Rarity entries, for example Titan:40,Rend:0,Vertigo:25. Modded moon names work too.");
            EggValue = config.Bind("Slime Egg", "Value", 5,
                new ConfigDescription("Scrap value of the egg. Must be positive.",
                    new AcceptableValueRange<int>(ConfigRules.EggValueMin, int.MaxValue)));

            // Equipment slime
            EnableEquipmentSlime = config.Bind("Equipment Slime", "Enable", true, "Enable the blue equipment slime variant.");
            EquipmentSlimeWeight = config.Bind("Equipment Slime", "Weight", 10,
                new ConfigDescription("Chance weight of this kind when an egg picks its slime. Zero means never.",
                    new AcceptableValueRange<int>(0, 1000000)));
            EquipmentSlimeGrowthCost = config.Bind("Equipment Slime", "GrowthCost", 300,
                new ConfigDescription("Total scrap value to feed before the slime grows. A change applies to slimes that are already fed. Must be positive.",
                    new AcceptableValueRange<int>(ConfigRules.GrowthCostMin, int.MaxValue)));
            EquipmentDropTable = config.Bind("Equipment Slime", "DropTable",
                DropTable.DefaultJson,
                new ConfigDescription("JSON array of equipment items and weights for daily drops. Each entry: {\"item\":string,\"weight\":int>0}.",
                    null));

            // Grown slime
            GrownSlimeHealthPerSizeStage = config.Bind("Grown Slime", "HealthPerSizeStage",
                SlimeHealth.DefaultHealthPerSizeStage,
                new ConfigDescription("Comma-separated health per size stage. The first entry is the smallest grown size. One shovel hit does 1 damage. Each entry must be a whole number above 0.", null));

            // Equipment crate
            EquipmentCrateAutoPickup = config.Bind("Equipment Crate", "AutoPickup", false, "When true, equipment crates automatically transfer their contents to the nearest player on spawn. When false, crates stay on the ground for manual pickup.");
            EquipmentCrateVisualFeedback = config.Bind("Equipment Crate", "VisualFeedback", true, "When true, equipment crates play a particle effect on spawn for visual feedback.");

            // Bee lover slime
            EnableBeeLoverSlime = config.Bind("Bee Lover Slime", "Enable", true, "Enable the yellow/black bee lover slime variant.");
            BeeLoverSlimeWeight = config.Bind("Bee Lover Slime", "Weight", 10,
                new ConfigDescription("Chance weight of this kind when an egg picks its slime. Zero means never.",
                    new AcceptableValueRange<int>(0, 1000000)));
            BeeLoverSlimeGrowthCost = config.Bind("Bee Lover Slime", "GrowthCost", 400,
                new ConfigDescription("Total scrap value to feed before the slime grows. A change applies to slimes that are already fed. Must be positive.",
                    new AcceptableValueRange<int>(ConfigRules.GrowthCostMin, int.MaxValue)));
            SlimedBeehiveValue = config.Bind("Bee Lover Slime", "SlimedBeehiveValue", 175,
                new ConfigDescription("Credit value of a Slimed Beehive scrap item. Must be positive.",
                    new AcceptableValueRange<int>(ConfigRules.BeehiveValueMin, int.MaxValue)));
            BeeDetectionRange = config.Bind("Bee Lover Slime", "BeeDetectionRange", 30f,
                new ConfigDescription("Maximum distance to detect beehives. Must be positive.",
                    new AcceptableValueRange<float>(ConfigRules.RangeMin, float.MaxValue)));
            BeeLoverSlimeAttackRange = config.Bind("Bee Lover Slime", "AttackRange", 2f,
                new ConfigDescription("Distance to get to a beehive before attacking it. Must be positive.",
                    new AcceptableValueRange<float>(ConfigRules.RangeMin, float.MaxValue)));
            BeeLoverSlimePathfindingTimeout = config.Bind("Bee Lover Slime", "PathfindingTimeout", 10f,
                new ConfigDescription("Seconds to attempt pathfinding before falling back to teleport. Must be positive.",
                    new AcceptableValueRange<float>(ConfigRules.TimeoutMin, float.MaxValue)));
            BeeLoverSlimeTeleportFallbackEnabled = config.Bind("Bee Lover Slime", "TeleportFallbackEnabled", true, "When true, teleport to the beehive if pathfinding fails.");

            // Medic slime
            EnableMedicSlime = config.Bind("Medic Slime", "Enable", true, "Enable the cake-like medic slime variant. A hurt player can eat a bite of a grown one to heal.");
            MedicSlimeWeight = config.Bind("Medic Slime", "Weight", 10,
                new ConfigDescription("Chance weight of this kind when an egg picks its slime. Zero means never.",
                    new AcceptableValueRange<int>(0, 1000000)));
            MedicSlimeGrowthCost = config.Bind("Medic Slime", "GrowthCost", 300,
                new ConfigDescription("Total scrap value to feed before the slime grows. A change applies to slimes that are already fed. Must be positive.",
                    new AcceptableValueRange<int>(ConfigRules.GrowthCostMin, int.MaxValue)));
            MedicBiteHeal = config.Bind("Medic Slime", "BiteHeal", 20,
                new ConfigDescription("Health that one bite heals.",
                    new AcceptableValueRange<int>(1, 100)));
            MedicBiteSteps = config.Bind("Medic Slime", "BiteSteps", 3,
                new ConfigDescription("How many bites take a fully grown Medic Slime down to baby size.",
                    new AcceptableValueRange<int>(1, 10)));

            // Feeding
            AllowSlimedBeehive = config.Bind("Feeding", "AllowSlimedBeehive", false,
                "When true, slimes may eat the Slimed Beehive. Slimes never eat eggs, bodies, or scrap from other mods that uses its own item class. Modded scrap that uses the vanilla item class can be fed.");

            // Visuals
            SlimesFacePlayers = config.Bind("Visuals", "SlimesFacePlayers", true, "Slimes will face the nearest player.");
            SlimeBobAmount = config.Bind("Visuals", "SlimeBobAmount", 0.5f,
                new ConfigDescription("Amount slimes bob up and down while idle. Must be non-negative.",
                    new AcceptableValueRange<float>(ConfigRules.BobMin, float.MaxValue)));

            // Behaviour
            SlimesHop = config.Bind("Behaviour", "SlimesHop", true, "Slimes hop to new spots in the ship between idle spells.");
            IdleMinSeconds = config.Bind("Behaviour", "IdleMinSeconds", 6f,
                new ConfigDescription("Shortest idle spell in seconds.",
                    new AcceptableValueRange<float>(ConfigRules.IdleSecondsMin, ConfigRules.IdleSecondsMax)));
            IdleMaxSeconds = config.Bind("Behaviour", "IdleMaxSeconds", 15f,
                new ConfigDescription("Longest idle spell in seconds.",
                    new AcceptableValueRange<float>(ConfigRules.IdleSecondsMin, ConfigRules.IdleSecondsMax)));
            HopsMin = config.Bind("Behaviour", "HopsMin", 2,
                new ConfigDescription("Fewest hops in one hopping spell.",
                    new AcceptableValueRange<int>(ConfigRules.HopsCountMin, ConfigRules.HopsCountMax)));
            HopsMax = config.Bind("Behaviour", "HopsMax", 5,
                new ConfigDescription("Most hops in one hopping spell.",
                    new AcceptableValueRange<int>(ConfigRules.HopsCountMin, ConfigRules.HopsCountMax)));

            SizeVariation = config.Bind("Visuals", "SizeVariation", SlimeSize.VariationDefault,
                new ConfigDescription("How far each new slime's size may differ from its stage size, in percent. 0 turns it off. A change does not resize slimes that already exist.",
                    new AcceptableValueRange<int>(SlimeSize.VariationMin, SlimeSize.VariationMax)));

            // Validate the drop table once now and again on every change.
            OnEquipmentDropTableChanged(EquipmentDropTable);
            OnHealthChanged(GrownSlimeHealthPerSizeStage);
            GrownSlimeHealthPerSizeStage.SettingChanged += (_, __) => OnHealthChanged(GrownSlimeHealthPerSizeStage);
            EquipmentDropTable.SettingChanged += (_, __) => OnEquipmentDropTableChanged(EquipmentDropTable);
        }

        private static void OnEquipmentDropTableChanged(ConfigEntry<string> entry)
        {
            if (!DropTable.TryParse(entry.Value, out _))
            {
                LogValidationError(entry, entry.DefaultValue, "Invalid JSON format. Expected array of objects with 'item' (string) and 'weight' (int > 0).");
                entry.Value = (string)entry.DefaultValue;
            }
        }

        private static void OnHealthChanged(ConfigEntry<string> entry)
        {
            if (!SlimeHealth.IsValid(entry.Value))
            {
                LogValidationError(entry, entry.DefaultValue, "Expected comma-separated whole numbers above 0");
                entry.Value = (string)entry.DefaultValue;
            }
        }

        private static void LogValidationError<T>(ConfigEntry<T> entry, object defaultValue, string reason)
        {
            Debug.LogError($"[GoodForBusiness] Config validation failed for {entry.Definition.Section}.{entry.Definition.Key}: {reason}. Resetting to default: {defaultValue}");
        }
    }
}