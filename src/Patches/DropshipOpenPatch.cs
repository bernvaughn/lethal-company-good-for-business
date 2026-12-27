using System;
using System.Collections.Generic;
using HarmonyLib;
using UnityEngine;

namespace GoodForBusiness.Patches
{
    /// <summary>
    /// Host only. Records the items that the dropship spawns when its doors open, so a Porter Slime can carry them.
    /// This is the same child-count trick RandomDelivery uses, on vanilla code, so it needs no other mod.
    /// </summary>
    [HarmonyPatch(typeof(ItemDropship), nameof(ItemDropship.OpenShipDoorsOnServer))]
    internal static class DropshipOpenPatch
    {
        /// <summary>Items that came from the dropship this round.</summary>
        public static readonly HashSet<GrabbableObject> Delivered = new HashSet<GrabbableObject>();
        private static int _before;

        [HarmonyPrefix]
        private static void Prefix()
        {
            try
            {
                var props = StartOfRound.Instance != null ? StartOfRound.Instance.propsContainer : null;
                _before = props != null ? props.childCount : 0;
            }
            catch (Exception e) { GoodForBusinessPlugin.Log.LogWarning("[GoodForBusiness] Dropship watch failed: " + e.Message); }
        }

        /// <summary>A new delivery clears an old give-up on every live Porter and shows the Porter in the jobs line.</summary>
        private static void NoteDelivery()
        {
            foreach (var goo in GoodForBusiness.Slimes.GooSpawner.Live)
            {
                if (goo == null || goo.Kind != GoodForBusiness.Core.SlimeType.Porter) continue;
                goo.PorterClearGaveUp();
                GoodForBusiness.Logic.JobCourage.Tally.Seen("Porter");
            }
        }

        [HarmonyPostfix]
        private static void Postfix()
        {
            try
            {
                var props = StartOfRound.Instance != null ? StartOfRound.Instance.propsContainer : null;
                if (props == null) return;
                int added = 0;
                for (int i = _before; i < props.childCount; i++)
                {
                    var g = props.GetChild(i).GetComponent<GrabbableObject>();
                    if (g != null && Delivered.Add(g)) added++;
                }
                if (added > 0) NoteDelivery();
                if (added > 0 && GoodForBusinessPlugin.ModConfig.DebugLogging.Value)
                    GoodForBusinessPlugin.Log.LogInfo($"[GoodForBusiness] Dropship opened: {added} delivered item(s) noted for Porter Slimes.");
            }
            catch (Exception e) { GoodForBusinessPlugin.Log.LogWarning("[GoodForBusiness] Dropship watch failed: " + e.Message); }
        }
    }
}
