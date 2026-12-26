using System;
using GoodForBusiness.Slimes;
using HarmonyLib;

namespace GoodForBusiness.Patches
{
    /// <summary>The ship has landed. Each grown Equipment Slime spits out one item. Each grown Banana Slime spits out bananas. Host only, checked inside.</summary>
    [HarmonyPatch(typeof(StartOfRound), "OnShipLandedMiscEvents")]
    internal static class EquipmentDropLandedPatch
    {
        [HarmonyPostfix]
        private static void Postfix()
        {
            try { EquipmentDrop.OnShipLanded(); }
            catch (Exception e) { GoodForBusinessPlugin.Log.LogWarning($"[GoodForBusiness] Landing drop failed: {e.Message}"); }
            try { CasinoChips.OnShipLanded(); }
            catch (Exception e) { GoodForBusinessPlugin.Log.LogWarning($"[GoodForBusiness] Casino chip drop failed: {e.Message}"); }
            try { BananaDrop.OnShipLanded(); }
            catch (Exception e) { GoodForBusinessPlugin.Log.LogWarning($"[GoodForBusiness] Banana drop failed: {e.Message}"); }
            try { CookingForage.OnShipLanded(); }
            catch (Exception e) { GoodForBusinessPlugin.Log.LogWarning($"[GoodForBusiness] Cooking forage failed: {e.Message}"); }
        }
    }

    /// <summary>A new day starts. Every slime may use its daily ability again.</summary>
    [HarmonyPatch(typeof(StartOfRound), "PassTimeToNextDay")]
    internal static class EquipmentDropNewDayPatch
    {
        [HarmonyPostfix]
        private static void Postfix()
        {
            try { GrownSlimeStore.StartNewDay(); }
            catch (Exception e) { GoodForBusinessPlugin.Log.LogWarning($"[GoodForBusiness] New day reset failed: {e.Message}"); }
        }
    }
}
