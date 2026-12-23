using HarmonyLib;

namespace GoodForBusiness.Patches
{
    [HarmonyPatch(typeof(StartOfRound), "Start")]
    internal static class ShipStartLogPatch
    {
        [HarmonyPostfix]
        private static void Postfix()
        {
            GoodForBusinessPlugin.Log.LogInfo("[GoodForBusiness] Harmony patches active (StartOfRound.Start).");
        }
    }
}
