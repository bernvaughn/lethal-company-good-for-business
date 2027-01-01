using System;
using System.Collections.Generic;

namespace GoodForBusiness.Logic
{
    /// <summary>Who a setting affects.</summary>
    public enum SettingScope
    {
        /// <summary>The host decides. A client's value has no effect.</summary>
        Host,
        /// <summary>Each player's own look, sound or log. It never needs to match.</summary>
        EachPlayer,
        /// <summary>Every player must use the same value.</summary>
        AllMatch,
    }

    /// <summary>
    /// Who a setting affects and whether it is read only at load. LethalConfig marks every setting
    /// "may require a restart" and has no host-only mark, so the description carries these facts.
    /// </summary>
    public static class ConfigScope
    {
        private static readonly Dictionary<string, SettingScope> SectionScope = new Dictionary<string, SettingScope>(StringComparer.Ordinal)
        {
            ["Visuals"] = SettingScope.EachPlayer,
            ["Bounce"] = SettingScope.EachPlayer,
        };

        private static readonly Dictionary<string, (SettingScope Scope, bool Restart)> Overrides = new Dictionary<string, (SettingScope, bool)>(StringComparer.Ordinal)
        {
            ["General/EnableMod"] = (SettingScope.AllMatch, true),
            ["General/DebugLogging"] = (SettingScope.EachPlayer, false),
            ["Slime Egg/Rarity"] = (SettingScope.Host, true),
            ["Slime Egg/RarityOverrides"] = (SettingScope.Host, true),
            ["Slime Egg/Value"] = (SettingScope.AllMatch, true),
            ["Slime Egg/StorePrice"] = (SettingScope.AllMatch, true),
            ["Slime Egg/SoldInStore"] = (SettingScope.AllMatch, true),
            ["Bee Lover Slime/SlimedBeehiveValue"] = (SettingScope.Host, true),
            ["Bee Lover Slime/ShowTripTips"] = (SettingScope.EachPlayer, false),
            ["Distraction Slime/ShowBeam"] = (SettingScope.EachPlayer, false),
            ["Distraction Slime/SirenVolume"] = (SettingScope.EachPlayer, false),
            ["Napping/NapSoundVolume"] = (SettingScope.EachPlayer, false),
            ["Super Jump/SuperJumpSoundVolume"] = (SettingScope.EachPlayer, false),
            ["Visuals/SizeVariation"] = (SettingScope.Host, false),
            ["Visuals/TooBigEjection"] = (SettingScope.Host, false),
            ["Testing/HatchEggsKey"] = (SettingScope.EachPlayer, false),
            ["Testing/GrowSlimesKey"] = (SettingScope.EachPlayer, false),
            ["Testing/SpawnBabyKey"] = (SettingScope.EachPlayer, false),
            ["Testing/ShowShipExitKey"] = (SettingScope.EachPlayer, false),
            ["Testing/SpawnAllKindsKey"] = (SettingScope.EachPlayer, false),
        };

        /// <summary>The keys that have their own row. Used by the listing tests.</summary>
        public static IReadOnlyCollection<string> OverrideKeys => Overrides.Keys;

        public static SettingScope ScopeOf(string section, string key) =>
            Overrides.TryGetValue(section + "/" + key, out var o) ? o.Scope
            : SectionScope.TryGetValue(section, out var s) ? s
            : SettingScope.Host;

        public static bool NeedsRestart(string section, string key) =>
            Overrides.TryGetValue(section + "/" + key, out var o) && o.Restart;

        /// <summary>The prefix for a description, for example "[Host] [Restart] ".</summary>
        public static string Tag(string section, string key)
        {
            string scope;
            switch (ScopeOf(section, key))
            {
                case SettingScope.EachPlayer: scope = "[Each player] "; break;
                case SettingScope.AllMatch: scope = "[All players must match] "; break;
                default: scope = "[Host] "; break;
            }
            return NeedsRestart(section, key) ? scope + "[Restart] " : scope;
        }
    }
}
