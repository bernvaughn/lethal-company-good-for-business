using System.Collections;
using System.Collections.Generic;
using GoodForBusiness.Core;
using GoodForBusiness.Logic;
using Unity.Netcode;
using UnityEngine;

namespace GoodForBusiness.Slimes
{
    /// <summary>A too-big Porter going to open a landed dropship leaps to it in one arc (host picks the spot, every peer draws the flight).</summary>
    public partial class BusinessGooAI
    {
        /// <summary>The lever of the dropship: its first interact trigger, else its centre.</summary>
        internal static Vector3 DropshipLever(ItemDropship ship)
        {
            var t = ship.GetComponentInChildren<InteractTrigger>();
            return t != null ? t.transform.position : ship.transform.position;
        }

        /// <summary>The solid hull of the dropship (non-trigger colliders).</summary>
        internal static Bounds DropshipHull(ItemDropship ship)
        {
            var bounds = new Bounds(ship.transform.position, Vector3.zero);
            foreach (var c in ship.GetComponentsInChildren<Collider>()) if (c != null && !c.isTrigger) bounds.Encapsulate(c.bounds);
            return bounds;
        }

        /// <summary>The radius the body has when full grown, never less than the current one.</summary>
        internal float JobRadius => TargetRadius;

        /// <summary>Host only. True when a leap started. why says what stopped it when it did not.</summary>
        internal bool TryDropshipLeap(StartOfRound round, ItemDropship ship, Vector3 lever, float reach, out float meters, out float seconds, out string why)
        {
            meters = 0f; seconds = 0f; why = "";
            var ship2 = round.elevatorTransform;
            if (_hopper == null || _hopper.IsHopping || ship2 == null) { why = "not ready"; return false; }
            var pos = transform.position;
            float r = TargetRadius;
            var discs = OutsideDiscs(round, this);
            if (round.allPlayerScripts != null)
                foreach (var pl in round.allPlayerScripts)
                    if (pl != null && pl.isPlayerControlled && !pl.isPlayerDead) discs.Add((pl.transform.position.x, pl.transform.position.z, 0.6f));
            var bounds = DropshipHull(ship);
            float shipR = Mathf.Min(8f, Mathf.Max(bounds.extents.x, bounds.extents.z));
            var cands = DropshipLeap.Candidates((lever.x, lever.z), (pos.x, pos.z), reach, r);
            var pick = DropshipLeap.Pick(cands, (lever.x, lever.z), (ship.transform.position.x, ship.transform.position.z, shipR), r, discs, p =>
            {
                var f = FloorAt(round, p.x, lever.y, p.z, ship.transform);
                if (!f.HasValue) return null;
                var g = f.Value;
                if (BodyBlockedAt(g) || WaterSurface.TryFind(g, g.y, out _) || GoodForBusinessAPI.IsWanderBlocked(g) || InDoorLane(round, g, r)) return null;
                return g.y;
            });
            if (!pick.Found) { why = $"no clear spot ({pick.Tried} tried, {pick.NoFloor} no floor, {pick.OnShip} on the ship, {pick.Crowded} crowded)"; return false; }
            var landing = new Vector3(pick.Point.x, pick.Point.y, pick.Point.z);
            if (ShipDoorGate.Blocks(round, pos, landing, DoorCross.Launch)) { why = "the ship door is shut"; return false; }
            float flat = Flat(pos, landing);
            float arcR = Squeeze.ArcRadius(r, GoodForBusinessPlugin.ModConfig.SqueezeMinOpening.Value);
            var peaks = DropshipLeap.Peaks(flat);
            int n = DropshipLeap.ArcSampleCount(flat);
            int idx = LadderJump.FirstClearPeak(T3(pos), pick.Point, peaks, p => LeapArcBlockedAt(round, p, arcR, ship.transform, pos, landing), n);
            if (idx < 0) { why = "no clear arc"; return false; }
            float duration = DropshipLeap.Duration(flat);
            _stuck.NoteHop(Time.time);
            _plan.HopStarted();
            NoteMove(pos, landing, DoorCross.Launch);
            meters = flat;
            seconds = duration;
            LeapClientRpc(ship2.InverseTransformPoint(pos), ship2.InverseTransformPoint(landing), peaks[idx], duration);
            return true;
        }

        /// <summary>Like an arc check, but the dropship never blocks the first samples; near the end it does, so the arc may end beside it but not pass through it.</summary>
        private bool LeapArcBlockedAt(StartOfRound round, (float x, float y, float z) s, float arcR, Transform dropship, Vector3 from, Vector3 to)
        {
            var p = new Vector3(s.x, s.y + arcR, s.z);
            float total = Flat(from, to);
            float done = Mathf.Sqrt((s.x - from.x) * (s.x - from.x) + (s.z - from.z) * (s.z - from.z));
            bool lastTwo = total > 0.01f && done >= total * 0.8f;
            foreach (var col in Physics.OverlapSphere(p, arcR, round.collidersAndRoomMaskAndDefault, QueryTriggerInteraction.Ignore))
            {
                if (col.transform.IsChildOf(dropship) && !lastTwo) continue;
                if (col.transform.IsChildOf(dropship)) return true;
                var facts = BuildingProbe.FactsOf(col, transform, round);
                var size = col.bounds.size;
                float mid = size.x + size.y + size.z - Mathf.Max(size.x, Mathf.Max(size.y, size.z)) - Mathf.Min(size.x, Mathf.Min(size.y, size.z));
                if (LadderJump.ArcBlocks(facts, mid)) return true;
            }
            return false;
        }

        [ClientRpc]
        private void LeapClientRpc(Vector3 fromLocal, Vector3 toLocal, float peak, float duration)
        {
            SlimeLaunch.Cancel(_sync);
            if (_hopper == null) return;
            _hopper.PlayScripted(fromLocal, toLocal, false, peak, duration);
            PlayEject(false);
            StartCoroutine(LeapSounds(duration));
        }

        private IEnumerator LeapSounds(float duration)
        {
            yield return new WaitForSeconds(SlimeSquash.TakeOffSeconds);
            PlayEject(true);
            yield return new WaitForSeconds(duration);
            PlayLaunchPop();
        }
    }
}
