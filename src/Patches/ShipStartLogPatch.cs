using HarmonyLib;

namespace GoodForBusiness.Patches
{
    [HarmonyPatch(typeof(StartOfRound), "Start")]
    internal static class ShipStartLogPatch
    {
        [HarmonyPostfix]
        private static void Postfix(StartOfRound __instance)
        {
            Compat.FarmAndCook.Reset();
            Compat.SoftMods.SelfCheck(__instance);
            GoodForBusinessPlugin.Log.LogInfo("[GoodForBusiness] Harmony patches active (StartOfRound.Start).");
        }
    }
}
