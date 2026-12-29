using System.Collections;
using GoodForBusiness.Compat;
using GoodForBusiness.Core;
using GoodForBusiness.Logic;
using Unity.Netcode;
using UnityEngine;

namespace GoodForBusiness.Slimes
{
    /// <summary>Host only. A too-big Cooking Slime brings back raw ingredients on each landing on a moon.</summary>
    internal static class CookingForage
    {
        private const float FirstDelay = 5f, Gap = 4f;

        public static void OnShipLanded()
        {
            FarmAndCook.OnLanding();
            var net = NetworkManager.Singleton;
            var cfg = GoodForBusinessPlugin.ModConfig;
            if (net == null || !net.IsServer || !cfg.EnableMod.Value) return;
            var round = StartOfRound.Instance;
            if (round == null || round.currentLevel == null || ItemPool.IsCompanyScene(round.currentLevel.sceneName)) return;

            foreach (var goo in GooSpawner.Live.ToArray())
            {
                if (goo == null || !goo.IsSpawned || goo.isEnemyDead) continue;
                if (goo.Kind != SlimeType.Cooking || !goo.IsTooBig || goo.AbilityUsedToday) continue;
                // Mark first, so a reload on the same day cannot repeat it.
                goo.AbilityUsedToday = true;
                int count = CookingRules.ForageCount(cfg.CookingForageCountPerSizeStage.Value, goo.SizeStage.Value);
                var slime = goo;
                if (count > 0) PendingSpits.Add(slime, () => slime.StartCoroutine(Forage(slime, count)));
            }
            GrownSlimeStore.Save();
        }

        private static IEnumerator Forage(BusinessGooAI goo, int count)
        {
            yield return new WaitForSeconds(FirstDelay);
            var pool = FarmAndCook.ForagePool(out var items);
            if (pool == null || pool.Count == 0)
            {
                GoodForBusinessPlugin.Log.LogWarning("[GoodForBusiness] The Cooking Slime found nothing to forage (no ingredient items, or the recipes cannot be read).");
                yield break;
            }
            var round = StartOfRound.Instance;
            bool debug = GoodForBusinessPlugin.ModConfig.DebugLogging.Value;
            for (int i = 0; i < count; i++)
            {
                if (goo == null || goo.isEnemyDead || !goo.IsSpawned || round == null || round.shipIsLeaving) yield break;
                int pick = CookingRules.PickForage(pool, Random.Range(0, 1000000), Random.Range(0, 1000000));
                if (pick < 0) yield break;
                var entry = pool[pick];
                var item = items[entry.Index];
                float mult = RoundManager.Instance != null ? RoundManager.Instance.scrapValueMultiplier : EggKinds.VanillaScrapValueMultiplier;
                int value = Mathf.Max(1, (int)(Random.Range(item.minValue, item.maxValue) * mult));
                SlimeSpit.Spawn(goo, item, value, "Cooking Slime", round, debug);
                if (debug)
                    GoodForBusinessPlugin.Log.LogInfo($"[GoodForBusiness] Cooking Slime foraged {item.itemName} (type {entry.Type}).");
                yield return new WaitForSeconds(Gap);
            }
        }
    }
}
