using GoodForBusiness.Slimes;
using HarmonyLib;
using UnityEngine;

namespace GoodForBusiness.Patches
{
    [HarmonyPatch(typeof(HoarderBugAI), "Update")]
    internal static class HoarderBugNestPatch
    {
        [HarmonyPostfix]
        private static void Postfix(HoarderBugAI __instance)
        {
            try
            {
                if (!__instance.IsSpawned || !__instance.IsServer || __instance.isEnemyDead
                    || !__instance.choseNestPosition || __instance.nestPosition == Vector3.zero) return;
                NestBabyHost.TryRoll(__instance);
            }
            catch (System.Exception faultEx)
            {
                ModFault.Report("HoarderBugNestPatch.Postfix", faultEx);
            }
        }
    }

    // Another bug's Start can refresh the map list between baby updates.
    [HarmonyPatch(typeof(HoarderBugAI), "SetGoTowardsTargetObject")]
    internal static class HoarderBugNestTargetPatch
    {
        [HarmonyPrefix]
        private static bool Prefix(HoarderBugAI __instance, GameObject foundObject)
        {
            try
            {
                if (foundObject == null || !foundObject.TryGetComponent<BabySlimeItem>(out var baby)
                    || !baby.InOwnNest) return true;
                __instance.targetItem = null;
                return false;
            }
            catch (System.Exception faultEx)
            {
                ModFault.Report("HoarderBugNestTargetPatch.Prefix", faultEx);
                return true;
            }
        }
    }
}
