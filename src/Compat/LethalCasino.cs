using System;
using System.Collections;
using GoodForBusiness.Logic.SoftMods;
using UnityEngine;

namespace GoodForBusiness.Compat
{
    /// <summary>
    /// Soft link to Lethal Casino (mrgrm7). Everything is by reflection: no compile-time reference, so this mod loads
    /// and runs without it. The casino's chips are the network prefab "ChipBag" in LethalCasino.Plugin.Prefabs.
    /// Every failure returns null or false and never throws.
    /// </summary>
    internal static class LethalCasino
    {
        public const string Guid = "mrgrm7.LethalCasino";
        public const string PluginTypeName = "LethalCasino.Plugin";
        public const string ScrapControllerTypeName = "LethalCasino.Custom.CustomScrapController";
        public const string ChipKey = "ChipBag";

        private static GameObject? _chip;
        private static bool _looked;
        private static Type? _controller;
        private static bool _controllerLooked;

        internal static readonly SoftLink Link = SoftMods.For(ModSpecs.LethalCasino);
        public static bool Loaded => Link.Ready;

        private static Type? FindType(string fullName)
        {
            foreach (var asm in AppDomain.CurrentDomain.GetAssemblies())
            {
                try
                {
                    var t = asm.GetType(fullName, false);
                    if (t != null) return t;
                }
                catch (Exception) { /* a dynamic assembly may refuse */ }
            }
            return null;
        }

        /// <summary>The casino's chip bag prefab, or null. It must hold a GrabbableObject and a NetworkObject.</summary>
        public static GameObject? ChipPrefab()
        {
            if (_chip != null) return _chip;
            if (!Loaded) return null;
            try
            {
                var plugin = FindType(PluginTypeName);
                var prefabs = plugin?.GetField("Prefabs", Reflect.All)?.GetValue(null) ?? plugin?.GetProperty("Prefabs", Reflect.All)?.GetValue(null);
                if (prefabs is IDictionary dict && dict.Contains(ChipKey) && dict[ChipKey] is GameObject go && go != null
                    && go.GetComponent<GrabbableObject>() != null && go.GetComponent<Unity.Netcode.NetworkObject>() != null)
                    _chip = go;
            }
            catch (Exception e)
            {
                if (!_looked)
                    GoodForBusinessPlugin.Log.LogWarning($"[GoodForBusiness] Lethal Casino {Link.Version}: could not read the chips ({e.GetType().Name}: {e.Message}). Casino chips are off.");
                _looked = true;
            }
            _looked = _chip != null || _looked;
            return _chip;
        }

        /// <summary>
        /// Makes a chip bag behave like one from the ATM: it vanishes at value 0. Adds the casino's scrap controller when it is missing,
        /// then sets destroyOnZeroValue. False when anything is missing.
        /// </summary>
        public static bool MarkChip(GrabbableObject? item)
        {
            if (item == null || !Loaded) return false;
            try
            {
                if (!_controllerLooked)
                {
                    _controllerLooked = true;
                    _controller = FindType(ScrapControllerTypeName);
                }
                if (_controller == null) return false;
                var comp = item.GetComponent(_controller) ?? item.gameObject.AddComponent(_controller);
                var field = _controller.GetField("destroyOnZeroValue", Reflect.All);
                if (comp == null || field == null || field.FieldType != typeof(bool)) return false;
                field.SetValue(comp, true);
                return true;
            }
            catch (Exception)
            {
                return false;
            }
        }
    }
}
