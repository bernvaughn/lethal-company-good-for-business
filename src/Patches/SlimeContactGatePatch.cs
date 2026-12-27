using GoodForBusiness.Slimes;
using HarmonyLib;
using UnityEngine;

namespace GoodForBusiness.Patches
{
    /// <summary>
    /// A monster touching a slime does nothing. The vanilla touch hit (for example the dog's OnCollideWithEnemy) never reaches a slime.
    /// Damage comes only from a real attack, see MonsterAttacks. Player collisions pass.
    /// </summary>
    [HarmonyPatch(typeof(EnemyAICollisionDetect), "OnTriggerStay")]
    internal static class SlimeContactGatePatch
    {
        [HarmonyPrepare]
        private static bool Prepare() => AccessTools.Method(typeof(EnemyAICollisionDetect), "OnTriggerStay", new[] { typeof(Collider) }) != null;

        [HarmonyPrefix]
        private static bool Prefix(EnemyAICollisionDetect __instance, Collider other)
        {
            try
            {
                if (__instance.mainScript is BusinessGooAI || other == null) return true;
                var hit = other.GetComponentInParent<EnemyAICollisionDetect>();
                return !(hit != null && hit.mainScript is BusinessGooAI);
            }
            catch { return true; }
        }
    }
}
