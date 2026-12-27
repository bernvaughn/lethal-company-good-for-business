using System;
using BepInEx.Bootstrap;
using BepInEx.Configuration;
using UnityEngine;

namespace GoodForBusiness.Compat
{
    /// <summary>
    /// Soft link to Sell Bodies. A body is a normal scrap item with the internal component SellBodies.Monos.BodySyncer.
    /// The type is found by name at run time, so this mod loads and works without Sell Bodies.
    /// No Sell Bodies type appears in any signature.
    /// </summary>
    internal static class SellBodies
    {
        public const string Guid = "Entity378.sellbodies";
        private static bool? _loaded;
        private static bool _looked;
        private static Type? _syncer;

        public static bool Loaded => _loaded ??= Chainloader.PluginInfos.ContainsKey(Guid);

        /// <summary>True when Sell Bodies is loaded and its body component was found.</summary>
        public static bool Usable
        {
            get
            {
                if (!Loaded) return false;
                if (!_looked)
                {
                    _looked = true;
                    _syncer = Reflect.FindType("SellBodies", "SellBodies.Monos.BodySyncer");
                    if (_syncer == null)
                        GoodForBusinessPlugin.Log.LogWarning("[GoodForBusiness] Sell Bodies is loaded, but its BodySyncer type was not found. Scavenger Slimes will not haul monster bodies.");
                }
                return _syncer != null;
            }
        }

        public static bool IsBody(GrabbableObject item)
        {
            if (item == null || !Usable) return false;
            try { return item.GetComponent(_syncer!) != null; }
            catch (Exception) { return false; }
        }

        /// <summary>Sell Bodies' price multiplier settings, read live from its config.</summary>
        internal struct MultiplierSettings
        {
            public bool Enabled, EnemyOn, VanillaOn;
            public float Value;
        }

        private static ConfigFile? LiveConfig()
        {
            if (!Loaded) return null;
            return Chainloader.PluginInfos.TryGetValue(Guid, out var info) && info.Instance != null ? info.Instance.Config : null;
        }

        private static bool TryRead(string section, string key, out object? value)
        {
            value = null;
            try
            {
                var cfg = LiveConfig();
                if (cfg == null) return false;
                foreach (var def in cfg.Keys)
                {
                    if (def.Section == section && def.Key == key) { value = cfg[def].BoxedValue; return value != null; }
                }
            }
            catch (Exception) { /* a changed or broken config reads as missing */ }
            return false;
        }

        /// <summary>Reads "Min/Max price of NAME Bodies" live. False when Sell Bodies or the keys are missing.</summary>
        public static bool TryBodyRange(string bodyName, out int min, out int max)
        {
            min = max = 0;
            if (!TryRead("Body Values", $"Min price of {bodyName} Bodies", out var lo) || !TryRead("Body Values", $"Max price of {bodyName} Bodies", out var hi)) return false;
            try { min = Convert.ToInt32(lo, System.Globalization.CultureInfo.InvariantCulture); max = Convert.ToInt32(hi, System.Globalization.CultureInfo.InvariantCulture); return true; }
            catch (Exception) { return false; }
        }

        /// <summary>Reads the [Multiplier Options] live. False when the keys are missing.</summary>
        public static bool TryMultiplier(out MultiplierSettings settings)
        {
            settings = default;
            if (!TryRead("Multiplier Options", "Enable Multiplier", out var en)) return false;
            try
            {
                settings.Enabled = Convert.ToBoolean(en, System.Globalization.CultureInfo.InvariantCulture);
                settings.Value = TryRead("Multiplier Options", "Multiplier Value", out var v) ? Convert.ToSingle(v, System.Globalization.CultureInfo.InvariantCulture) : 1f;
                settings.EnemyOn = TryRead("Multiplier Options", "Enemy Multiplier", out var e) && Convert.ToBoolean(e, System.Globalization.CultureInfo.InvariantCulture);
                settings.VanillaOn = TryRead("Multiplier Options", "Vanilla Multiplier", out var va) && Convert.ToBoolean(va, System.Globalization.CultureInfo.InvariantCulture);
                return true;
            }
            catch (Exception) { return false; }
        }
    }
}
