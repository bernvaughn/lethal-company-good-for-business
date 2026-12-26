using System;
using System.Collections.Generic;
using GoodForBusiness.Core;

namespace GoodForBusiness.Logic
{
    /// <summary>One row of the kind table.</summary>
    public sealed class SlimeKindDef
    {
        public SlimeKindDef(SlimeType kind, string name, string configKey, string? requiredModGuid = null, string? requiredModName = null)
        {
            Kind = kind;
            Name = name;
            ConfigKey = configKey;
            RequiredModGuid = requiredModGuid;
            RequiredModName = requiredModName ?? requiredModGuid;
        }

        public SlimeType Kind { get; }
        public string Name { get; }
        /// <summary>Key under [Slime Kinds].</summary>
        public string ConfigKey { get; }
        /// <summary>BepInEx plugin GUID that must be loaded, or null.</summary>
        public string? RequiredModGuid { get; }
        public string? RequiredModName { get; }
    }

    public enum KindState { On, OffByConfig, OffMissingMod }

    /// <summary>The one table of slime kinds. Pure: no BepInEx or Unity types.</summary>
    public static class SlimeKindTable
    {
        public const string Section = "Slime Kinds";

        public static readonly IReadOnlyList<SlimeKindDef> All = new[]
        {
            new SlimeKindDef(SlimeType.Equipment, "Equipment", "EnableEquipment"),
            new SlimeKindDef(SlimeType.BeeLover, "BeeLover", "EnableBeeLover"),
            new SlimeKindDef(SlimeType.Lantern, "Lantern", "EnableLantern"),
            new SlimeKindDef(SlimeType.Scout, "Scout", "EnableScout"),
            new SlimeKindDef(SlimeType.Medic, "Medic", "EnableMedic"),
            new SlimeKindDef(SlimeType.Banana, "Banana", "EnableBanana", "bcs4313_Gorilla", "Lethal Gorilla"),
            new SlimeKindDef(SlimeType.Prospector, "Prospector", "EnableProspector"),
            new SlimeKindDef(SlimeType.Battery, "Battery", "EnableBattery"),
            new SlimeKindDef(SlimeType.Rescue, "Rescue", "EnableRescue", "Militus.HungToDry", "Hung to Dry"),
            new SlimeKindDef(SlimeType.Porter, "Porter", "EnablePorter"),
            new SlimeKindDef(SlimeType.Scavenger, "Scavenger", "EnableScavenger", "Entity378.sellbodies", "Sell Bodies"),
            new SlimeKindDef(SlimeType.Casino, "Casino", "EnableCasino", "mrgrm7.LethalCasino", "Lethal Casino"),
            new SlimeKindDef(SlimeType.Distraction, "Distraction", "EnableDistraction"),
            new SlimeKindDef(SlimeType.Cooking, "Cooking", "EnableCooking", "MelanieMelicious.FarmAndCook", "Farming and Cooking"),
        };

        /// <summary>A missing required mod wins over the setting.</summary>
        public static KindState State(SlimeKindDef def, bool configOn, Func<string, bool> modLoaded)
        {
            if (def.RequiredModGuid != null && !modLoaded(def.RequiredModGuid)) return KindState.OffMissingMod;
            return configOn ? KindState.On : KindState.OffByConfig;
        }

        public static string StatusLine(IEnumerable<(SlimeKindDef Def, KindState State)> rows)
        {
            var on = new List<string>();
            var off = new List<string>();
            foreach (var (def, state) in rows)
            {
                if (state == KindState.On) on.Add(def.Name);
                else if (state == KindState.OffByConfig) off.Add($"{def.Name} (config)");
                else off.Add($"{def.Name} (needs {def.RequiredModName}, not installed)");
            }
            return $"Slime kinds on: {(on.Count == 0 ? "none" : string.Join(", ", on))}. Off: {(off.Count == 0 ? "none" : string.Join(", ", off))}.";
        }
    }
}
