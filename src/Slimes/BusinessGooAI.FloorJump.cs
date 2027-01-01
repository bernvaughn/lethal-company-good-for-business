using System.Collections.Generic;
using GoodForBusiness.Core;
using GoodForBusiness.Logic;
using Unity.Netcode;
using UnityEngine;

namespace GoodForBusiness.Slimes
{
    public enum FloorJumpReason { Route, Stuck }

    /// <summary>Slimes change ship floors by a visible jump, down and up. Host picks the landing, every player sees the arc.</summary>
    public partial class BusinessGooAI
    {
        private readonly FloorStall _stall = new FloorStall();
        private Vector3 _stallTarget;
        private float _lastStallNote = -100f;
        private readonly FloorSearchGate _search = new FloorSearchGate();
        private readonly PickProgress _pickProgress = new PickProgress();
        internal static readonly FloorSearchStats SearchStats = new FloorSearchStats();
        private static readonly int[] FloorSearchByMode = new int[8];
        /// <summary>Counted work: floor jump searches by the mode of the slime that ran one (Idle, Out, Returning, ToDoor, Inside, ToDeck).</summary>
        internal static string FloorSearchSplit() => $"floor jump searches Idle {FloorSearchByMode[(int)Mode.Idle]}, Out {FloorSearchByMode[(int)Mode.Out]}, Returning {FloorSearchByMode[(int)Mode.Returning]}, ToDoor {FloorSearchByMode[(int)Mode.ToDoor]}, Inside {FloorSearchByMode[(int)Mode.Inside]}, ToDeck {FloorSearchByMode[(int)Mode.ToDeck]}";

        /// <summary>The job term of this slime for the search counters: none, Casino, Porter, Forager, Scavenger, trip.</summary>
        private int SearchTerm() =>
            Casino != null && Casino.Active ? 1 : Porter != null && Porter.Active ? 2 : JobBusy ? (Kind == SlimeType.Forager ? 3 : 4) : 0;
        private string _lastJumpRefusal = "";
        private Vector3? _floorJumpBlockedGoal;
        private int _nodeWaits;
        private readonly LastResortGate _gate = new LastResortGate();
        private float _anchorY = float.NaN;
        private Vector3 _floorDest;
        private bool _lastResortLogged;
        private readonly WrongFloorClock _wrongFloor = new WrongFloorClock();
        private bool _fallbackLogged;

        /// <summary>The spot on another floor this slime wants to reach, or null. Fills the own-floor walk when no map leg exists.</summary>
        private Vector3? FloorTarget(StartOfRound round, Vector3 pos, bool aboard, ref List<Vector3>? leg, ref HopRules rules)
        {
            if (!GoodForBusinessPlugin.ModConfig.JumpBetweenFloors.Value || IsTooBig || InFacility || !aboard || !ShipWalkMap.Ready) return null;
            if (_idleGoal && GoalIs3())
            {
                // An idle goal on another floor walks the stairs by the map leg. No floor jump search for a wander.
                if (leg == null && FloorJump.OtherFloor(pos.y, _goal3!.Value.y))
                {
                    if (ShipWalkMap.Approach(pos, _goal3.Value, out var idleWalk) && idleWalk.Count > 0) { leg = idleWalk; rules = new HopRules { KeepFromDoor = true, Leg = true }; }
                    else { _idleGoal = false; _plan.Rest(RestSeconds()); }
                }
                return null;
            }
            bool needs = FloorSearchGate.NeedsTarget(_mode == Mode.Idle, FloorReason());
            if (!needs)
            {
                // Idle with no trip: the map leg walks the stairs. No floor target, no search.
                if (leg != null || GoalIs3()) SearchStats.Skip(FloorSkip.Idle);
                return null;
            }
            if (leg != null)
            {
                var corners = new List<(float x, float y, float z)>();
                foreach (var c in leg) corners.Add((c.x, c.y, c.z));
                int i = FloorJump.FirstOtherFloorCorner(pos.y, corners);
                _floorDest = leg[leg.Count - 1];
                return i >= 0 ? leg[i] : (Vector3?)null;
            }
            Vector3 target;
            if (_mode == Mode.Out || _mode == Mode.ToDoor)
            {
                // A slime heading out only ever drops down. Never back inside from the doorway.
                target = ShipWalkMap.InsideDoor(round);
                if (target.y > pos.y || ShipClearance.DoorZone(pos, TargetRadius)) return null;
                if (round.shipInnerRoomBounds != null && !round.shipInnerRoomBounds.bounds.Contains(pos)) return null;
            }
            else if (GoalIs3()) target = _goal3!.Value;
            else return null;
            if (!FloorJump.OtherFloor(pos.y, target.y)) return null;
            _floorDest = target;
            if (ShipWalkMap.Approach(pos, target, out var walk) && walk.Count > 0)
            {
                leg = walk;
                rules = new HopRules { KeepFromDoor = true, Leg = true };
            }
            return target;
        }

        /// <summary>Host only. Tries a route jump toward the floor target, and a stuck jump when no progress was made for a while.</summary>
        private bool TryFloorTarget(StartOfRound round, Vector3 pos, Vector3 target)
        {
            if (_hopper == null || _hopper.IsHopping) return false;
            if (CrowdResting(round)) return false;
            if (Time.time - _lastStallNote > 20f) _search.Reset();
            if (Time.time - _lastStallNote > 20f || Flat(target, _stallTarget) > 1.5f) _stall.Reset();
            _search.NotePair(pos.y, target.y);
            _stallTarget = target;
            _lastStallNote = Time.time;
            bool progress = _stall.Note(Flat(pos, target), Time.time);
            _wrongFloor.Note(Time.time, pos.y, target.y);
            if (progress) _wrongFloor.Reset(); // walking the stairs counts as getting there
            bool due = _stall.Due(Time.time, GoodForBusinessPlugin.ModConfig.FloorJumpAfterSeconds.Value);
            var skip = _search.Check(Time.time, due);
            if (skip.HasValue) { SearchStats.Skip(skip.Value); return false; }
            if (DriveDeadline.Expired) return true;
            _search.Begin(Time.time, due);
            SearchStats.Ask(due, (int)_mode, SearchTerm());
            if (!due)
            {
                if (TryFloorJump(round, pos, target, FloorJumpReason.Route) || DriveDeadline.Expired) return true;
                return (LastResortDue() && TryLastResort(round, pos, target)) || TryWrongFloorFallback(round, pos, target);
            }
            if (TryFloorJump(round, pos, target, FloorJumpReason.Stuck) || DriveDeadline.Expired) return true;
            if (DriveDeadline.Expired || (LastResortDue() && TryLastResort(round, pos, target)) || DriveDeadline.Expired) return true;
            if (TryWrongFloorFallback(round, pos, target) || DriveDeadline.Expired) return true;
            // No clear landing for this size: keep the floor and wander on it.
            if (!_floorJumpBlockedGoal.HasValue || Flat(_floorJumpBlockedGoal.Value, target) > 1.5f)
            {
                _floorJumpBlockedGoal = target;
                if (ModLog.DebugOn)
                    ModLog.DebugEvery($"Slime keeps its floor: no clear landing, size stage {SizeStage.Value}, {_lastJumpRefusal}.");
            }
            _stall.Reset();
            if (_mode != Mode.Out && _mode != Mode.ToDoor && _mode != Mode.Returning
                && ShipWalkMap.TryPickSpot(pos, 1.5f, ShipExit.TryThresholdWorld(round, out var exitThr) ? exitThr : (Vector3?)null, 2f, _rng, out var own, true, FloorPick.Any, BodyRadius))
            {
                SetGoal3(own, false);
                return true;
            }
            return false;
        }

        private bool TryFloorJump(StartOfRound round, Vector3 pos, Vector3 target, FloorJumpReason reason)
        {
            using var timer = FrameWatch.Time("floor jump search");
            FloorSearchByMode[(int)_mode]++;
            if (_hopper == null || _hopper.IsHopping || round.elevatorTransform == null) return false;
            bool stuck = reason == FloorJumpReason.Stuck;
            float r = TargetRadius;
            var ship = round.elevatorTransform;
            var spots = SharedSpots(pos, target, r);
            if (spots == null) { _search.Skipped(); return false; }
            int behindDoor = spots.RemoveAll(s => !DriveDeadline.Expired && ShipDoorGate.Blocks(round, pos, new Vector3(s.X, s.Y, s.Z), stuck ? DoorCross.StuckJump : DoorCross.FloorJump, false));
            var slimes = SlimeHopper.CollectDiscs(transform, target.y);
            var players = new List<(float x, float z, float r)>();
            if (round.allPlayerScripts != null)
                foreach (var pl in round.allPlayerScripts)
                    if (pl != null && pl.isPlayerControlled && !pl.isPlayerDead && !FloorJump.OtherFloor(target.y, pl.transform.position.y))
                        players.Add((pl.transform.position.x, pl.transform.position.z, SlimeHopper.PlayerRadius));
            int mask = ShipClearance.BodyMask(round);
            var tally = new JumpTally();
            float squeezeFactor = GoodForBusinessPlugin.ModConfig.SqueezeMinOpening.Value;
            float arcR = Squeeze.ArcRadius(r, squeezeFactor);
            bool Arc(LandingSpot s)
            {
                var land = new Vector3(s.X, s.Y, s.Z);
                float peak = FloorJump.Peak(pos.y, s.Y);
                for (int k = 1; k <= 12; k++)
                {
                    if (DriveDeadline.Expired) return false;
                    float t = k / 13f;
                    if (t < 0.1f || t > 0.9f) continue;
                    var p = Vector3.Lerp(pos, land, t) + Vector3.up * (FloorJump.ArcHeight(t, peak) + arcR);
                    int hits = Physics.OverlapSphereNonAlloc(p, arcR, FloorArcHits, mask, QueryTriggerInteraction.Ignore);
                    if (hits == FloorArcHits.Length) return false;
                    for (int i = 0; i < hits; i++)
                        if (!FloorArcHits[i].transform.IsChildOf(transform)) return false;
                }
                return true;
            }
            Collider? blocker = null;
            bool Body(LandingSpot s)
            {
                bool clear = ShipClearance.IsBodyClear(new Vector3(s.X, s.Y, s.Z), s.Y, r, TargetProbe, transform, out var hit, ShipWalkMap.StepAllowance);
                if (!clear && blocker == null) blocker = hit;
                return clear;
            }
            _pickProgress.Next = _search.ResumeFrom(Time.frameCount, (pos.x, pos.y, pos.z), (target.x, target.z));
            int pick;
            using (FrameWatch.Time("floor jump search > candidates"))
                pick = FloorJump.Pick(spots, (pos.x, pos.y, pos.z), (_floorDest.x, _floorDest.z), r,
                    stuck ? float.MaxValue : FloorJump.Reach(r), players, slimes, Body, Arc, tally, stuck, squeezeFactor, _lastFloorCrowded ? 8 : FloorJump.MaxChecks, _pickProgress);
            bool log = ModLog.DebugOn;
            var local = ship.InverseTransformPoint(pos);
            if (DriveDeadline.Expired)
            {
                // The turn limit ended the search. It continues at the next candidate on a later turn. It never starts again from zero.
                SearchStats.EndedByLimit();
                _search.EndedByLimit(Time.time, Time.frameCount, (pos.x, pos.y, pos.z), (target.x, target.z), _pickProgress.Next);
                return false;
            }
            _search.Finished();
            SearchStats.Picked(NetworkObjectId, pick < 0 ? -1 : (long)(spots[pick].X * 1000f) * 31 + (long)(spots[pick].Z * 1000f));
            if (pick < 0)
            {
                _search.Refused(Time.time); // 1, 2, 4, then 8 s between searches that find nothing
                _lastFloorCrowded = tally.Top == JumpRefusal.Slime;
                bool wait = _lastFloorCrowded && EligibleForCrowdRest(round);
                if (!wait) _gate.Fail((target.x, target.z), Time.time, tally.Top);
                string why = blocker != null ? $", blocker {blocker.name} layer {LayerMask.LayerToName(blocker.gameObject.layer)}" : "";
                _lastJumpRefusal = $"top reason {tally.Top}, {spots.Count} spots, {tally}{(behindDoor > 0 ? $", {behindDoor} spots across a shut door" : "")}";
                var line = $"Slime floor jump refused ({tally.Top}): kind {Kind}, size stage {SizeStage.Value}, from {local}, {spots.Count} spots, tally {tally}, reason {reason}{why}.";
                if (log) ModLog.DebugRepeat("floorjump|" + NetworkObjectId + "|" + tally.Top, line);
                if (!wait) return false;
                CrowdFail();
                return true; // End this drive tick before stuck fallbacks run.
            }
            _lastFloorCrowded = false;
            _search.Succeeded();
            _gate.Reset();
            _lastResortLogged = false;
            var spot = spots[pick];
            var to = new Vector3(spot.X, spot.Y, spot.Z);
            bool unchecked_ = stuck && !Arc(spot);
            float rise = to.y - pos.y;
            if (log)
                ModLog.Debug($"Slime floor jump: kind {Kind}, size stage {SizeStage.Value}, ship-local {local} -> {ship.InverseTransformPoint(to)}, reason {(stuck ? "stuck" : "route")}{(unchecked_ ? ", arc unchecked" : "")}.");
            _stuck.NoteHop();
            _plan.HopStarted();
            _stall.Reset();
            _wrongFloor.Reset();
            NapHost.WakeNear(to, r, WakeReason.LandedOn, this);
            NoteMove(pos, to, stuck ? DoorCross.StuckJump : DoorCross.FloorJump);
            JumpClientRpc(local, ship.InverseTransformPoint(to), FloorJump.Peak(pos.y, to.y), FloorJump.Duration(Flat(pos, to), rise));
            return true;
        }

        /// <summary>The shared landing spot list, counted. Null when the herd already built a list this frame: ask again next frame.</summary>
        private List<LandingSpot>? SharedSpots(Vector3 pos, Vector3 target, float r)
        {
            var spots = ShipWalkMap.LandingSpotsShared(pos, target, r, out var how);
            if (spots == null) SearchStats.Skip(FloorSkip.FrameCap, false);
            else SearchStats.Answer(how);
            return spots;
        }

        private static readonly Collider[] FloorArcHits = new Collider[64];
        private bool _lastFloorCrowded;

        /// <summary>
        /// Host only. A slime that stood on the wrong floor for <see cref="FloorJump.WrongFloorFallbackSeconds"/> and found no floor jump
        /// is set down on a clear spot of the other floor. No arc: the spot may lie under a deck. Works in orbit and landed.
        /// </summary>
        private bool TryWrongFloorFallback(StartOfRound round, Vector3 pos, Vector3 target)
        {
            if (!_wrongFloor.Due(Time.time) || _hopper == null || _hopper.IsHopping || round.elevatorTransform == null) return false;
            var ship = round.elevatorTransform;
            float r = TargetRadius;
            var spots = SharedSpots(pos, target, r);
            if (spots == null) return false;
            spots.RemoveAll(s => !DriveDeadline.Expired && ShipDoorGate.Blocks(round, pos, new Vector3(s.X, s.Y, s.Z), DoorCross.StuckJump, false));
            var slimes = SlimeHopper.CollectDiscs(transform, target.y);
            var players = new List<(float x, float z, float r)>();
            if (round.allPlayerScripts != null)
                foreach (var pl in round.allPlayerScripts)
                    if (pl != null && pl.isPlayerControlled && !pl.isPlayerDead && !FloorJump.OtherFloor(target.y, pl.transform.position.y))
                        players.Add((pl.transform.position.x, pl.transform.position.z, SlimeHopper.PlayerRadius));
            int pick = FloorJump.FallbackSpot(spots, (pos.x, pos.y, pos.z), r, slimes, players,
                s => ShipClearance.IsBodyClear(new Vector3(s.X, s.Y, s.Z), s.Y, r, TargetProbe, transform, out _, ShipWalkMap.StepAllowance));
            if (DriveDeadline.Expired) return false;
            if (pick < 0)
            {
                if (!_fallbackLogged && ModLog.DebugOn)
                    ModLog.Debug($"Slime wrong-floor fallback: no clear spot on the other floor, kind {Kind}, size stage {SizeStage.Value}. It keeps trying.");
                _fallbackLogged = true;
                return false;
            }
            var spot = spots[pick];
            var to = new Vector3(spot.X, spot.Y, spot.Z);
            var local = ship.InverseTransformPoint(pos);
            var toLocal = ship.InverseTransformPoint(to);
            if (ModLog.DebugOn)
                ModLog.Debug($"Slime wrong-floor fallback: kind {Kind}, size stage {SizeStage.Value}, ship-local {local} -> {toLocal}, after {FloorJump.WrongFloorFallbackSeconds:0} s without a floor jump, {(round.inShipPhase ? "orbit" : "landed")}.");
            _fallbackLogged = false;
            _wrongFloor.Reset();
            _gate.Reset();
            _stuck.NoteHop();
            _plan.HopStarted();
            _stall.Reset();
            NoteMove(pos, to, DoorCross.StuckJump);
            transform.position = to;
            serverPosition = to;
            LaunchSettleClientRpc(toLocal);
            NoteFloorLevel(to.y);
            return true;
        }

        /// <summary>Host only. After repeated failed tries: drop beside the edge going down, or leap to the stair top going up. A slime is never stuck on a floor.</summary>
        private bool TryLastResort(StartOfRound round, Vector3 pos, Vector3 target)
        {
            if (_hopper == null || _hopper.IsHopping || round.elevatorTransform == null) return false;
            var ship = round.elevatorTransform;
            float r = TargetRadius;
            var spots = SharedSpots(pos, target, r);
            if (spots == null) return false;
            spots.RemoveAll(s => !DriveDeadline.Expired && ShipDoorGate.Blocks(round, pos, new Vector3(s.X, s.Y, s.Z), DoorCross.StuckJump, false));
            bool down = target.y < pos.y;
            Vector3 anchor = pos;
            if (!down && ShipWalkMap.StairEnd(pos, _floorDest, out var top)) anchor = top;
            else if (!down) anchor = _floorDest;
            var slimes = SlimeHopper.CollectDiscs(transform, target.y);
            var players = new List<(float x, float z, float r)>();
            if (round.allPlayerScripts != null)
                foreach (var pl in round.allPlayerScripts)
                    if (pl != null && pl.isPlayerControlled && !pl.isPlayerDead && !FloorJump.OtherFloor(target.y, pl.transform.position.y))
                        players.Add((pl.transform.position.x, pl.transform.position.z, SlimeHopper.PlayerRadius));
            int pick = FloorJump.LastResort(spots, (pos.x, pos.y, pos.z), (anchor.x, anchor.z), r, slimes, players,
                s => ShipClearance.IsBodyClear(new Vector3(s.X, s.Y, s.Z), s.Y, r, TargetProbe, transform, out _, ShipWalkMap.StepAllowance), _rng);
            if (DriveDeadline.Expired) return false;
            if (pick < 0)
            {
                if (!_lastResortLogged)
                    ModLog.Debug($"Slime last-resort jump: no clear open spot, kind {Kind}, size stage {SizeStage.Value}. It keeps trying.");
                _lastResortLogged = true;
                return false;
            }
            var spot = spots[pick];
            var to = new Vector3(spot.X, spot.Y, spot.Z);
            var local = ship.InverseTransformPoint(pos);
            ModLog.Debug($"Slime last-resort jump ({(down ? "drop" : "leap")}): kind {Kind}, size stage {SizeStage.Value}, ship-local {local} -> {ship.InverseTransformPoint(to)}, reason {FloorReason()}, after {_gate.Count} counted refusals over {_gate.Seconds(Time.time):0} s.");
            _gate.Reset();
            _lastResortLogged = false;
            _stuck.NoteHop();
            _plan.HopStarted();
            _stall.Reset();
            _wrongFloor.Reset();
            NoteMove(pos, to, DoorCross.StuckJump);
            JumpClientRpc(local, ship.InverseTransformPoint(to), FloorJump.Peak(pos.y, to.y), FloorJump.Duration(Flat(pos, to), to.y - pos.y));
            return true;
        }

        /// <summary>Why this slime wants another floor. Idle wandering is never a reason for the last resort.</summary>
        private FloorChangeReason FloorReason()
        {
            if (_mode == Mode.Out || _mode == Mode.ToDoor) return FloorChangeReason.Leaving;
            if (_mode == Mode.Returning || _mode == Mode.ToDeck) return FloorChangeReason.Home;
            if (JobBusy || (Porter != null && Porter.Active)) return FloorChangeReason.Job;
            return FloorChangeReason.Wander;
        }

        private bool LastResortDue()
        {
            bool outMode = _mode == Mode.Out || _mode == Mode.ToDoor;
            bool atDoor = outMode && ShipClearance.DoorZone(transform.position, TargetRadius);
            return _gate.Due(Time.time, FloorReason(), atDoor, GoodForBusinessPlugin.ModConfig.LastResortAfterSeconds.Value);
        }

        /// <summary>Host. Starts the 60 s no-last-resort cooldown when the slime has changed floor level.</summary>
        private void NoteFloorLevel(float y)
        {
            if (float.IsNaN(_anchorY)) { _anchorY = y; return; }
            if (!FloorJump.OtherFloor(_anchorY, y)) return;
            _anchorY = y;
            _gate.NoteFloorChange(Time.time);
        }

        [ClientRpc]
        private void JumpClientRpc(Vector3 fromLocal, Vector3 toLocal, float peak, float duration)
        {
            try
            {
                SlimeLaunch.Cancel(_sync);
                if (_hopper != null) _hopper.PlayScripted(fromLocal, toLocal, false, peak, duration);
            }
            catch (System.Exception faultEx)
            {
                ModFault.Report("BusinessGooAI.JumpClientRpc", faultEx, this);
            }
        }

        /// <summary>Host only. When the next map node is taken by another slime, pick another node or wait. True when the hop is handled.</summary>
        private bool ShareNode(Vector3 pos, ref Vector3 hopGoal)
        {
            if (_nodeWaits >= 4) { _nodeWaits = 0; return false; }
            float r = BodyRadius;
            var slimes = SlimeHopper.CollectDiscs(transform, hopGoal.y);
            var near = ShipWalkMap.NodesNear(pos, 0.3f, 2.5f, r);
            var alts = new List<(float x, float z)>();
            foreach (var n in near) alts.Add((n.x, n.z));
            var (kind, index) = NodeShare.Choose((pos.x, pos.z), (hopGoal.x, hopGoal.z), alts, slimes, r);
            switch (kind)
            {
                case NodeChoice.Alternate:
                case NodeChoice.BackOff:
                    hopGoal = near[index];
                    return false;
                case NodeChoice.Wait:
                    _nodeWaits++;
                    _plan.Rest(UnityEngine.Random.Range(1f, 2f));
                    return true;
                default:
                    _nodeWaits = 0;
                    return false;
            }
        }
    }
}
