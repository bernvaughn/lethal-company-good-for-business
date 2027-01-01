using System.Collections.Generic;
using GameNetcodeStuff;
using GoodForBusiness.Logic;
using GoodForBusiness.Slimes;
using HarmonyLib;
using Unity.Netcode;
using UnityEngine;

namespace GoodForBusiness.Patches
{
    /// <summary>Host memory of when each item was picked up, for the feed guard.</summary>
    [HarmonyPatch(typeof(PlayerControllerB), "GrabObjectClientRpc")]
    internal static class GrabTimePatch
    {
        [HarmonyPostfix]
        private static void Postfix(object[] __args)
        {
            try
            {
                foreach (var a in __args)
                {
                    if (a is NetworkObjectReference r && r.TryGet(out var no)) { HandStates.NoteGrabbed(no.NetworkObjectId); return; }
                }
            }
            catch (System.Exception faultEx)
            {
                ModFault.Report("GrabTimePatch.Postfix", faultEx);
            }
        }
    }

    /// <summary>
    /// If the grabbed item is gone while the grab animation flag is still set, the game's GrabObject coroutine threw and
    /// never cleared its state. The local player would lose the interact key for good. Clear it like the end of GrabObject.
    /// </summary>
    [HarmonyPatch(typeof(PlayerControllerB), "Update")]
    internal static class GrabRecoverPatch
    {
        private static readonly StuckGrab Watch = new StuckGrab();

        private static readonly System.Reflection.FieldInfo? CoroutineField = AccessTools.Field(typeof(PlayerControllerB), "grabObjectCoroutine");

        /// <summary>
        /// Everything BeginGrabObject or GrabObject set before the throw and only clears at its end (decompile of
        /// the game's PlayerControllerB). The carry weight is not touched: DestroyItemInSlot already took the weight off.
        /// It does not depend on any other fix mod being present or absent.
        /// </summary>
        private static void ClearGrabState(PlayerControllerB p)
        {
            string? itemAnim = null;
            try { itemAnim = p.currentlyGrabbingObject?.itemProperties?.grabAnim; } catch { }
            p.isGrabbingObjectAnimation = false;
            p.currentlyGrabbingObject = null;
            p.grabInvalidated = false;
            p.grabbedObjectValidated = false;
            p.twoHanded = false;
            p.isHoldingObject = p.currentlyHeldObjectServer != null;
            try
            {
                if (CoroutineField?.GetValue(p) is Coroutine c) p.StopCoroutine(c);
                CoroutineField?.SetValue(p, null);
            }
            catch { }
            var anim = p.playerBodyAnimator;
            if (anim != null)
            {
                anim.SetBool("Grab", false);
                anim.SetBool("GrabValidated", false);
                anim.SetBool("GrabInvalidated", false);
                anim.SetBool("cancelHolding", false);
                anim.ResetTrigger("Throw");
                if (!string.IsNullOrEmpty(itemAnim)) { try { anim.SetBool(itemAnim, false); } catch { } }
            }
            if (p.cursorIcon != null) p.cursorIcon.enabled = true;
            if (p.cursorTip != null) p.cursorTip.text = "";
            if (HUDManager.Instance != null && p.IsOwner) HUDManager.Instance.holdingTwoHandedItem.enabled = false;
        }

        [HarmonyPostfix]
        private static void Postfix(PlayerControllerB __instance)
        {
            try
            {
                if (!__instance.IsOwner || !__instance.isPlayerControlled) return;
                bool gone = __instance.currentlyGrabbingObject == null;
                if (!Watch.Step(__instance.isGrabbingObjectAnimation, gone, Time.deltaTime)) return;
                ClearGrabState(__instance);
                GhostSlots.Sweep(__instance);
                ModLog.Warn("A grab never finished (the grabbed item is gone, likely destroyed during the pickup). Cleared isGrabbingObjectAnimation, currentlyGrabbingObject, grabInvalidated, grabbedObjectValidated, twoHanded, grabObjectCoroutine, the animator grab bools and the cursor, so the interact key works again.");
            }
            catch (System.Exception faultEx)
            {
                ModFault.Report("GrabRecoverPatch.Postfix", faultEx);
            }
        }
    }
}
