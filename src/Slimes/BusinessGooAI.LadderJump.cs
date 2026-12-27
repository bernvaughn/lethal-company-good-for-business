using System.Collections.Generic;
using GoodForBusiness.Core;
using GoodForBusiness.Logic;
using UnityEngine;
using UnityEngine.AI;

namespace GoodForBusiness.Slimes
{
    /// <summary>
    /// A route that goes up or down a ladder, an off-mesh link or a steep step: the slime jumps from where it is to the far end,
    /// with the arc, sound and squash of the ship floor jump. Door-size slimes only, host only.
    /// </summary>
    public partial class BusinessGooAI
    {
        private readonly StallWatch _ladderStall = new StallWatch();
        private readonly LadderTries _ladderTries = new LadderTries();
        private Vector3 _ladderGoal;
        private float _nextLadderTry;
        private bool _doorFallback;

        /// <summary>A slime entering a facility counts once, on foot or by the fallback jump to the door.</summary>
        private void NoteDoorReached()
        {
            JobCourage.Tally.DoorReached(_doorFallback);
            _doorFallback = false;
        }

        private bool OnLadderTrip() =>
            _mode == Mode.Out || _mode == Mode.ToDoor || _mode == Mode.Returning || InFacility || Errand != null || JobBusy || (Porter != null && Porter.Active);

        private static (float x, float y, float z) T3(Vector3 v) => (v.x, v.y, v.z);

        /// <summary>The nav mesh corners with their heights. Partial is true when the mesh stops short of the goal.</summary>
        private static List<Vector3>? NavCorners3(Vector3 from, Vector3 to, out bool partial)
        {
            partial = false;
            var path = new NavMeshPath();
            if (!NavMesh.SamplePosition(from, out var a, 2f, NavMesh.AllAreas) || !NavMesh.SamplePosition(to, out var b, 2f, NavMesh.AllAreas)) return null;
            if (!NavMesh.CalculatePath(a.position, b.position, NavMesh.AllAreas, path) || path.status == NavMeshPathStatus.PathInvalid) return null;
            partial = path.status == NavMeshPathStatus.PathPartial;
            return new List<Vector3>(path.corners);
        }

        private List<(float x, float y, float z)> _forcedTargets = new List<(float x, float y, float z)>();

        private bool FindRouteClimb(Vector3 pos, Vector3 to, bool forced, out Climb climb)
        {
            climb = default;
            _forcedTargets.Clear();
            var fwd = NavCorners3(pos, to, out bool partial);
            if (fwd == null || fwd.Count == 0) return false;
            var c3 = new List<(float x, float y, float z)>();
            foreach (var c in fwd) c3.Add(T3(c));
            if (!partial)
            {
                if (LadderJump.FindClimb(c3, LadderJump.StepLimit, out climb)) return true;
            }
            else
            {
                // The mesh has a gap (a ladder with no link): the end of the walk from here meets the end of the walk back from the goal.
                var back = NavCorners3(to, pos, out _);
                if (back != null && back.Count > 0)
                {
                    var foot = fwd[fwd.Count - 1];
                    // The back path starts at the goal side and stops at the gap: its last corner is the top.
                    var top = back[back.Count - 1];
                    if (LadderJump.IsSteep(T3(foot), T3(top), LadderJump.StepLimit))
                    {
                        climb = new Climb { Foot = T3(foot), Top = T3(top), Link = false };
                        return true;
                    }
                }
            }
            if (!forced) return false;
            // A stalled slime (five refusals): jump along the route, never farther than the reach.
            _forcedTargets = LadderJump.ForcedTargets(T3(pos), c3, GoodForBusinessPlugin.ModConfig.LadderJumpReachMeters.Value);
            if (_forcedTargets.Count == 0) return false;
            climb = new Climb { Foot = T3(pos), Top = _forcedTargets[0], Link = false };
            return true;
        }

        /// <summary>Host only. True when the slime jumped, or handled the failure by switching entrance or going home.</summary>
        private bool TryLadderJump(StartOfRound round, Vector3 pos, Vector3 to, bool forced)
        {
            if (_hopper == null || _hopper.IsHopping || round.elevatorTransform == null || (!forced && Time.time < _nextLadderTry))
                return forced && LadderFailed(round, new Climb { Foot = T3(pos), Top = T3(to) }, LadderRefusal.NoLanding, true);
            if (!FindRouteClimb(pos, to, forced, out var climb)) { _ladderTries.Reset(); return forced && LadderFailed(round, new Climb { Foot = T3(pos), Top = T3(to) }, LadderRefusal.NoLanding, true); }
            var cfg = GoodForBusinessPlugin.ModConfig;
            var reason = LadderJump.CanStart(T3(pos), climb.Foot, climb.Top, cfg.LadderJumpReachMeters.Value, cfg.LadderJumpMaxRiseMeters.Value);
            if (reason == LadderRefusal.TooFar) return forced && LadderFailed(round, climb, reason, true); // keep walking to the foot
            _nextLadderTry = Time.time + 1f;
            float r = TargetRadius;
            float arcR = Squeeze.ArcRadius(r, cfg.SqueezeMinOpening.Value);
            Vector3 landing = default;
            float peak = 0f;
            if (reason == LadderRefusal.None)
            {
                reason = LadderRefusal.NoLanding;
                // A stalled slime tries every route point (farthest first), the landing ring round each, and rising arcs over the obstruction.
                bool many = forced && _forcedTargets.Count > 0;
                var targets = many ? _forcedTargets : new List<(float x, float y, float z)> { climb.Top };
                foreach (var t in targets)
                {
                    var top = new Vector3(t.x, t.y, t.z);
                    var ring = LadderJump.LandingRing(t, LadderJump.LandingRadius);
                    if (many && ring.Count > 5) ring = ring.GetRange(0, 5);
                    foreach (var (x, z) in ring)
                    {
                        if (!NavMesh.SamplePosition(new Vector3(x, top.y, z), out var hit, 1.5f, NavMesh.AllAreas)) continue;
                        var land = hit.position;
                        if (Flat(land, top) > LadderJump.LandingRadius || Mathf.Abs(land.y - top.y) > 1f) continue;
                        if (BuildingProbe.Blocked(land, r, transform, out _)) continue;
                        var peaks = LadderJump.ArcPeaks(pos.y, land.y);
                        int k = LadderJump.FirstClearPeak(T3(pos), T3(land), peaks, p => ArcBlockedAt(round, p, arcR));
                        if (k < 0) { reason = LadderRefusal.Arc; continue; }
                        landing = land;
                        peak = peaks[k];
                        reason = LadderRefusal.None;
                        break;
                    }
                    if (reason == LadderRefusal.None) break;
                }
            }
            if (reason != LadderRefusal.None) return LadderFailed(round, climb, reason, forced);
            var ship = round.elevatorTransform;
            float rise = landing.y - pos.y;
            string Pt(Vector3 v) { var l = ship.InverseTransformPoint(v); return $"({l.x:0.0}, {l.y:0.0}, {l.z:0.0})"; }
            if (forced) GoodForBusinessPlugin.Log.LogInfo("[GoodForBusiness] " + LadderJump.StallLine(Kind.ToString(), _ladderStall.LastKind, _ladderStall.Count, Pt(pos), "jumping"));
            GoodForBusinessPlugin.Log.LogInfo("[GoodForBusiness] " + LadderJump.JumpLine(Kind.ToString(), Pt(pos), Pt(landing), rise, Flat(pos, landing)));
            _ladderTries.Reset();
            _ladderStall.Reset();
            _stuck.NoteHop(Time.time);
            _plan.HopStarted();
            JumpClientRpc(ship.InverseTransformPoint(pos), ship.InverseTransformPoint(landing), peak, FloorJump.Duration(Flat(pos, landing), rise));
            return true;
        }

        /// <summary>Only solid terrain or a building at this arc point blocks the arc.</summary>
        private bool ArcBlockedAt(StartOfRound round, (float x, float y, float z) s, float arcR)
        {
            var p = new Vector3(s.x, s.y + arcR, s.z);
            foreach (var col in Physics.OverlapSphere(p, arcR, round.collidersAndRoomMaskAndDefault, QueryTriggerInteraction.Ignore))
            {
                var facts = BuildingProbe.FactsOf(col, transform, round);
                var size = col.bounds.size;
                float mid = size.x + size.y + size.z - Mathf.Max(size.x, Mathf.Max(size.y, size.z)) - Mathf.Min(size.x, Mathf.Min(size.y, size.z));
                if (LadderJump.ArcBlocks(facts, mid)) return true;
            }
            return false;
        }

        /// <summary>One try failed. After three the slime switches entrance, or goes home. It never stands at the foot.</summary>
        private bool LadderFailed(StartOfRound round, Climb climb, LadderRefusal reason, bool forced)
        {
            // Five refusals in a row never lead to a sixth identical try: a stalled slime goes straight to the fallback.
            if (!_ladderTries.Fail(climb.Top) && !forced) return false; // the normal hop moves it, and the next try starts from there
            string stall = forced ? LadderJump.StallLine(Kind.ToString(), _ladderStall.LastKind, _ladderStall.Count, $"({climb.Foot.x:0.0}, {climb.Foot.y:0.0}, {climb.Foot.z:0.0})", "") : "";
            _ladderTries.Reset();
            _ladderStall.Reset();
            if (GrownHomeInside) { GrownHomeStalled(new Vector3(climb.Foot.x, climb.Foot.y, climb.Foot.z)); return true; } // another route to the door, never a teleport
            if (!OnLadderTrip()) return false;
            void LogStall(string what) { if (forced) GoodForBusinessPlugin.Log.LogInfo("[GoodForBusiness] " + stall + what); }
            if (_mode == Mode.Returning)
            {
                LogStall("going home");
                // No other way home: go home by the ship recall teleport.
                GoodForBusinessPlugin.Log.LogInfo("[GoodForBusiness] " + LadderJump.RefusedLine(Kind.ToString(), reason, "home"));
                TeleportToShipIfOutside("no way past a refused hop");
                return true;
            }
            var choice = LadderJump.FallbackChoice(_hasFire, _tripDoorSwap, InFacility);
            string kind = Kind.ToString();
            if (choice == LadderFallback.OtherEntrance)
            {
                string other = Kind == SlimeType.Scout ? "main entrance" : "fire exit";
                LogStall("trying " + other);
                GoodForBusinessPlugin.Log.LogInfo("[GoodForBusiness] " + LadderJump.RefusedLine(kind, reason, other));
                Retry("ladder", true);
                return true;
            }
            LogStall("going home");
            GoodForBusinessPlugin.Log.LogInfo("[GoodForBusiness] " + LadderJump.RefusedLine(kind, reason, "home"));
            if (InFacility) { TeleportToShipIfOutside("no way up the ladder"); return true; }
            _mode = Mode.Returning;
            var g = HomeGoal(round);
            _plan.SetGoal((g.x, g.z), true);
            return true;
        }
    }
}
