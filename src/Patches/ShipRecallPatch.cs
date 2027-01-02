using System.Collections.Generic;
using GoodForBusiness.Egg;
using GoodForBusiness.Logic;
using GoodForBusiness.Slimes;
using HarmonyLib;
using Unity.Netcode;
using UnityEngine;

namespace GoodForBusiness.Patches
{
    /// <summary>Host only. While active, every grown slime outside walks back to the ship.</summary>
    internal static class ShipRecall
    {
        public static bool Active { get; private set; }
        public static float StartedAt { get; private set; }

        public static float SecondsLeft => Active ? SlimeWander.RecallGraceSeconds - (Time.time - StartedAt) : SlimeWander.RecallGraceSeconds;
        /// <summary>True while a slime may still walk. After the grace time the ship may move, so the host teleports instead.</summary>
        public static bool Walking => Active && SecondsLeft > 0f;

        /// <summary>Spots taken during this recall, so no two slimes get the same one.</summary>
        public static readonly SpotClaims Claims = new SpotClaims();
        /// <summary>Counts recalls. A slime teleports once per generation.</summary>
        public static int Generation { get; private set; }

        private static int _spotFrame = -1, _spotCount;

        internal static int SpotLimit()
        {
            if (_spotFrame != Time.frameCount)
            {
                _spotFrame = Time.frameCount;
                _spotCount = 0;
            }
            return ++_spotCount >= 10 ? ClearSpots.CrowdLimit : int.MaxValue;
        }

        private static List<(float x, float z)> _anchors = new List<(float x, float z)>();
        private static int _anchorCursor;

        /// <summary>
        /// The next landing anchor over the cabin floor, farthest from the door first, then around again.
        /// Null when the cabin has none. A take-off arrival searches for a free spot from here, not from the door.
        /// </summary>
        internal static Vector3? NextAnchor(float y)
        {
            if (_anchors.Count == 0) return null;
            var a = _anchors[_anchorCursor++ % _anchors.Count];
            return new Vector3(a.x, y, a.z);
        }

        private static void BuildAnchors(StartOfRound round)
        {
            _anchors = new List<(float x, float z)>();
            _anchorCursor = 0;
            if (round.shipInnerRoomBounds == null || !ShipExit.TryThresholdWorld(round, out var thr)) return;
            var b = round.shipInnerRoomBounds.bounds;
            if (ShipWalkMap.ShipExtent(out var extent)) b.Encapsulate(extent);
            const float r = 0.5f;
            _anchors = ArrivalSpread.Anchors((b.min.x, b.min.z), (b.max.x, b.max.z), (thr.x, thr.z), r, ShipClearance.DoorKeepOut + r);
        }

        public static void Begin()
        {
            if (Active) return;
            BuildingProbe.ClearFactCache();
            Active = true;
            StartedAt = Time.time;
            Generation++;
            Claims.Clear();
            var round = StartOfRound.Instance;
            if (round == null || !IsHost) return;
            BuildAnchors(round);
            if (DistractTally.Landing.Total > 0)
            {
                ModLog.Debug(DistractTally.Landing.Summary());
                DistractTally.Landing.Reset();
            }
            foreach (var g in GooSpawner.Live.ToArray())
                if (g != null && g.IsSpawned) g.EndDanceStates("ship leaving");
            BusinessGooAI.SkipLogged.Clear();
            BusinessGooAI.ClearFarLogs();
            BusinessGooAI.ResetChases();
            BusinessGooAI.ResetLureWaits();
            // Too-big slimes outside fly back in an arc to their float spot, outside the ship. Never into the room.
            if (ShipChainHost.Enabled) ShipChainHost.Begin(round);
            else
            {
                OrbitFloatHost.MarkLeft();
                OrbitFloatHost.Tick(round, true);
            }
            foreach (var goo in GooSpawner.Live.ToArray())
                if (goo != null && goo.IsSpawned) goo.ClearDoorway(round, true, Claims);
            if (GoodForBusinessPlugin.ModConfig.LaunchOnLanding.Value) TakeOffFlyHome.Begin(round);
        }

        public static void End() => Active = false;

        private static bool IsHost => NetworkManager.Singleton != null && NetworkManager.Singleton.IsServer;

        public static void BeginIfHost() { if (IsHost) Begin(); }

        public static void Finish()
        {
            if (IsHost)
            {
                // The recall walk has ended its trips. Any job still open (a Porter run in orbit, a trip that never got home) ends now.
                foreach (var goo in GooSpawner.Live.ToArray())
                    if (goo != null && goo.IsSpawned && StartOfRound.Instance != null) goo.EndLeftoverJobs(StartOfRound.Instance, "ship left");
                ModLog.Debug(JobCourage.Tally.Line());
                JobCourage.Tally.Reset();
                ModLog.Debug(SlimeThrow.Tally.Line());
                SlimeThrow.Tally.Reset();
                if (DropshipOpenPatch.Tally.Seen > 0) ModLog.Debug(DropshipOpenPatch.Tally.Line());
                DropshipOpenPatch.Tally.Reset();
            }
            if (IsHost && StartOfRound.Instance != null)
            {
                if (ShipChainHost.Enabled) ShipChainHost.Finish(StartOfRound.Instance);
                else
                {
                    OrbitFloatHost.MarkLeft();
                    OrbitFloatHost.Tick(StartOfRound.Instance, true);
                }
            }
            if (IsHost)
                foreach (var sync in SlimeNetworkSync.All.ToArray())
                    if (sync != null) sync.ResolveCaptureAtTakeoff();
            if (IsHost)
                foreach (var goo in GooSpawner.Live.ToArray())
                    if (goo != null && goo.IsSpawned) goo.TeleportToShipIfOutside(SlimeLaunch.IsLaunching(goo.Sync) ? "flight did not finish before the ship left" : "still outside at ship-has-left");
            End();
        }
    }

    [HarmonyPatch(typeof(StartOfRound), "ShipLeave")]
    internal static class ShipLeavePatch
    {
        [HarmonyPostfix] private static void Postfix()
        {
            try
            {
                ShipRecall.BeginIfHost();
            }
            catch (System.Exception faultEx)
            {
                ModFault.Report("ShipLeavePatch.Postfix", faultEx);
            }
        }
    }

    [HarmonyPatch(typeof(StartOfRound), "ShipLeaveAutomatically")]
    internal static class ShipLeaveAutomaticallyPatch
    {
        [HarmonyPrefix] private static void Prefix()
        {
            try
            {
                ShipRecall.BeginIfHost();
            }
            catch (System.Exception faultEx)
            {
                ModFault.Report("ShipLeaveAutomaticallyPatch.Prefix", faultEx);
            }
        }
    }

    [HarmonyPatch(typeof(StartOfRound), "ShipHasLeft")]
    internal static class ShipHasLeftPatch
    {
        [HarmonyPrefix] private static void Prefix()
        {
            try
            {
                ShipRecall.Finish();
            }
            catch (System.Exception faultEx)
            {
                ModFault.Report("ShipHasLeftPatch.Prefix", faultEx);
            }
        }
        [HarmonyPostfix] private static void Postfix()
        {
            try
            {
                NestBabyHost.Book.Clear();
                EggHatcher.OnTakeOff();
            }
            catch (System.Exception faultEx)
            {
                ModFault.Report("ShipHasLeftPatch.Postfix", faultEx);
            }
        }
    }
}
