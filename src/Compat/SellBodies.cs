using System;
using BepInEx.Bootstrap;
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
    }
}
