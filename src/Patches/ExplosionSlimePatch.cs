using System;
using GoodForBusiness.Logic;
using GoodForBusiness.Slimes;
using HarmonyLib;
using Unity.Netcode;
using UnityEngine;

namespace GoodForBusiness.Patches
{
    /// <summary>
    /// Every explosion hurts each grown or too-big slime in its damage range once, by [Danger] ExplosionDamage.
    /// A prefix on Landmine.SpawnExplosion opens a scope. While it is open the vanilla and FairAI hits on a slime
    /// are blocked. A finalizer, which runs after every postfix, then applies the mod's own hit on the host.
    /// </summary>
    internal static class ExplosionScope
    {
        public static bool Active;
        public static Vector3 Position;
        public static float DamageRange;
        /// <summary>The last blast, kept after the scope closes. A modded rocket may hit a slime as a player hit beside its own blast.</summary>
        public static Vector3 LastPosition;
        public static float LastRange;
        public static float LastTime = -100f;
        public static ExplosionSource Source = ExplosionSource.Unknown;
        public static EnemyAI? SourceEnemy;

        /// <summary>The cause set by an outer call such as SetExplosion, Detonate or LightningStrike.</summary>
        public static ExplosionSource Context = ExplosionSource.Unknown;
        public static EnemyAI? ContextEnemy;

        public static void Close()
        {
            Active = false;
            SourceEnemy = null;
        }

        public static void Apply()
        {
            var net = NetworkManager.Singleton;
            if (net == null || !net.IsServer) return;
            var cfg = GoodForBusinessPlugin.ModConfig;
            int damage = cfg.ExplosionDamage.Value;
            if (damage <= 0) return;
            var round = StartOfRound.Instance;
            string cause = ExplosionRules.Cause(Source);
            foreach (var goo in GooSpawner.Live.ToArray())
            {
                if (goo == null || goo.isEnemyDead || goo.IsFloating || goo.Captured) continue;
                if (SlimeEjection.IsEjecting(goo.Sync) || SlimeLaunch.IsLaunching(goo.Sync)) continue;
                float dist = DistanceTo(goo, Position);
                if (!ExplosionRules.Hurts(true, dist, DamageRange, damage)) continue;
                if (round != null && Physics.Linecast(Position, goo.transform.position + Vector3.up * 0.4f,
                        round.collidersAndRoomMaskAndDefault, QueryTriggerInteraction.Ignore)) continue;
                if (ModLog.DebugOn)
                    ModLog.Debug($"Explosion hurt slime ({goo.Kind}, stage {goo.SizeStage.Value}): cause {cause}, {damage} damage, distance {dist:0.#} m.");
                goo.ExplosionHit(damage, cause, Position, Source == ExplosionSource.OldBirdMissile ? SourceEnemy : null);
            }
        }

        private static float DistanceTo(BusinessGooAI goo, Vector3 point)
        {
            float best = float.MaxValue;
            foreach (var c in goo.GetComponentsInChildren<Collider>())
            {
                if (c == null || !c.enabled || c.isTrigger) continue;
                best = Mathf.Min(best, Vector3.Distance(point, ColliderPoint.Closest(c, point)));
            }
            return best < float.MaxValue ? best : Vector3.Distance(point, goo.transform.position);
        }
    }

    [HarmonyPatch(typeof(Landmine), nameof(Landmine.SpawnExplosion))]
    internal static class ExplosionOpenPatch
    {
        [HarmonyPrefix]
        [HarmonyPriority(Priority.First)]
        private static void Prefix(Vector3 explosionPosition, float damageRange)
        {
            try
            {
                try
                {
                    ExplosionScope.Active = true;
                    ExplosionScope.Position = explosionPosition;
                    ExplosionScope.DamageRange = damageRange;
                    ExplosionScope.LastPosition = explosionPosition;
                    ExplosionScope.LastRange = damageRange;
                    ExplosionScope.LastTime = Time.time;
                    ExplosionScope.Source = ExplosionScope.Context;
                    ExplosionScope.SourceEnemy = ExplosionScope.ContextEnemy;
                }
                catch (Exception e) { ModLog.WarnEvery("Explosion scope failed: " + e.Message); }
            }
            catch (System.Exception faultEx)
            {
                ModFault.Report("ExplosionOpenPatch.Prefix", faultEx);
            }
        }

        [HarmonyFinalizer]
        private static Exception? Finalizer(Exception? __exception)
        {
            try
            {
                try
                {
                    if (ExplosionScope.Active) ExplosionScope.Apply();
                }
                catch (Exception e) { ModLog.WarnEvery("Explosion slime hit failed: " + e.Message); }
                finally { ExplosionScope.Close(); }
                return __exception;
            }
            catch (System.Exception faultEx)
            {
                ModFault.Report("ExplosionOpenPatch.Finalizer", faultEx);
                return __exception;
            }
        }
    }

    /// <summary>During an explosion the vanilla and FairAI hits on a slime are blocked. The finalizer hurts it once.</summary>
    [HarmonyPatch(typeof(EnemyAI), nameof(EnemyAI.HitEnemyOnLocalClient))]
    internal static class ExplosionBlockHitPatch
    {
        [HarmonyPrefix]
        private static bool Prefix(EnemyAI __instance)
        {
            try
            {
                if (!ExplosionScope.Active) return true;
                return !(__instance is BusinessGooAI goo) || goo.ExplosionHitting;
            }
            catch (System.Exception faultEx)
            {
                ModFault.Report("ExplosionBlockHitPatch.Prefix", faultEx);
                return true;
            }
        }
    }

    /// <summary>Sets the cause for an explosion that an Old Bird, a landmine or lightning starts.</summary>
    internal static class ExplosionContext
    {
        public static void Set(ExplosionSource s, EnemyAI? e = null) { ExplosionScope.Context = s; ExplosionScope.ContextEnemy = e; }
        public static void Clear() => Set(ExplosionSource.Unknown);
    }

    [HarmonyPatch(typeof(RadMechAI), nameof(RadMechAI.SetExplosion))]
    internal static class OldBirdExplosionCausePatch
    {
        [HarmonyPrefix] private static void Prefix(RadMechAI __instance)
        {
            try
            {
                ExplosionContext.Set(ExplosionSource.OldBirdMissile, __instance);
            }
            catch (System.Exception faultEx)
            {
                ModFault.Report("OldBirdExplosionCausePatch.Prefix", faultEx);
            }
        }
        [HarmonyFinalizer] private static Exception? Finalizer(Exception? __exception)
        {
            try
            {
                ExplosionContext.Clear(); return __exception;
            }
            catch (System.Exception faultEx)
            {
                ModFault.Report("OldBirdExplosionCausePatch.Finalizer", faultEx);
                return __exception;
            }
        }
    }

    [HarmonyPatch(typeof(Landmine), nameof(Landmine.Detonate))]
    internal static class LandmineCausePatch
    {
        [HarmonyPrefix] private static void Prefix()
        {
            try
            {
                ExplosionContext.Set(ExplosionSource.Landmine);
            }
            catch (System.Exception faultEx)
            {
                ModFault.Report("LandmineCausePatch.Prefix", faultEx);
            }
        }
        [HarmonyFinalizer] private static Exception? Finalizer(Exception? __exception)
        {
            try
            {
                ExplosionContext.Clear(); return __exception;
            }
            catch (System.Exception faultEx)
            {
                ModFault.Report("LandmineCausePatch.Finalizer", faultEx);
                return __exception;
            }
        }
    }

    [HarmonyPatch(typeof(StormyWeather), nameof(StormyWeather.LightningStrike))]
    internal static class LightningCausePatch
    {
        [HarmonyPrefix] private static void Prefix()
        {
            try
            {
                ExplosionContext.Set(ExplosionSource.Lightning);
            }
            catch (System.Exception faultEx)
            {
                ModFault.Report("LightningCausePatch.Prefix", faultEx);
            }
        }
        [HarmonyFinalizer] private static Exception? Finalizer(Exception? __exception)
        {
            try
            {
                ExplosionContext.Clear(); return __exception;
            }
            catch (System.Exception faultEx)
            {
                ModFault.Report("LightningCausePatch.Finalizer", faultEx);
                return __exception;
            }
        }
    }
}
