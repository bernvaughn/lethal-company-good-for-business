using System;
using System.Collections;
using System.Collections.Generic;
using System.Reflection;
using BepInEx.Bootstrap;
using GoodForBusiness.Logic;
using Unity.Netcode;
using UnityEngine;

namespace GoodForBusiness.Compat
{
    /// <summary>
    /// Soft link to RandomDelivery (Solon). Reflection only, so there is no hard dependency.
    /// A trap there is a real Turret or Landmine spawned at the dropship spot. It never holds an item.
    /// The mod tracks traps in a private static list. When that list is missing, a Turret or Landmine near a delivered item counts.
    /// </summary>
    internal static class RandomDelivery
    {
        public const string Guid = "Timofey.RandomDelivery";
        private static bool? _loaded;
        private static bool _resolved, _broken;
        private static FieldInfo? _traps;

        public static bool Loaded => _loaded ??= Chainloader.PluginInfos.ContainsKey(Guid);

        private static void Resolve()
        {
            if (_resolved) return;
            _resolved = true;
            try
            {
                var t = Reflect.FindType("RandomDelivery", "RandomDelivery.DeliveryTracker");
                _traps = t?.GetField("_traps", Reflect.All);
                if (_traps == null || !typeof(IEnumerable).IsAssignableFrom(_traps.FieldType) || !_traps.IsStatic)
                {
                    _traps = null;
                    GoodForBusinessPlugin.Log.LogInfo("[GoodForBusiness] RandomDelivery trap list not found. Traps are found by a Turret or Landmine near a delivered item.");
                }
            }
            catch (Exception e)
            {
                _broken = true;
                GoodForBusinessPlugin.Log.LogWarning("[GoodForBusiness] RandomDelivery link is off: " + e.Message);
            }
        }

        /// <summary>The trap objects now on the map. Empty without the mod.</summary>
        public static List<NetworkObject> Traps(IReadOnlyCollection<GrabbableObject> delivered)
        {
            var list = new List<NetworkObject>();
            if (!Loaded || _broken) return list;
            Resolve();
            try
            {
                if (_traps != null && _traps.GetValue(null) is IEnumerable e)
                {
                    foreach (var o in e)
                        if (o is NetworkObject no && no != null && no.IsSpawned) list.Add(no);
                    return list;
                }
                float r2 = PorterRules.TrapFallbackMeters * PorterRules.TrapFallbackMeters;
                if (delivered.Count == 0) return list;
                foreach (var t in UnityEngine.Object.FindObjectsOfType<Turret>())
                    if (t != null && NearAny(t.transform.position, delivered, r2) && t.NetworkObject.IsSpawned) list.Add(t.NetworkObject);
                foreach (var m in UnityEngine.Object.FindObjectsOfType<Landmine>())
                    if (m != null && NearAny(m.transform.position, delivered, r2) && m.NetworkObject.IsSpawned) list.Add(m.NetworkObject);
            }
            catch (Exception e)
            {
                _broken = true;
                GoodForBusinessPlugin.Log.LogWarning("[GoodForBusiness] RandomDelivery trap lookup failed: " + e.Message);
            }
            return list;
        }

        private static bool NearAny(Vector3 p, IReadOnlyCollection<GrabbableObject> items, float r2)
        {
            foreach (var i in items)
                if (i != null && (i.transform.position - p).sqrMagnitude <= r2) return true;
            return false;
        }
    }
}
