using GoodForBusiness.Slimes;
using HarmonyLib;

namespace GoodForBusiness.Patches
{
    [HarmonyPatch(typeof(GameNetworkManager), "SaveItemsInShip")]
    internal static class GrownSlimeSaveItemsPatch
    {
        [HarmonyPostfix]
        private static void Postfix()
        {
            try
            {
                GrownSlimeStore.Save();
            }
            catch (System.Exception faultEx)
            {
                ModFault.Report("GrownSlimeSaveItemsPatch.Postfix", faultEx);
            }
        }
    }

    [HarmonyPatch(typeof(StartOfRound), "LoadShipGrabbableItems")]
    internal static class GrownSlimeLoadPatch
    {
        [HarmonyPrefix]
        private static void Prefix()
        {
            try { KindConverter.BeginLoad(); GrownSlimeStore.CheckFormat(); }
            catch (System.Exception e) { ModFault.Report("GrownSlimeLoadPatch.Prefix", e); }
        }

        [HarmonyPostfix]
        private static void Postfix()
        {
            try { GrownSlimeStore.Load(); }
            catch (System.Exception e) { ModFault.Report("GrownSlimeLoadPatch.Postfix", e); }
            finally
            {
                try { KindConverter.EndLoad(); }
                catch (System.Exception e) { ModFault.Report("GrownSlimeLoadPatch.Cleanup", e); }
            }
        }
    }

    /// <summary>The game calls this when the crew is fired.</summary>
    [HarmonyPatch(typeof(GameNetworkManager), "ResetSavedGameValues")]
    internal static class GrownSlimeResetSavePatch
    {
        [HarmonyPostfix]
        private static void Postfix()
        {
            try
            {
                GrownSlimeStore.Clear(true); GooBurst.ResetStatics(); Slimes.BusinessGooAI.HurtGate.Reset();
            }
            catch (System.Exception faultEx)
            {
                ModFault.Report("GrownSlimeResetSavePatch.Postfix", faultEx);
            }
        }
    }

    [HarmonyPatch(typeof(StartOfRound), "ResetShip")]
    internal static class GrownSlimeResetShipPatch
    {
        [HarmonyPostfix]
        private static void Postfix()
        {
            try
            {
                GrownSlimeStore.Clear(false);
                Slimes.SlimeEjection.Clear();
                Slimes.SlimeLaunch.Clear();
            }
            catch (System.Exception faultEx)
            {
                ModFault.Report("GrownSlimeResetShipPatch.Postfix", faultEx);
            }
        }
    }
}
