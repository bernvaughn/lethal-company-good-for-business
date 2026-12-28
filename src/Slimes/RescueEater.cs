using System;
using System.Collections;
using GoodForBusiness.Logic;
using Unity.Netcode;
using UnityEngine;

namespace GoodForBusiness.Slimes
{
    /// <summary>
    /// Host only. A too-big Rescue Slime eats a listed spider, digests for a while, and then spits a Silk Bundle.
    /// The rules are in <see cref="RescueRules"/>.
    /// </summary>
    internal static class RescueEater
    {
        /// <summary>Returns true when the slime eats this monster. Called by the danger scan.</summary>
        public static bool TryEat(BusinessGooAI goo, EnemyAI monster, string? name, float dist, bool attacking)
        {
            var cfg = GoodForBusinessPlugin.ModConfig;
            if (goo.Kind != Core.SlimeType.Rescue || !goo.IsTooBig || goo.Sync == null) return false;
            if (monster.NetworkObject == null || !monster.NetworkObject.IsSpawned) return false;
            var list = SlimeCombat.ParseNames(cfg.RescueEatsMonsters.Value);
            if (!RescueRules.ShouldEat(name, list, dist, cfg.RescueEatRangeMeters.Value, attacking, goo.DigestUntil, Time.time)) return false;
            goo.DigestUntil = Time.time + RescueRules.EatShowSeconds + cfg.RescueDigestSeconds.Value;
            if (cfg.DebugLogging.Value)
                GoodForBusinessPlugin.Log.LogInfo($"[GoodForBusiness] Rescue Slime ate '{name}' at {dist:0.0} m ({(attacking ? "it attacked" : "in range")}). Digesting for {cfg.RescueDigestSeconds.Value:0} s.");
            goo.Sync.EatSpiderClientRpc(monster.NetworkObject);
            goo.Sync.HoldHappy(EatShow.MonsterSeconds + 0.5f);
            goo.StartCoroutine(Finish(goo, monster));
            return true;
        }

        private static IEnumerator Finish(BusinessGooAI goo, EnemyAI monster)
        {
            yield return new WaitForSeconds(RescueRules.EatShowSeconds);
            if (monster == null || monster.isEnemyDead) yield break;
            try { monster.KillEnemyServerRpc(true); }
            catch (Exception e)
            {
                GoodForBusinessPlugin.Log.LogWarning($"[GoodForBusiness] The spider would not die by its own call ({e.Message}). Despawning it.");
                try { RoundManager.Instance.DespawnEnemyOnServer(monster.NetworkObject); } catch (Exception) { /* gone already */ }
            }
        }

        /// <summary>Call every AI tick for a too-big Rescue Slime. When the digest ends, it spits a Silk Bundle.</summary>
        public static void Tick(BusinessGooAI goo)
        {
            if (!RescueRules.DigestDone(goo.DigestUntil, Time.time)) return;
            goo.DigestUntil = -1f;
            var cfg = GoodForBusinessPlugin.ModConfig;
            var round = StartOfRound.Instance;
            var item = SilkBundleRegistration.Item;
            if (round == null || item == null || item.spawnPrefab == null)
            {
                GoodForBusinessPlugin.Log.LogWarning("[GoodForBusiness] The Silk Bundle is not registered, so the Rescue Slime has nothing to spit.");
                return;
            }
            try
            {
                int value = RescueRules.ValueFor(RescueRules.ParseValueRange(cfg.SilkBundleValueRange.Value), UnityEngine.Random.value);
                if (MadeItemSpit.TrySpit(goo, item, value, "Rescue Slime", round)) return;
                var landing = EquipmentDrop.FindSpotFor(goo, round, out bool aboard);
                EquipmentDrop.SpitAt(goo, item, landing, aboard, round, value);
                if (cfg.DebugLogging.Value)
                    GoodForBusinessPlugin.Log.LogInfo($"[GoodForBusiness] Rescue Slime spat a Silk Bundle worth {value} to {landing}.");
            }
            catch (Exception e)
            {
                GoodForBusinessPlugin.Log.LogWarning($"[GoodForBusiness] Silk Bundle spit failed: {e.Message}");
            }
        }
    }
}
