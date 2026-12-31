using GameNetcodeStuff;
using GoodForBusiness.Slimes;
using HarmonyLib;

namespace GoodForBusiness.Patches
{
    /// <summary>Clears a ghost item (a destroyed object left in a slot) when the player selects a slot, drops or picks up.</summary>
    [HarmonyPatch(typeof(PlayerControllerB), "SwitchToItemSlot")]
    internal static class GhostSwitchPatch
    {
        [HarmonyPrefix]
        private static void Prefix(PlayerControllerB __instance)
        {
            try
            {
                GhostSlots.Sweep(__instance);
            }
            catch (System.Exception faultEx)
            {
                ModFault.Report("GhostSwitchPatch.Prefix", faultEx);
            }
        }
    }

    [HarmonyPatch(typeof(PlayerControllerB), "BeginGrabObject")]
    internal static class GhostGrabPatch
    {
        [HarmonyPrefix]
        private static void Prefix(PlayerControllerB __instance)
        {
            try
            {
                GhostSlots.Sweep(__instance);
            }
            catch (System.Exception faultEx)
            {
                ModFault.Report("GhostGrabPatch.Prefix", faultEx);
            }
        }
    }

    [HarmonyPatch(typeof(PlayerControllerB), "Discard_performed")]
    internal static class GhostDiscardPatch
    {
        [HarmonyPrefix]
        private static void Prefix(PlayerControllerB __instance)
        {
            try
            {
                GhostSlots.Sweep(__instance);
            }
            catch (System.Exception faultEx)
            {
                ModFault.Report("GhostDiscardPatch.Prefix", faultEx);
            }
        }
    }
}
