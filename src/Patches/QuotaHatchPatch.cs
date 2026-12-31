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
            try
            {
                __state = __instance.timesFulfilledQuota;
            }
            catch (System.Exception faultEx)
            {
                ModFault.Report("QuotaHatchPatch.Prefix", faultEx);
                __state = default!;
            }
        }

        [HarmonyPostfix]
        private static void Postfix(TimeOfDay __instance, int __state)
        {
            try
            {
                if (!GoodForBusinessPlugin.ModConfig.EnableMod.Value) return;
                var manager = NetworkManager.Singleton;
                if (manager == null || !manager.IsServer) return;
                if (__instance.timesFulfilledQuota <= __state) return;
                EggHatcher.HatchAllOnShip();
            }
            catch (System.Exception faultEx)
            {
                ModFault.Report("QuotaHatchPatch.Postfix", faultEx);
            }
        }
    }
}
