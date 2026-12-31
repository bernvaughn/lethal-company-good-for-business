using GoodForBusiness.Core;
using HarmonyLib;

namespace GoodForBusiness.Patches
{
    /// <summary>The host saves the first-hour tip record with the save file.</summary>
    [HarmonyPatch(typeof(GameNetworkManager), "SaveGameValues")]
    internal static class FirstTipsSavePatch
    {
        [HarmonyPostfix]
        private static void Postfix(GameNetworkManager __instance)
        {
            try
            {
                try { FirstTips.SaveHost(__instance); }
                catch (System.Exception e) { ModLog.WarnEvery("Could not save the first-time tips: " + e.Message); }
            }
            catch (System.Exception faultEx)
            {
                ModFault.Report("FirstTipsSavePatch.Postfix", faultEx);
            }
        }
    }
}
