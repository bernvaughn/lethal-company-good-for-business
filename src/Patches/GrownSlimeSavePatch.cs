using GoodForBusiness.Slimes;
using HarmonyLib;

namespace GoodForBusiness.Patches
{
    [HarmonyPatch(typeof(GameNetworkManager), "SaveItemsInShip")]
    internal static class GrownSlimeSaveItemsPatch
    {
        [HarmonyPostfix]
        private static void Postfix() => GrownSlimeStore.Save();
    }

    [HarmonyPatch(typeof(StartOfRound), "LoadShipGrabbableItems")]
    internal static class GrownSlimeLoadPatch
    {
        [HarmonyPrefix]
        private static void Prefix() => KindConverter.BeginLoad();

        [HarmonyPostfix]
        private static void Postfix()
        {
            GrownSlimeStore.Load();
            KindConverter.EndLoad();
        }
    }

    /// <summary>The game calls this when the crew is fired.</summary>
    [HarmonyPatch(typeof(GameNetworkManager), "ResetSavedGameValues")]
    internal static class GrownSlimeResetSavePatch
    {
        [HarmonyPostfix]
        private static void Postfix() { GrownSlimeStore.Clear(true); GooBurst.ResetStatics(); Slimes.BusinessGooAI.HurtGate.Reset(); }
    }

    [HarmonyPatch(typeof(StartOfRound), "ResetShip")]
    internal static class GrownSlimeResetShipPatch
    {
        [HarmonyPostfix]
        private static void Postfix()
        {
            GrownSlimeStore.Clear(false);
            Slimes.SlimeEjection.Clear();
            Slimes.SlimeLaunch.Clear();
        }
    }
}
