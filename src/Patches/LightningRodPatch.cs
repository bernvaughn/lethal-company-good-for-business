using System.Collections.Generic;
using GoodForBusiness.Core;
using GoodForBusiness.Logic;
using GoodForBusiness.Slimes;
using HarmonyLib;
using Unity.Netcode;
using UnityEngine;

namespace GoodForBusiness.Patches
{
    /// <summary>
    /// A too-big Battery Slime outside is a lightning rod. One prefix on StormyWeather.LightningStrike covers
    /// random and metal-object strikes, because both end there on every peer. The host sends one RPC that
    /// replays the strike at the slime. While it replays, <see cref="Active"/> is set: the prefix passes it
    /// through and the explosion prefix skips the damage.
    /// </summary>
    internal static class RodStrike
    {
        /// <summary>True while a strike that was sent to a slime plays. Vanilla code runs as normal then, minus the explosion.</summary>
        public static bool Active { get; private set; }
        private static StormyWeather? _storm;

        public static float Range => GoodForBusinessPlugin.ModConfig.BatteryRodRangeMeters.Value;

        /// <summary>The live rods on this peer, as ground positions.</summary>
        public static List<(float X, float Z, bool Active)> Positions(List<SlimeNetworkSync> slimes)
        {
            var list = new List<(float, float, bool)>(slimes.Count);
            foreach (var s in slimes)
            {
                bool on = IsRod(s);
                var p = s != null ? s.transform.position : Vector3.zero;
                list.Add((p.x, p.z, on));
            }
            return list;
        }

        public static bool IsRod(SlimeNetworkSync? s)
        {
            if (s == null || !s.IsSpawned || s.SlimeKind != SlimeType.Battery || !s.Grown.Value) return false;
            var goo = s.Goo;
            return goo != null && goo.IsTooBig && !goo.isEnemyDead && !goo.InFacility;
        }

        /// <summary>The rod that takes a strike at this position, or null.</summary>
        public static SlimeNetworkSync? Pick(Vector3 strike)
        {
            var all = SlimeNetworkSync.All;
            if (all.Count == 0) return null;
            int i = LightningRod.Pick(strike.x, strike.z, Positions(all), Range);
            return i >= 0 ? all[i] : null;
        }

        public static void Remember(StormyWeather storm) => _storm = storm;

        /// <summary>Plays the strike at the top of the slime. Every peer. No explosion.</summary>
        public static void Replay(SlimeNetworkSync slime)
        {
            var storm = _storm != null ? _storm : Object.FindObjectOfType<StormyWeather>();
            if (storm == null) return;
            var top = slime.transform.position;
            var r = slime.GetComponentInChildren<Renderer>();
            if (r != null) top.y = r.bounds.max.y;
            Active = true;
            try { storm.LightningStrike(top, false); }
            finally { Active = false; }
        }
    }

    [HarmonyPatch(typeof(StormyWeather), nameof(StormyWeather.LightningStrike))]
    internal static class LightningStrikePatch
    {
        [HarmonyPrefix]
        private static bool Prefix(StormyWeather __instance, Vector3 strikePosition)
        {
            try
            {
                if (RodStrike.Active) return true;
                RodStrike.Remember(__instance);
                var rod = RodStrike.Pick(strikePosition);
                if (rod == null) return true;
                var net = NetworkManager.Singleton;
                if (net != null && net.IsServer)
                {
                    if (GoodForBusinessPlugin.ModConfig.DebugLogging.Value)
                        GoodForBusinessPlugin.Log.LogInfo($"[GoodForBusiness] Battery Slime rod takes a strike (range {RodStrike.Range:0.#} m, strike at {strikePosition}).");
                    rod.RodStrikeClientRpc();
                }
                return false;
            }
            catch (System.Exception e)
            {
                GoodForBusinessPlugin.Log.LogWarning("[GoodForBusiness] Lightning rod check failed, vanilla strike runs: " + e.Message);
                return true;
            }
        }
    }

    [HarmonyPatch(typeof(Landmine), nameof(Landmine.SpawnExplosion))]
    internal static class RodExplosionPatch
    {
        [HarmonyPrefix]
        private static bool Prefix() => !RodStrike.Active;
    }

    [HarmonyPatch(typeof(StormyWeather), nameof(StormyWeather.SetStaticElectricityWarning))]
    internal static class RodStaticWarningPatch
    {
        [HarmonyPrefix]
        private static bool Prefix(NetworkObject warningObject)
        {
            try
            {
                if (warningObject == null) return true;
                return RodStrike.Pick(warningObject.transform.position) == null;
            }
            catch (System.Exception e)
            {
                GoodForBusinessPlugin.Log.LogWarning("[GoodForBusiness] Lightning rod warning check failed: " + e.Message);
                return true;
            }
        }
    }
}
