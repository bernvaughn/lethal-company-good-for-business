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

        /// <summary>One Porter at a time owns the job of opening the landed dropship.</summary>
        internal static readonly GoodForBusiness.Logic.DropshipClaim Claim = new GoodForBusiness.Logic.DropshipClaim();
        /// <summary>Set round the Porter's own call, so the open postfix can tell it from a player's.</summary>
        internal static bool OpenedByPorter;
        private static float _landedAt = -1f;

        /// <summary>The landed, shut dropship and how long it has lain there. Host only. False when none waits.</summary>
        internal static bool TryGetLanded(out ItemDropship ship, out float landedFor)
        {
            ship = null!;
            landedFor = 0f;
            var d = UnityEngine.Object.FindObjectOfType<ItemDropship>();
            if (d == null || !d.shipLanded || d.shipDoorsOpened || d.deliveringVehicle) { if (d == null || !d.shipLanded) _landedAt = -1f; return false; }
            if (_landedAt < 0f) { _landedAt = Time.time; Claim.Reset(); }
            ship = d;
            landedFor = Time.time - _landedAt;
            return true;
        }

        [HarmonyPatch(typeof(ItemDropship), nameof(ItemDropship.ShipLandedAnimationEvent))]
        internal static class LandedPatch
        {
            [HarmonyPostfix]
            private static void Postfix()
            {
                _landedAt = Time.time;
                Claim.Reset();
            }
        }

        [HarmonyPrefix]
        private static void Prefix()
        {
            try
            {
                if (!OpenedByPorter && Claim.Owner.HasValue && GoodForBusinessPlugin.ModConfig.DebugLogging.Value)
                    GoodForBusinessPlugin.Log.LogInfo("[GoodForBusiness] Porter Slime: a player opened the dropship first.");
                Claim.Reset();
                _landedAt = -1f;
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
                var fresh = new List<GrabbableObject>();
                for (int i = _before; i < props.childCount; i++)
                {
                    var g = props.GetChild(i).GetComponent<GrabbableObject>();
                    if (g != null && Delivered.Add(g)) { added++; fresh.Add(g); }
                }
                if (added > 0) NoteDelivery();
                if (added > 0)
                {
                    GoodForBusinessPlugin.Log.LogInfo($"[GoodForBusiness] Dropship opened: {added} delivered item(s) noted for Porter Slimes.");
                    foreach (var g in fresh)
                    {
                        string name = g.itemProperties != null ? g.itemProperties.itemName : g.name;
                        string? why = g.NetworkObject == null || !g.NetworkObject.IsSpawned ? "not spawned" : GoodForBusiness.Logic.PorterRules.LeftOutWhy(GoodForBusiness.Slimes.PorterRun.Facts(g, true));
                        GoodForBusinessPlugin.Log.LogInfo("[GoodForBusiness] " + GoodForBusiness.Logic.PorterRules.PileLine(name, why));
                    }
                }
            }
            catch (Exception e) { GoodForBusinessPlugin.Log.LogWarning("[GoodForBusiness] Dropship watch failed: " + e.Message); }
        }
    }
}
