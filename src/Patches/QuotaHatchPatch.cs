using GoodForBusiness.Egg;
using HarmonyLib;
using Unity.Netcode;

namespace GoodForBusiness.Patches
{
    /// <summary>A met quota calls SetNewProfitQuota on the host and raises timesFulfilledQuota.</summary>
    [HarmonyPatch(typeof(TimeOfDay), "SetNewProfitQuota")]
    internal static class QuotaHatchPatch
    {
        [HarmonyPrefix]
        private static void Prefix(TimeOfDay __instance, out int __state)
        {
            __state = __instance.timesFulfilledQuota;
        }

        [HarmonyPostfix]
        private static void Postfix(TimeOfDay __instance, int __state)
        {
            if (!GoodForBusinessPlugin.ModConfig.EnableMod.Value) return;
            var manager = NetworkManager.Singleton;
            if (manager == null || !manager.IsServer) return;
            if (__instance.timesFulfilledQuota <= __state) return;
            EggHatcher.HatchAllOnShip();
        }
    }
}
