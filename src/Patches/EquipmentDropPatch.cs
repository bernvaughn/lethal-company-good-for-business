using System;
using GoodForBusiness.Slimes;
using HarmonyLib;

namespace GoodForBusiness.Patches
{
    /// <summary>The ship has landed. Each grown Equipment Slime spits out one item. Host only, checked inside.</summary>
    [HarmonyPatch(typeof(StartOfRound), "OnShipLandedMiscEvents")]
    internal static class EquipmentDropLandedPatch
    {
        [HarmonyPostfix]
        private static void Postfix()
        {
            try
            {
                try { SessionGateHost.OnShipLanded(); }
                catch (Exception e) { ModLog.Warn($"Session gate failed: {e.Message}"); }
                try { EquipmentDrop.OnShipLanded(); }
                catch (Exception e) { ModLog.Warn($"Landing drop failed: {e.Message}"); }
                try { CasinoChips.OnShipLanded(); }
                catch (Exception e) { ModLog.Warn($"Casino chip drop failed: {e.Message}"); }
                try { CookingForage.OnShipLanded(); }
                catch (Exception e) { ModLog.Warn($"Cooking forage failed: {e.Message}"); }
            }
            catch (System.Exception faultEx)
            {
                ModFault.Report("EquipmentDropLandedPatch.Postfix", faultEx);
            }
        }
    }

    /// <summary>A new day starts. Every slime may use its daily ability again.</summary>
    [HarmonyPatch(typeof(StartOfRound), "PassTimeToNextDay")]
    internal static class EquipmentDropNewDayPatch
    {
        [HarmonyPostfix]
        private static void Postfix()
        {
            try
            {
                try { GrownSlimeStore.StartNewDay(); }
                catch (Exception e) { ModLog.Warn($"New day reset failed: {e.Message}"); }
            }
            catch (System.Exception faultEx)
            {
                ModFault.Report("EquipmentDropNewDayPatch.Postfix", faultEx);
            }
        }
    }
}
