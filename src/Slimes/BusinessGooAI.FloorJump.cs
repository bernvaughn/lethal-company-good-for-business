using System.Collections.Generic;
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
        private float _nextFloorTry;
        private string _lastJumpRefusal = "";
        private Vector3? _floorJumpBlockedGoal;
        private int _nodeWaits;
        private readonly FailedTries _failedTries = new FailedTries();
        private Vector3 _floorDest;
        private bool _lastResortLogged;

        /// <summary>The spot on another floor this slime wants to reach, or null. Fills the own-floor walk when no map leg exists.</summary>
        private Vector3? FloorTarget(StartOfRound round, Vector3 pos, bool aboard, ref List<Vector3>? leg, ref HopRules rules)
        {
            if (!GoodForBusinessPlugin.ModConfig.JumpBetweenFloors.Value || IsTooBig || InFacility || !aboard || !ShipWalkMap.Ready) return null;
            if (leg != null)
            {
                var corners = new List<(float x, float y, float z)>();
                foreach (var c in leg) corners.Add((c.x, c.y, c.z));
                int i = FloorJump.FirstOtherFloorCorner(pos.y, corners);
                _floorDest = leg[leg.Count - 1];
                return i >= 0 ? leg[i] : (Vector3?)null;
            }
            Vector3 target;
            if (_mode == Mode.Out || _mode == Mode.ToDoor) target = ShipWalkMap.InsideDoor(round);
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
            if (Time.time - _lastStallNote > 20f || Flat(target, _stallTarget) > 1.5f) _stall.Reset();
            _stallTarget = target;
            _lastStallNote = Time.time;
            _stall.Note(Flat(pos, target), Time.time);
            bool due = _stall.Due(Time.time, GoodForBusinessPlugin.ModConfig.FloorJumpAfterSeconds.Value);
            if (!due && Time.time < _nextFloorTry) return false;
            _nextFloorTry = Time.time + 1f;
            if (!due)
            {
                if (TryFloorJump(round, pos, target, FloorJumpReason.Route)) return true;
                return _failedTries.Count >= FloorJump.LastResortAfterTries && TryLastResort(round, pos, target);
            }
            if (TryFloorJump(round, pos, target, FloorJumpReason.Stuck)) return true;
            if (_failedTries.Count >= FloorJump.LastResortAfterTries && TryLastResort(round, pos, target)) return true;
            // No clear landing for this size: keep the floor and wander on it.
            if (!_floorJumpBlockedGoal.HasValue || Flat(_floorJumpBlockedGoal.Value, target) > 1.5f)
            {
                _floorJumpBlockedGoal = target;
                if (GoodForBusinessPlugin.ModConfig.DebugLogging.Value)
                    GoodForBusinessPlugin.Log.LogInfo($"[GoodForBusiness] Slime keeps its floor: no clear landing, size stage {SizeStage.Value}, {_lastJumpRefusal}.");
            }
            _stall.Reset();
            if (_mode != Mode.Out && _mode != Mode.ToDoor && _mode != Mode.Returning
                && ShipWalkMap.TryPickSpot(pos, 1.5f, Door != null ? Door.transform.position : (Vector3?)null, 2f, _rng, out var own, true))
            {
                SetGoal3(own, false);
                return true;
            }
            return false;
        }

        private bool TryFloorJump(StartOfRound round, Vector3 pos, Vector3 target, FloorJumpReason reason)
        {
            if (_hopper == null || _hopper.IsHopping || round.elevatorTransform == null) return false;
            bool stuck = reason == FloorJumpReason.Stuck;
            float r = TargetRadius;
            var ship = round.elevatorTransform;
            var spots = ShipWalkMap.LandingSpots(pos, target);
            var slimes = SlimeHopper.CollectDiscs(transform, target.y);
            var players = new List<(float x, float z, float r)>();
            if (round.allPlayerScripts != null)
                foreach (var pl in round.allPlayerScripts)
                    if (pl != null && pl.isPlayerControlled && !pl.isPlayerDead && !FloorJump.OtherFloor(target.y, pl.transform.position.y))
                        players.Add((pl.transform.position.x, pl.transform.position.z, SlimeHopper.PlayerRadius));
            int mask = ShipClearance.BodyMask(round);
            var tally = new JumpTally();
            float arcR = Mathf.Max(0.15f, 0.5f * r);
            bool Arc(LandingSpot s)
            {
                var land = new Vector3(s.X, s.Y, s.Z);
                float peak = FloorJump.Peak(pos.y, s.Y);
                for (int k = 1; k <= 12; k++)
                {
                    float t = k / 13f;
                    if (t < 0.1f || t > 0.9f) continue;
                    var p = Vector3.Lerp(pos, land, t) + Vector3.up * (FloorJump.ArcHeight(t, peak) + arcR);
                    foreach (var col in Physics.OverlapSphere(p, arcR, mask, QueryTriggerInteraction.Ignore))
                        if (!col.transform.IsChildOf(transform)) return false;
                }
                return true;
            }
            Collider? blocker = null;
            bool Body(LandingSpot s)
            {
                bool clear = ShipClearance.IsBodyClear(new Vector3(s.X, s.Y, s.Z), s.Y, r, TargetProbe, transform, out var hit);
                if (!clear && blocker == null) blocker = hit;
                return clear;
            }
            int pick = FloorJump.Pick(spots, (pos.x, pos.y, pos.z), (_floorDest.x, _floorDest.z), r,
                stuck ? float.MaxValue : FloorJump.Reach(r), players, slimes, Body, Arc, tally, stuck);
            bool log = GoodForBusinessPlugin.ModConfig.DebugLogging.Value;
            var local = ship.InverseTransformPoint(pos);
            if (pick < 0)
            {
                _failedTries.Fail((target.x, target.z));
                string why = blocker != null ? $", blocker {blocker.name} layer {LayerMask.LayerToName(blocker.gameObject.layer)}" : "";
                _lastJumpRefusal = $"top reason {tally.Top}, {spots.Count} spots, {tally}";
                var line = $"[GoodForBusiness] Slime floor jump refused ({tally.Top}): kind {Kind}, size stage {SizeStage.Value}, from {local}, {spots.Count} spots, tally {tally}, reason {reason}{why}.";
                if (log && line != _lastJumpLine) GoodForBusinessPlugin.Log.LogInfo(line);
                _lastJumpLine = line;
                return false;
            }
            _lastJumpLine = "";
            _failedTries.Reset();
            _lastResortLogged = false;
            var spot = spots[pick];
            var to = new Vector3(spot.X, spot.Y, spot.Z);
            bool unchecked_ = stuck && !Arc(spot);
            float rise = to.y - pos.y;
            if (log)
                GoodForBusinessPlugin.Log.LogInfo($"[GoodForBusiness] Slime floor jump: kind {Kind}, size stage {SizeStage.Value}, ship-local {local} -> {ship.InverseTransformPoint(to)}, reason {(stuck ? "stuck" : "route")}{(unchecked_ ? ", arc unchecked" : "")}.");
            _stuck.NoteHop(Time.time);
            _plan.HopStarted();
            _stall.Reset();
            JumpClientRpc(local, ship.InverseTransformPoint(to), FloorJump.Peak(pos.y, to.y), FloorJump.Duration(Flat(pos, to), rise));
            return true;
        }

        private string _lastJumpLine = "";

        /// <summary>Host only. After repeated failed tries: drop beside the edge going down, or leap to the stair top going up. A slime is never stuck on a floor.</summary>
        private bool TryLastResort(StartOfRound round, Vector3 pos, Vector3 target)
        {
            if (_hopper == null || _hopper.IsHopping || round.elevatorTransform == null) return false;
            var ship = round.elevatorTransform;
            var spots = ShipWalkMap.LandingSpots(pos, target);
            float r = TargetRadius;
            bool down = target.y < pos.y;
            Vector3 anchor = pos;
            if (!down && ShipWalkMap.StairEnd(pos, _floorDest, out var top)) anchor = top;
            else if (!down) anchor = _floorDest;
            int pick = FloorJump.LastResort(spots, (pos.x, pos.y, pos.z), (anchor.x, anchor.z),
                s => ShipClearance.IsBodyClear(new Vector3(s.X, s.Y, s.Z), s.Y, r, TargetProbe, transform, out _));
            if (pick < 0)
            {
                if (!_lastResortLogged)
                    GoodForBusinessPlugin.Log.LogWarning($"[GoodForBusiness] Slime last-resort jump: no spot on the map, kind {Kind}, size stage {SizeStage.Value}.");
                _lastResortLogged = true;
                return false;
            }
            var spot = spots[pick];
            var to = new Vector3(spot.X, spot.Y, spot.Z);
            var local = ship.InverseTransformPoint(pos);
            GoodForBusinessPlugin.Log.LogInfo($"[GoodForBusiness] Slime last-resort jump ({(down ? "drop" : "leap")}): kind {Kind}, size stage {SizeStage.Value}, ship-local {local} -> {ship.InverseTransformPoint(to)}, after {_failedTries.Count} failed tries.");
            _failedTries.Reset();
            _lastResortLogged = false;
            _stuck.NoteHop(Time.time);
            _plan.HopStarted();
            _stall.Reset();
            JumpClientRpc(local, ship.InverseTransformPoint(to), FloorJump.Peak(pos.y, to.y), FloorJump.Duration(Flat(pos, to), to.y - pos.y));
            return true;
        }

        [ClientRpc]
        private void JumpClientRpc(Vector3 fromLocal, Vector3 toLocal, float peak, float duration)
        {
            SlimeLaunch.Cancel(_sync);
            if (_hopper != null) _hopper.PlayScripted(fromLocal, toLocal, false, peak, duration);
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
