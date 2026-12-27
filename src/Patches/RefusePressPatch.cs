using System.Reflection;
using GameNetcodeStuff;
using GoodForBusiness.Slimes;
using HarmonyLib;

namespace GoodForBusiness.Patches
{
    /// <summary>
    /// A refused prompt never fires the trigger, so this watches the interact key. When the local player presses it while
    /// looking at a slime that refuses the held item, the slime shakes its head.
    /// </summary>
    [HarmonyPatch]
    internal static class RefusePressPatch
    {
        private static MethodBase? TargetMethod() => AccessTools.Method(typeof(PlayerControllerB), "Interact_performed");

        private static bool Prepare() => TargetMethod() != null;

        [HarmonyPostfix]
        private static void Postfix(PlayerControllerB __instance)
        {
            var trigger = __instance != null ? __instance.hoveringOverTrigger : null;
            if (trigger == null) return;
            trigger.GetComponentInParent<BabySlime>()?.OnRefusePress(__instance!);
        }
    }
}
