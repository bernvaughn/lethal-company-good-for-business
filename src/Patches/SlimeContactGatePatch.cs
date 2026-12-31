using System;
using System.Collections.Generic;
using GoodForBusiness.Slimes;
using HarmonyLib;
using UnityEngine;

namespace GoodForBusiness.Patches
{
    // Unity runs these callbacks synchronously. Bind the scope to the exact victim, and
    // close it before replaying damage so the slime's own hit and fight-back pass through.
    internal sealed class NativeHits
    {
        private static NativeHits? _current;
        private readonly NativeHits? _previous;
        private readonly EnemyAI _source;
        private readonly BusinessGooAI _victim;
        private string? _call;
        private int _force;
        private bool _kill;

        internal NativeHits(EnemyAI source, BusinessGooAI victim)
        {
            _previous = _current;
            _source = source;
            _victim = victim;
            _current = this;
        }

        private static readonly Dictionary<Type, bool> Attacks = new Dictionary<Type, bool>();

        // Vanilla contact attackers, plus the dog's lunge and the Old Bird's missiles.
        // For a mod an override signals a possible attack. Only a damage call proves a hit.
        internal static bool CanAttack(EnemyAI enemy)
        {
            if (enemy is MouthDogAI || enemy is BushWolfEnemy || enemy is BaboonBirdAI
                || enemy is SandWormAI || enemy is GiantKiwiAI || enemy is RadMechAI) return true;
            var type = enemy.GetType();
            if (type.Assembly == typeof(EnemyAI).Assembly) return false;
            if (Attacks.TryGetValue(type, out bool attacks)) return attacks;
            var callback = type.GetMethod(nameof(EnemyAI.OnCollideWithEnemy), new[] { typeof(Collider), typeof(EnemyAI) });
            attacks = callback != null && callback.DeclaringType != typeof(EnemyAI)
                && callback.GetBaseDefinition().DeclaringType == typeof(EnemyAI);
            Attacks[type] = attacks;
            return attacks;
        }

        internal static bool Capture(EnemyAI target, string call, int force = 0, bool kill = false)
        {
            var hit = _current;
            if (hit == null || hit._victim != target || ExplosionScope.Active) return false;
            if (hit._call == null || kill || force > hit._force)
            {
                hit._call = call;
                hit._force = force;
                hit._kill = kill;
            }
            return true;
        }

        internal void Close(bool succeeded)
        {
            _current = _previous;
            if (succeeded && _call != null && _source != null && _victim != null)
                _victim.ReportMonsterHit(_source, _call, _force, _kill);
        }
    }

    [HarmonyPatch(typeof(EnemyAICollisionDetect), "OnTriggerStay")]
    internal static class SlimeContactGatePatch
    {
        [HarmonyPrefix]
        private static bool Prefix(EnemyAICollisionDetect __instance, Collider other, out NativeHits? __state)
        {
            try
            {
                __state = null;
                var monster = __instance.mainScript;
                if (monster == null || other == null || monster is BusinessGooAI) return true;
                var hit = other.GetComponent<EnemyAICollisionDetect>();
                if (hit == null || !(hit.mainScript is BusinessGooAI goo)) return true;
                // The dog already bites at its mouth once per lunge.
                if (monster is MouthDogAI || monster.isEnemyDead || goo.isEnemyDead || goo.Captured || goo.IsFloating) return false;
                __state = new NativeHits(monster, goo);
                return true;
            }
            catch (System.Exception faultEx)
            {
                ModFault.Report("SlimeContactGatePatch.Prefix", faultEx);
                __state = default!;
                return true;
            }
        }

        [HarmonyFinalizer]
        private static void Finalizer(NativeHits? __state, Exception? __exception)
        {
            try
            {
                __state?.Close(__exception == null);
            }
            catch (System.Exception faultEx)
            {
                ModFault.Report("SlimeContactGatePatch.Finalizer", faultEx);
            }
        }
    }

    // Stop network fan-out before the source context is lost. Direct calls are
    // intercepted in the slime's HitEnemy and KillEnemy overrides.
    [HarmonyPatch(typeof(EnemyAI), nameof(EnemyAI.HitEnemyOnLocalClient))]
    internal static class ContactHitPatch
    {
        [HarmonyPrefix]
        private static bool Prefix(EnemyAI __instance, int force)
        {
            try
            {
                return !NativeHits.Capture(__instance, nameof(EnemyAI.HitEnemyOnLocalClient), force);
            }
            catch (System.Exception faultEx)
            {
                ModFault.Report("ContactHitPatch.Prefix", faultEx);
                return true;
            }
        }
    }

    [HarmonyPatch(typeof(EnemyAI), nameof(EnemyAI.KillEnemyOnOwnerClient))]
    internal static class ContactKillPatch
    {
        [HarmonyPrefix]
        private static bool Prefix(EnemyAI __instance)
        {
            try
            {
                return !NativeHits.Capture(__instance, nameof(EnemyAI.KillEnemyOnOwnerClient), kill: true);
            }
            catch (System.Exception faultEx)
            {
                ModFault.Report("ContactKillPatch.Prefix", faultEx);
                return true;
            }
        }
    }
}
