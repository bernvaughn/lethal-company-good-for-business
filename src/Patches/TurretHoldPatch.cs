using GoodForBusiness.Slimes;
using HarmonyLib;

namespace GoodForBusiness.Patches
{
    /// <summary>
    /// Every peer. While a Distraction Slime holds a turret off, a vanilla enable (the end of a terminal code cooldown)
    /// does nothing, so the turret never flickers on. The hold itself uses the game's own switch-off.
    /// </summary>
    [HarmonyPatch(typeof(Turret), nameof(Turret.ToggleTurretEnabledLocalClient))]
    internal static class TurretHoldPatch
    {
        [HarmonyPrefix]
        private static bool Prefix(Turret __instance, bool enabled)
        {
            try
            {
                if (!enabled || !TurretAuraHold.IsHeld(__instance)) return true;
                TurretAuraHold.NoteSwallowed(__instance);
                return false;
            }
            catch (System.Exception faultEx)
            {
                ModFault.Report("TurretHoldPatch.Prefix", faultEx);
                return true;
            }
        }
    }
}
