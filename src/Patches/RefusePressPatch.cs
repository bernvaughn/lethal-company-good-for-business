using System.Reflection;
using GameNetcodeStuff;
using GoodForBusiness.Slimes;
using HarmonyLib;
using UnityEngine;

namespace GoodForBusiness.Patches
{
    /// <summary>
    /// A refused prompt never fires the trigger, so this watches the interact key. When the local player presses it while
    /// looking at a slime that refuses the held item, the slime shakes its head. The slime comes from the hovered trigger,
    /// or from the mod's own ray when the game does not keep that field set for a trigger that is not interactable.
    /// </summary>
    [HarmonyPatch]
    internal static class RefusePressPatch
    {
        private static MethodBase? TargetMethod() => AccessTools.Method(typeof(PlayerControllerB), "Interact_performed");

        private static bool Prepare() => TargetMethod() != null;

        [HarmonyPostfix]
        private static void Postfix(PlayerControllerB __instance)
        {
            try
            {
                try
                {
                    if (__instance == null) return;
                    var local = GameNetworkManager.Instance != null ? GameNetworkManager.Instance.localPlayerController : null;
                    if (__instance != local) return;
                    var slime = __instance.hoveringOverTrigger != null ? __instance.hoveringOverTrigger.GetComponentInParent<BabySlime>() : null;
                    if (slime == null) slime = RaySlime(__instance);
                    slime?.OnRefusePress(__instance);
                }
                catch (System.Exception e)
                {
                    ModLog.WarnEvery($"Refuse press failed: {e.Message}");
                }
            }
            catch (System.Exception faultEx)
            {
                ModFault.Report("RefusePressPatch.Postfix", faultEx);
            }
        }

        private static BabySlime? RaySlime(PlayerControllerB player)
        {
            var cam = player.gameplayCamera != null ? player.gameplayCamera.transform : null;
            if (cam == null) return null;
            float dist = player.grabDistance > 0f ? player.grabDistance : 5f;
            var hits = Physics.RaycastAll(new Ray(cam.position, cam.forward), dist, player.interactableObjectsMask, QueryTriggerInteraction.Collide);
            System.Array.Sort(hits, (a, b) => a.distance.CompareTo(b.distance));
            foreach (var h in hits)
            {
                var s = h.collider != null ? h.collider.GetComponentInParent<BabySlime>() : null;
                if (s != null) return s;
            }
            return null;
        }
    }
}
