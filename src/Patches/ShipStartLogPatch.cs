using HarmonyLib;

namespace GoodForBusiness.Patches
{
    [HarmonyPatch(typeof(StartOfRound), "Start")]
    internal static class ShipStartLogPatch
    {
        [HarmonyPostfix]
        private static void Postfix(StartOfRound __instance)
        {
            try
            {
                Slimes.SessionGateHost.StartSession();
                Slimes.NestBabyHost.Book.Clear();
                Compat.FarmAndCook.Reset();
                Compat.SoftMods.SelfCheck(__instance);
                ModLog.Debug("Harmony patches active (StartOfRound.Start).");
            }
            catch (System.Exception faultEx)
            {
                ModFault.Report("ShipStartLogPatch.Postfix", faultEx);
            }
        }
    }
}
