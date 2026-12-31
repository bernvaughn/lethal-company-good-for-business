using GoodForBusiness.Slimes;
using HarmonyLib;

namespace GoodForBusiness.Patches
{
    /// <summary>When the player leaves a save for the main menu, the mod forgets the slimes of that save.</summary>
    [HarmonyPatch(typeof(GameNetworkManager), "Disconnect")]
    internal static class LeaveSavePatch
    {
        [HarmonyPostfix]
        private static void Postfix()
        {
            try
            {
                GooSpawner.ResetForLeave();
                GooRoundEnd.Reset();
            }
            catch (System.Exception faultEx)
            {
                ModFault.Report("LeaveSavePatch.Postfix", faultEx);
            }
        }
    }
}
