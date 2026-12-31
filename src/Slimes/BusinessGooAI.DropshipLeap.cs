using System.Collections;
using System.Collections.Generic;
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
            if (SuperJumpOn)
            {
                if (!TryCarrierJump(round, lever, CarrierLeg.Dropship, "dropship"))
                {
                    why = "super jump refused";
                    return false;
                }
                meters = Flat(pos, _launchTo!.Value);
                seconds = _lastWindUp + SuperJumpArc.Duration(meters);
                return true;
            }
            if (!IsTooBig) { why = "super jump disabled"; return false; }
            float r = TargetRadius;
            var discs = OutsideDiscs(round, this);
            if (round.allPlayerScripts != null)
                foreach (var pl in round.allPlayerScripts)
                    if (pl != null && pl.isPlayerControlled && !pl.isPlayerDead) discs.Add((pl.transform.position.x, pl.transform.position.z, 0.6f));
            var bounds = DropshipHull(ship);
            var hull = (bounds.min.x, bounds.max.x, bounds.min.z, bounds.max.z);
            var cands = DropshipLeap.Candidates((lever.x, lever.z), (pos.x, pos.z), hull, reach, r);
            float groundY = ship.transform.position.y;
            var pick = DropshipLeap.Pick(cands, (lever.x, lever.z), hull, r, discs, p =>
            {
                var f = FloorAt(round, p.x, groundY, p.z, ship.transform) ?? FloorAt(round, p.x, lever.y, p.z, ship.transform);
                if (!f.HasValue) return (null, LeapReject.NoFloor);
                var g = f.Value;
                if (BodyBlockedAt(g)) return (null, LeapReject.Building);
                if (WaterSurface.TryFind(g, g.y, out _)) return (null, LeapReject.Water);
                if (GoodForBusinessAPI.IsWanderBlocked(g)) return (null, LeapReject.Wander);
                if (InDoorLane(round, g, r)) return (null, LeapReject.DoorLane);
                return (g.y, LeapReject.None);
            });
            if (!pick.Found) { why = $"no clear spot ({pick.Counts()})"; return false; }
            float arcR = Squeeze.ArcRadius(r, GoodForBusinessPlugin.ModConfig.SqueezeMinOpening.Value);
            Vector3 landing = default;
            float[] peaks = System.Array.Empty<float>();
            int idx = -1;
            var misses = new List<string>();
            foreach (var spot in pick.Spots)
            {
                landing = new Vector3(spot.x, spot.y, spot.z);
                if (ShipDoorGate.Blocks(round, pos, landing, DoorCross.Launch)) { misses.Add("ship door shut"); continue; }
                float f = Flat(pos, landing);
                peaks = DropshipLeap.Peaks(f);
                string blocker = "";
                var land = landing;
                idx = LadderJump.FirstClearPeak(T3(pos), (spot.x, spot.y, spot.z), peaks, q =>
                {
                    bool b = LeapArcBlockedAt(round, q, arcR, ship.transform, land, out string name);
                    if (b) blocker = name;
                    return b;
                }, DropshipLeap.ArcSampleCount(f));
                if (idx >= 0) break;
                misses.Add($"{f:0.0} m, {peaks.Length} peaks to {peaks[peaks.Length - 1]:0} m, blocked by {blocker}");
            }
            if (idx < 0) { why = DropshipLeap.ArcMissLine(string.Join("; ", misses)); return false; }
            float flat = Flat(pos, landing);
            float duration = DropshipLeap.Duration(flat);
            _stuck.NoteHop();
            _plan.HopStarted();
            NoteMove(pos, landing, DoorCross.Launch);
            meters = flat;
            seconds = duration;
            LeapClientRpc(ship2.InverseTransformPoint(pos), ship2.InverseTransformPoint(landing), peaks[idx], duration);
            return true;
        }

        /// <summary>Like an arc check, but the dropship hull only blocks away from the landing spot, so the arc may end beside it but not pass through it.</summary>
        private bool LeapArcBlockedAt(StartOfRound round, (float x, float y, float z) s, float arcR, Transform dropship, Vector3 to, out string blocker)
        {
            blocker = "";
            var p = new Vector3(s.x, s.y + arcR, s.z);
            float toLanding = Mathf.Sqrt((s.x - to.x) * (s.x - to.x) + (s.z - to.z) * (s.z - to.z));
            foreach (var col in Physics.OverlapSphere(p, arcR, round.collidersAndRoomMaskAndDefault, QueryTriggerInteraction.Ignore))
            {
                if (col.transform.IsChildOf(dropship))
                {
                    if (toLanding <= 2f * arcR + 1f) continue;
                    blocker = "the dropship " + col.name;
                    return true;
                }
                var facts = BuildingProbe.FactsOf(col, transform, round);
                var size = col.bounds.size;
                float mid = size.x + size.y + size.z - Mathf.Max(size.x, Mathf.Max(size.y, size.z)) - Mathf.Min(size.x, Mathf.Min(size.y, size.z));
                if (LadderJump.ArcBlocks(facts, mid)) { blocker = col.name; return true; }
            }
            return false;
        }

        [ClientRpc]
        private void LeapClientRpc(Vector3 fromLocal, Vector3 toLocal, float peak, float duration)
        {
            try
            {
                SlimeLaunch.Cancel(_sync);
                if (_hopper == null) return;
                _hopper.PlayScripted(fromLocal, toLocal, false, peak, duration);
                PlayEject(false);
                StartCoroutine(LeapSounds(duration));
            }
            catch (System.Exception faultEx)
            {
                ModFault.Report("BusinessGooAI.LeapClientRpc", faultEx, this);
            }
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
