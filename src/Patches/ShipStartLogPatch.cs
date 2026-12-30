using HarmonyLib;

namespace GoodForBusiness.Patches
{
    [HarmonyPatch(typeof(StartOfRound), "Start")]
    internal static class ShipStartLogPatch
    {
        [HarmonyPostfix]
        private static void Postfix(StartOfRound __instance)
        {
            Slimes.NestBabyHost.Book.Clear();
            Compat.FarmAndCook.Reset();
            Compat.SoftMods.SelfCheck(__instance);
            ModLog.Debug("Harmony patches active (StartOfRound.Start).");
        }
    }
}
