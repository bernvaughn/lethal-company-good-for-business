using System;
using GoodForBusiness.Logic.SoftMods;
using BepInEx.Bootstrap;
using BepInEx.Configuration;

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
        private static bool _looked;
        private static Type? _syncer;

        private static readonly SoftLink Link = SoftMods.For(ModSpecs.SellBodies);
        public static bool Loaded => Link.Ready;

        /// <summary>True when Sell Bodies is loaded and its body component was found.</summary>
        public static bool Usable
        {
            get
            {
                if (!Loaded) return false;
                if (!_looked)
                {
                    _looked = true;
                    _syncer = Link.TypeOf("SellBodies.Monos.BodySyncer");
                }
                return _syncer != null;
            }
        }

        public static bool IsBody(GrabbableObject item)
        {
            if (item == null || !Usable) return false;
            return Link.Guard(() => item.GetComponent(_syncer!) != null, false, "checking a body");
        }

        /// <summary>Sell Bodies' price multiplier settings, read live from its config.</summary>
        internal struct MultiplierSettings
        {
            public bool Enabled, EnemyOn, VanillaOn;
            public float Value;
        }

        private static bool _configBroken;

        private static void ConfigFailed(string what, Exception e)
        {
            if (_configBroken) return;
            _configBroken = true;
            ModLog.Warn($"Sell Bodies {Link.Version}: {what} failed ({e.GetType().Name}: {e.Message}); live prices are off.");
        }

        private static ConfigFile? LiveConfig()
        {
            if (!Loaded || _configBroken) return null;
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
            catch (Exception e) { ConfigFailed("reading its config", e); }
            return false;
        }

        /// <summary>Reads "Min/Max price of NAME Bodies" live. False when Sell Bodies or the keys are missing.</summary>
        public static bool TryBodyRange(string bodyName, out int min, out int max)
        {
            min = max = 0;
            if (!TryRead("Body Values", $"Min price of {bodyName} Bodies", out var lo) || !TryRead("Body Values", $"Max price of {bodyName} Bodies", out var hi)) return false;
            try { min = Convert.ToInt32(lo, System.Globalization.CultureInfo.InvariantCulture); max = Convert.ToInt32(hi, System.Globalization.CultureInfo.InvariantCulture); return true; }
            catch (Exception e) { ConfigFailed("reading a body price", e); return false; }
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
            catch (Exception e) { ConfigFailed("reading the multiplier", e); return false; }
        }
    }
}
