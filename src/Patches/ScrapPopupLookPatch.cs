using System;
using GoodForBusiness.Core;
using GoodForBusiness.Slimes;
using HarmonyLib;
using UnityEngine;

namespace GoodForBusiness.Patches
{
    /// <summary>Tilt for the pop-up copy. Flat items would show edge-on without it. The sign and size are unproven until a play test.</summary>
    internal static class ScrapPopupLook
    {
        public const float PopupTilt = 30f;

        public static void Tilt(Transform pivot) => pivot.localRotation = Quaternion.Euler(PopupTilt, 0f, 0f) * pivot.localRotation;
    }

    /// <summary>The item and box index that the prefix saves for the postfix.</summary>
    internal sealed class PopupState
    {
        public GrabbableObject? Item;
        public int Box;
    }

    /// <summary>
    /// The vanilla "collected" pop-up copies the item prefab and draws only the renderers it has. Our code-built items
    /// have none on the prefab, so the frame was empty. After vanilla runs, build the item's look into the copy.
    /// </summary>
    [HarmonyPatch(typeof(HUDManager), nameof(HUDManager.DisplayNewScrapFound))]
    internal static class ScrapPopupLookPatch
    {
        private const int HologramLayer = 5;

        [HarmonyPrefix]
        private static void Prefix(HUDManager __instance, int ___nextBoxIndex, out PopupState __state)
        {
            try
            {
                __state = new PopupState { Box = ___nextBoxIndex };
                try
                {
                    if (__instance.itemsToBeDisplayed != null && __instance.itemsToBeDisplayed.Count > 0)
                        __state.Item = __instance.itemsToBeDisplayed[0];
                }
                catch (Exception e) { ModLog.WarnEvery("Scrap pop-up look (prefix) failed: " + e.Message); }
            }
            catch (System.Exception faultEx)
            {
                ModFault.Report("ScrapPopupLookPatch.Prefix", faultEx);
                __state = default!;
            }
        }

        [HarmonyPostfix]
        private static void Postfix(HUDManager __instance, PopupState __state)
        {
            try
            {
                try
                {
                    var item = __state.Item;
                    int box = __state.Box;
                    if (item == null || !(item is IPopupLook look)) return;
                    var prefab = item.itemProperties != null ? item.itemProperties.spawnPrefab : null;
                    if (prefab == null) return;
                    var boxes = __instance.ScrapItemBoxes;
                    if (boxes == null || box < 0 || box >= boxes.Length) return;
                    var container = boxes[box].itemObjectContainer;
                    if (container == null || container.childCount == 0) return;
                    var copy = container.GetChild(container.childCount - 1);
                    if (copy.GetComponentInChildren<Renderer>(true) != null) return; // the prefab has its own look
                    look.BuildPopupLook(copy, prefab.transform.localScale);
                    foreach (var r in copy.GetComponentsInChildren<Renderer>(true))
                    {
                        var mats = r.sharedMaterials;
                        for (int i = 0; i < mats.Length; i++) mats[i] = __instance.hologramMaterial;
                        r.sharedMaterials = mats;
                        r.rendererPriority = 70;
                        r.gameObject.layer = HologramLayer;
                    }
                }
                catch (Exception e) { ModLog.WarnEvery("Scrap pop-up look failed: " + e.Message); }
            }
            catch (System.Exception faultEx)
            {
                ModFault.Report("ScrapPopupLookPatch.Postfix", faultEx);
            }
        }
    }
}
