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
        private readonly LadderRepeat _ladderRepeat = new LadderRepeat();

        private bool IsWanderGoal() =>
            (_mode == Mode.Inside || _mode == Mode.Out || _mode == Mode.Idle) && !JobBusy && !(Porter != null && Porter.Active);

        /// <summary>The goal that needs this jump, for the log.</summary>
        private string LadderGoalName()
        {
            if (_mode == Mode.Returning) return "home";
            if (_mode == Mode.ToDoor) return GrownHomeInside ? "door" : "main entrance";
            if (Porter != null && Porter.Active) return "porter job";
            if (JobBusy) return "job";
            if (_mode == Mode.Inside || _mode == Mode.Out) return "wander node";
            if (_mode == Mode.Idle) return "ship spot";
            return _mode.ToString();
        }

        /// <summary>A capped jump target. A wander goal is dropped and the slime rests where it is. Any other goal takes the fallback chain.</summary>
        private bool LadderRepeatRefused(Climb climb, bool forced)
        {
            if (IsWanderGoal())
            {
                _ladderStall.Reset();
                _ladderTries.Reset();
                _plan.Rest(RestSeconds());
                return true;
            }
            return LadderFailed(climb, LadderRefusal.Repeat, forced);
        }

        /// <summary>A slime entering a facility counts once, on foot or by the fallback jump to the door.</summary>
        private void NoteDoorReached()
        {
            JobCourage.Tally.DoorReached(_doorFallback);
            _doorFallback = false;
        }

        private bool OnLadderTrip() =>
            _mode == Mode.Out || _mode == Mode.ToDoor || _mode == Mode.Returning || InFacility || JobBusy || (Porter != null && Porter.Active);

        private static (float x, float y, float z) T3(Vector3 v) => (v.x, v.y, v.z);

        /// <summary>The nav mesh corners with their heights. Partial is true when the mesh stops short of the goal.</summary>
        private static List<Vector3>? NavCorners3(Vector3 from, Vector3 to, out bool partial)
        {
            partial = false;
            var path = new NavMeshPath();
            if (!NavMesh.SamplePosition(from, out var a, 2f, NavMesh.AllAreas)) return null;
            // The goal may be a door on a ledge: a small radius first, then a taller one.
            if (!NavMesh.SamplePosition(to, out var b, 2f, NavMesh.AllAreas) && !NavMesh.SamplePosition(to, out b, 6f, NavMesh.AllAreas)) return null;
            if (!NavMesh.CalculatePath(a.position, b.position, NavMesh.AllAreas, path) || path.status == NavMeshPathStatus.PathInvalid) return null;
            partial = path.status == NavMeshPathStatus.PathPartial;
            return new List<Vector3>(path.corners);
        }

        private static List<Vector3> ProbeCorners3(Vector3 from, Vector3 to)
        {
            ProbedGround.TryPath(from, to, out var corners);
            var list = LadderJump.ProbeRouteCorners(T3(from), T3(to), corners,
                c => ProbedGround.Sample(new Vector3(c.x, to.y, c.z), 3f, out var g) ? g.y : (float?)null);
            var res = new List<Vector3>();
            foreach (var c in list) res.Add(new Vector3(c.x, c.y, c.z));
            return res;
        }

        private List<(float x, float y, float z)> _routeCorners = new List<(float x, float y, float z)>();
        private bool _climbReal;
        private List<(float x, float y, float z)> _forcedTargets = new List<(float x, float y, float z)>();

        private bool FindRouteClimb(Vector3 pos, Vector3 to, bool forced, out Climb climb)
        {
            climb = default;
            _forcedTargets.Clear();
            _routeCorners.Clear();
            _climbReal = true;
            var fwd = NavCorners3(pos, to, out bool partial);
            // No nav mesh (Gordion): the probe grid gives the route corners, else the straight line to the goal.
            if ((fwd == null || fwd.Count == 0) && forced && StartOfRound.Instance != null && ProbedGround.Active(StartOfRound.Instance))
            {
                fwd = ProbeCorners3(pos, to);
                partial = false;
            }
            if (fwd == null || fwd.Count == 0) return false;
            var c3 = new List<(float x, float y, float z)>();
            foreach (var c in fwd) c3.Add(T3(c));
            _routeCorners = c3;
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
                        var after = new List<(float x, float y, float z)>();
                        for (int i = back.Count - 1; i >= 0; i--) after.Add(T3(back[i]));
                        _routeCorners = after;
                        return true;
                    }
                }
            }
            if (!forced) return false;
            // A stalled slime (five refusals): jump along the route, never farther than the reach.
            _forcedTargets = LadderJump.ForcedTargets(T3(pos), c3, GoodForBusinessPlugin.ModConfig.LadderJumpReachMeters.Value);
            if (_forcedTargets.Count == 0) return false;
            _climbReal = to.y - pos.y > LadderJump.StepLimit;
            climb = new Climb { Foot = T3(pos), Top = _forcedTargets[0], Link = false };
            return true;
        }

        /// <summary>Host only. True when the slime jumped, or handled the failure by switching entrance or going home.</summary>
        /// <summary>Host only. The Casino Slime jumps the known entrance step at once (no stall first). True when it jumped or handled the refusal.</summary>
        internal bool CasinoStepJump(StartOfRound round, Vector3 pos, Vector3 to) =>
            !IsTooBig && IsServer && _hopper != null && !_hopper.IsHopping && TryLadderJump(round, pos, to, true);

        private bool RefuseFacilityClimb(StartOfRound round, Climb climb, bool forced)
        {
            ModLog.DebugEvery(LadderJump.RefusedLine(Kind.ToString(), LadderRefusal.CrossesFacility,
                climb.Foot, climb.Top, 0, float.MaxValue, InFacility ? "inside door" : "stay outside"));
            if (InFacility && !GrownHomeInside) { BeginIndoorHome(round, "jump crosses facility"); return true; }
            return forced && LadderFailed(climb, LadderRefusal.CrossesFacility, true);
        }

        private bool TryLadderJump(StartOfRound round, Vector3 pos, Vector3 to, bool forced)
        {
            ClearRefused();
            // A goal far beyond the reach is no ladder jump: refuse it by distance, before anything else.
            var noClimb = LadderJump.BeyondReach(T3(pos), T3(to), GoodForBusinessPlugin.ModConfig.LadderJumpReachMeters.Value) ? LadderRefusal.TooFar : LadderRefusal.NoLanding;
            if (_hopper == null || _hopper.IsHopping || round.elevatorTransform == null || (!forced && Time.time < _nextLadderTry))
                return forced && LadderFailed(new Climb { Foot = T3(pos), Top = T3(to) }, noClimb, true);
            if (!FindRouteClimb(pos, to, forced, out var climb)) { _ladderTries.Reset(); return forced && LadderFailed(new Climb { Foot = T3(pos), Top = T3(to) }, noClimb, true); }
            if (FacilitySide.Crosses(InFacility, GooSpawner.InFacilityAt(new Vector3(climb.Top.x, climb.Top.y, climb.Top.z))))
                return RefuseFacilityClimb(round, climb, forced);
            if (InFacility && MineShaft.TryGet(out var shaftInfo))
            {
                // A level change above the ladder jump's limit is the shaft crossing's job, not a TooHigh refusal.
                float maxRise = GoodForBusinessPlugin.ModConfig.LadderJumpMaxRiseMeters.Value;
                if (ShaftRoute.OtherLevelLeg(pos.y, climb.Top.y, shaftInfo.Top.y, shaftInfo.Bottom.y, maxRise) != ShaftLeg.None && Mathf.Abs(climb.Top.y - climb.Foot.y) > maxRise)
                {
                    _shaftForceY = climb.Top.y;
                    _shaftForceUntil = Time.time + 20f;
                    _ladderTries.Reset();
                    return false;
                }
            }
            if (ShaftOwnsClimb(new Vector3(climb.Foot.x, climb.Foot.y, climb.Foot.z), new Vector3(climb.Top.x, climb.Top.y, climb.Top.z))) { _ladderTries.Reset(); return false; }
            string goalName = LadderGoalName();
            if (_ladderRepeat.Blocked(climb.Top, Time.time, SlimeLaunch.LandingId))
            {
                ModLog.DebugEvery(LadderJump.RepeatLine(Kind.ToString(), $"({climb.Top.x:0.0}, {climb.Top.y:0.0}, {climb.Top.z:0.0})", goalName));
                return LadderRepeatRefused(climb, forced);
            }
            var cfg = GoodForBusinessPlugin.ModConfig;
            var reason = LadderJump.CanStart(T3(pos), climb.Foot, climb.Top, cfg.LadderJumpReachMeters.Value, cfg.LadderJumpMaxRiseMeters.Value);
            if (reason == LadderRefusal.TooFar) return forced && LadderFailed(climb, reason, true); // keep walking to the foot
            _nextLadderTry = Time.time + 1f;
            float r = TargetRadius;
            float arcR = Squeeze.ArcRadius(r, cfg.SqueezeMinOpening.Value);
            Vector3 landing = default;
            float peak = 0f;
            if (reason == LadderRefusal.None)
            {
                reason = LadderRefusal.NoLanding;
                // The climb end and rings round it, then later route corners with rings: the first with floor, a rise of 1 m at a climb, and a clear arc.
                bool many = forced && _forcedTargets.Count > 0;
                var ends = many ? _forcedTargets : new List<(float x, float y, float z)> { climb.Top };
                int tried = 0;
                _refusedPoints.Clear();
                float nearest = float.MaxValue;
                bool arcSeen = false;
                foreach (var t in ends)
                {
                    if (DriveDeadline.Expired) return false;
                    var cands = LadderJump.LandingCandidates(T3(pos), t, many ? new List<(float x, float y, float z)>() : _routeCorners);
                    if (many && cands.Count > 17) cands = cands.GetRange(0, 17);
                    var pick = LadderJump.PickLanding(T3(pos), t, cands, _climbReal,
                        c => { var f = FloorAt(round, c.x, c.y, c.z); return f.HasValue ? T3(f.Value) : ((float, float, float)?)null; },
                        l => (!forced || LadderJump.IsEscape(T3(pos), l)) && LadderJump.FirstClearPeak(T3(pos), l, LadderJump.ArcPeaks(pos.y, l.y), p => ArcBlockedAt(round, p, arcR)) >= 0);
                    if (DriveDeadline.Expired) { _nextLadderTry = 0f; return false; }
                    tried += pick.Tried;
                    foreach (var tp in pick.TriedPoints) if (_refusedPoints.Count < LadderJump.MaxLoggedPoints) _refusedPoints.Add(tp);
                    if (pick.NearestFloor < nearest) nearest = pick.NearestFloor;
                    arcSeen |= pick.ArcRefused;
                    if (!pick.Found) continue;
                    landing = new Vector3(pick.Point.x, pick.Point.y, pick.Point.z);
                    peak = LadderJump.ArcPeaks(pos.y, landing.y)[LadderJump.FirstClearPeak(T3(pos), pick.Point, LadderJump.ArcPeaks(pos.y, landing.y), p => ArcBlockedAt(round, p, arcR))];
                    reason = LadderRefusal.None;
                    break;
                }
                if (reason != LadderRefusal.None)
                {
                    if (arcSeen) reason = LadderRefusal.Arc;
                    _refusedTried = tried;
                    _refusedPointsShown = new List<(float x, float y, float z)>();
                    foreach (var tp in _refusedPoints) { var l = round.elevatorTransform.InverseTransformPoint(new Vector3(tp.x, tp.y, tp.z)); _refusedPointsShown.Add((l.x, l.y, l.z)); }
                    _refusedNearest = nearest;
                    _refusedEnd = climb.Top;
                    _refusedHasEnd = true;
                }
            }
            if (reason != LadderRefusal.None) return LadderFailed(climb, reason, forced);
            if (FacilitySide.Crosses(InFacility, GooSpawner.InFacilityAt(landing)))
                return RefuseFacilityClimb(round, climb, forced);
            if (ShipDoorGate.Blocks(round, pos, landing, DoorCross.LadderJump)) return LadderFailed(climb, LadderRefusal.NoLanding, forced);
            if (_ladderRepeat.Blocked(T3(landing), Time.time, SlimeLaunch.LandingId))
            {
                ModLog.DebugEvery(LadderJump.RepeatLine(Kind.ToString(), $"({landing.x:0.0}, {landing.y:0.0}, {landing.z:0.0})", goalName));
                return LadderRepeatRefused(climb, forced);
            }
            var ship = round.elevatorTransform;
            float rise = landing.y - pos.y;
            string Pt(Vector3 v) { var l = ship.InverseTransformPoint(v); return $"({l.x:0.0}, {l.y:0.0}, {l.z:0.0})"; }
            if (forced) ModLog.Debug(LadderJump.StallLine(Kind.ToString(), _ladderStall.LastKind, _ladderStall.Count, Pt(pos), "jumping"));
            ModLog.Debug(LadderJump.JumpLine(Kind.ToString(), Pt(pos), Pt(landing), rise, Flat(pos, landing), goalName));
            _ladderRepeat.Note(T3(landing), Time.time, SlimeLaunch.LandingId);
            _ladderTries.Reset();
            _ladderStall.Reset();
            _indoorFailures = 0;
            _stuck.NoteHop();
            _plan.HopStarted();
            NoteMove(pos, landing, DoorCross.LadderJump);
            JumpClientRpc(ship.InverseTransformPoint(pos), ship.InverseTransformPoint(landing), peak, FloorJump.Duration(Flat(pos, landing), rise));
            return true;
        }

        /// <summary>Floor near a landing candidate: a nav mesh point within 1.5 m in height, else the highest walkable surface under it (a grated walkway, a ledge, terrain).</summary>
        private Vector3? FloorAt(StartOfRound round, float x, float y, float z, Transform? skip = null)
        {
            if (NavMesh.SamplePosition(new Vector3(x, y, z), out var hit, 1.5f, NavMesh.AllAreas) && Mathf.Abs(hit.position.y - y) <= 1.5f && Flat(hit.position, new Vector3(x, y, z)) <= 1.5f)
                return hit.position;
            var hits = Physics.RaycastAll(new Vector3(x, y + 3f, z), Vector3.down, 6f, FloorMask.Of(round), QueryTriggerInteraction.Ignore);
            Vector3? best = null;
            foreach (var h in hits)
            {
                if (h.normal.y < 0.6f) continue;
                if (skip != null && h.collider.transform.IsChildOf(skip)) continue;
                var f = BuildingProbe.FactsOf(h.collider, transform, round);
                if (f.IsShip || f.IsCreature || f.IsItem || f.IsSlime || f.IsOwn || f.IsTrigger) continue;
                if (!best.HasValue || h.point.y > best.Value.y) best = h.point;
            }
            // The dock has no nav mesh and some of its floor is on a layer rays miss: the probe grid knows it.
            if (!best.HasValue && ProbedGround.Sample(new Vector3(x, y, z), 1.5f, out var pg) && Flat(pg, new Vector3(x, y, z)) <= 1.5f) return pg;
            return best;
        }

        private readonly List<(float x, float y, float z)> _refusedPoints = new List<(float x, float y, float z)>();
        private List<(float x, float y, float z)> _refusedPointsShown = new List<(float x, float y, float z)>();
        private int _refusedTried;
        private float _refusedNearest = float.MaxValue;
        private (float x, float y, float z) _refusedEnd;
        private bool _refusedHasEnd;

        /// <summary>The refusal line shows only this try's landing search, never an earlier try's or an earlier moon's.</summary>
        private void ClearRefused()
        {
            _refusedPoints.Clear();
            _refusedPointsShown = new List<(float x, float y, float z)>();
            _refusedTried = 0;
            _refusedNearest = float.MaxValue;
            _refusedEnd = default;
            _refusedHasEnd = false;
        }
        private int _ladderGaveUpLanding = -1;
        private float _stallBackoffUntil;
        private Vector3 _stallBackoffAt = new Vector3(1e6f, 0f, 1e6f);
        private int _stallRepeats;
        private bool GaveUpLanding => _ladderGaveUpLanding == SlimeLaunch.LandingId;

        private string Refused(Climb climb, LadderRefusal reason, string other) =>
            LadderJump.RefusedLine(Kind.ToString(), reason, climb.Foot, _refusedHasEnd ? _refusedEnd : climb.Top, _refusedTried, _refusedNearest, other, _refusedPointsShown);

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

        private int _indoorRetries;

        /// <summary>
        /// A refused hop inside: the trail goes on by another route before the slime goes home. The nav path again, another direction,
        /// the indoor last resort. False means all are used (or the trip time is up) and the slime goes home.
        /// </summary>
        private bool TryIndoorRetry(StartOfRound round, bool forced, System.Func<string, string> refusedLine)
        {
            var pos = transform.position;
            var goal = _ladderGoal != Vector3.zero && Flat(_ladderGoal, pos) > 2f ? _ladderGoal : new Vector3(_plan.Goal.x, pos.y, _plan.Goal.z);
            bool timeUp = _insideSince >= 0f && Time.time - _insideSince >= IndoorRetry.TripSeconds;
            Vector3? other = null;
            if (_indoorRetries == 1 && !timeUp) other = IndoorOtherNode(pos, goal);
            var step = IndoorRetry.Next(_indoorRetries, timeUp, other.HasValue, true);
            switch (step)
            {
                case IndoorRetryStep.RePath:
                    _indoorRetries++;
                    ModLog.DebugEvery(refusedLine("the nav path again"));
                    _ladderStall.Reset();
                    _ladderTries.Reset();
                    SetGoal3(goal, false);
                    _plan.Rest(0.3f);
                    return true;
                case IndoorRetryStep.OtherDirection:
                    _indoorRetries++;
                    ModLog.DebugEvery(refusedLine("another direction"));
                    _ladderStall.Reset();
                    _ladderTries.Reset();
                    SetGoal3(other!.Value, false);
                    return true;
                case IndoorRetryStep.LastResort:
                    _indoorRetries++;
                    if (IndoorStalled(round, true)) return true;
                    _indoorRetries = IndoorRetry.Steps;
                    return TryIndoorRetry(round, forced, refusedLine);
                default:
                    return false;
            }
        }

        /// <summary>An inside node 4 to 15 m away with a nav path to the goal, the farthest from here of a few random picks.</summary>
        private Vector3? IndoorOtherNode(Vector3 pos, Vector3 goal)
        {
            var nodes = RoundManager.Instance != null ? RoundManager.Instance.insideAINodes : null;
            if (nodes == null || nodes.Length == 0) return null;
            Vector3? best = null;
            float far = -1f;
            for (int i = 0; i < 16; i++)
            {
                var n = nodes[_rng.Next(nodes.Length)];
                if (n == null) continue;
                var p = n.transform.position;
                float d = Flat(pos, p);
                if (d < 4f || d > 15f || !NavLength(p, goal, out _)) continue;
                if (d > far) { far = d; best = p; }
            }
            return best;
        }

        /// <summary>One try failed. After three the slime switches entrance, or goes home. It never stands at the foot.</summary>
        private bool LadderFailed(Climb climb, LadderRefusal reason, bool forced)
        {
            // Five refusals in a row never lead to a sixth identical try: a stalled slime goes straight to the fallback.
            if (!_ladderTries.Fail(climb.Top) && !forced) return false; // the normal hop moves it, and the next try starts from there
            string stall = forced ? LadderJump.StallLine(Kind.ToString(), _ladderStall.LastKind, _ladderStall.Count, $"({climb.Foot.x:0.0}, {climb.Foot.y:0.0}, {climb.Foot.z:0.0})", "") : "";
            _ladderTries.Reset();
            _ladderStall.Reset();
            return StallFallback(new Vector3(climb.Foot.x, climb.Foot.y, climb.Foot.z), forced, stall, other => Refused(climb, reason, other));
        }

        /// <summary>
        /// A route that cannot go on (a refused ladder jump or a refused bridge): the other entrance, then home, then the trip timer.
        /// stall is the stall line to prefix (empty for none). refusedLine builds the log line for what the slime does next.
        /// </summary>
        private bool StallFallback(Vector3 at, bool forced, string stall, System.Func<string, string> refusedLine)
        {
            var round = StartOfRound.Instance;
            if (InFacility && round != null)
            {
                if (GrownHomeInside) { GrownHomeStalled(transform.position); return true; }
                if (TryIndoorRetry(round, forced, refusedLine)) return true;
                ModLog.Debug(refusedLine("home via an entrance"));
                _ladderGaveUpLanding = SlimeLaunch.LandingId;
                _indoorRetries = 0;
                if (forced && IndoorStalled(round)) return true;
                BeginIndoorHome(round, "refused hop");
                NoteTripEnd(TripEndReason.RefusedHop);
                return true;
            }
            if (forced && round != null && !GrownHomeInside)
            {
                // The same refusal never repeats at full speed: back off 15, 30, 60 ... 300 s, and first try a super jump out of the box.
                if (Time.time < _stallBackoffUntil && Flat(at, _stallBackoffAt) < 6f) return true;
                _stallRepeats = Flat(at, _stallBackoffAt) < 6f ? _stallRepeats + 1 : 0;
                _stallBackoffAt = at;
                float wait = LadderJump.BackoffSeconds(_stallRepeats);
                _stallBackoffUntil = Time.time + wait;
                var way = _mode == Mode.Returning ? HomeGoal(round) : _ladderGoal;
                if (IsServer && _sync != null && _sync.Grown.Value && way != Vector3.zero
                    && TrySuperJump(round, way, "boxed in: the hop and ladder jump are refused", true, false, null, null, true))
                {
                    _stallRepeats = 0;
                    _stallBackoffUntil = 0f;
                    return true;
                }
                ModLog.DebugEvery($"Slime boxed in ({Kind}): no hop, ladder jump or super jump ({(_superJumpWhy.Length > 0 ? _superJumpWhy : "none found")}); the next try in {wait:0} s.");
            }
            if (GrownHomeInside) { GrownHomeStalled(at); return true; } // another route to the door, never a teleport
            if (!OnLadderTrip()) return false;
            void LogStall(string what) { if (forced) ModLog.DebugEvery(stall + what); }
            if (_mode == Mode.Returning)
            {
                LogStall("going home");
                _ladderGaveUpLanding = SlimeLaunch.LandingId;
                ModLog.Debug(refusedLine("home (stays home this landing)"));
                // Walk home when outside: the ship recall teleport is the last resort, from the trip timer.
                return true;
            }
            var choice = GaveUpLanding ? LadderFallback.Home : LadderJump.FallbackChoice(_hasFire, _tripDoorSwap);
            if (choice == LadderFallback.OtherEntrance && !OtherDoorUsable())
            {
                choice = LadderFallback.Home;
                if (_tallyOpen && !InFacility) AbandonTrip(TripEndReason.NoReachableDoor);
            }
            if (choice == LadderFallback.OtherEntrance)
            {
                string other = Kind == SlimeType.Scout ? "main entrance" : "fire exit";
                LogStall("trying " + other);
                ModLog.DebugEvery(refusedLine(other));
                Retry("ladder", true);
                return true;
            }
            LogStall("going home");
            _ladderGaveUpLanding = SlimeLaunch.LandingId;
            ModLog.Debug(refusedLine("home (stays home this landing)"));
            _mode = Mode.Returning;
            if (round != null)
            {
                var g = HomeGoal(round);
                _plan.SetGoal((g.x, g.z), true);
            }
            return true;
        }
    }
}
