using GameNetcodeStuff;
using GoodForBusiness.Slimes;
using HarmonyLib;

namespace GoodForBusiness.Patches
{
    /// <summary>The Company desk does not take a baby slime. It is not scrap.</summary>
    [HarmonyPatch(typeof(DepositItemsDesk), "PlaceItemOnCounter")]
    internal static class DeskRefuseBabySlimePatch
    {
        [HarmonyPrefix]
        private static bool Prefix(PlayerControllerB playerWhoTriggered)
        {
            return !(playerWhoTriggered != null && playerWhoTriggered.currentlyHeldObjectServer is BabySlimeItem);
        }
    }
}
