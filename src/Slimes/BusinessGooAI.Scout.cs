using System.Collections.Generic;
using GoodForBusiness.Core;
using GoodForBusiness.Logic;
using GoodForBusiness.Patches;
using UnityEngine;
using UnityEngine.AI;

namespace GoodForBusiness.Slimes
{
    /// <summary>The Scout Slime explores the facility or marks a route to the main entrance when too big to enter.</summary>
    public partial class BusinessGooAI
    {
        private Vector3? _startGoal;

        private void SetLeg(ScoutLeg leg) { _scoutOwnLevel = false; _ownLevelGoal = null; _leg = leg; _legSince = Time.time; }

        /// <summary>The inside point the current leg walks to. The start leg goes to the fire exit, or the far side of the facility when there is none.</summary>
        private Vector3? ScoutGoal(ScoutLeg leg)
        {
            if (_scoutOwnLevel) { var own = ScoutOwnLevelGoal(); if (own.HasValue) return own; }
            if (leg == ScoutLeg.ToStart)
            {
                if (HasFireNow) return FireInNow;
                if (!_startGoal.HasValue && _doorIn.HasValue) _startGoal = FarthestNodeFrom(_doorIn.Value);
                return _startGoal ?? _doorIn;
            }
            return _doorIn;
        }

        private static Vector3? FarthestNodeFrom(Vector3 from)
        {
            var nodes = RoundManager.Instance != null ? RoundManager.Instance.insideAINodes : null;
            if (nodes == null) return null;
            Vector3? best = null;
            float bestD = -1f;
            foreach (var n in nodes)
            {
                if (n == null) continue;
                float d = (n.transform.position - from).sqrMagnitude;
                if (d > bestD) { bestD = d; best = n.transform.position; }
            }
            return best;
        }

        /// <summary>Host only. Returns true when the Scout rules took over this tick.</summary>
        private bool RunScout(StartOfRound round, float monster, float turnBack)
        {
            var cfg = GoodForBusinessPlugin.ModConfig;
            bool company = round.currentLevel.sceneName == SlimeWander.CompanySceneName;
            RefreshDoors(round, cfg.ScoutGoesInside.Value && cfg.SlimesWander.Value && !company);
            if (_firePickPending && !InFacility && _mode != Mode.ToDoor) PickOwnFire(false);
            var outDoor = TripOutDoor();
            var inDoor = TripInDoor();
            float toDoor = outDoor.HasValue ? Flat(transform.position, outDoor.Value) : 0f;
            var goal = InFacility ? ScoutGoal(_leg == ScoutLeg.None ? ScoutLeg.ToMain : _leg) : null;
            var action = ScoutRoute.Decide(new ScoutInput
            {
                IsScout = true,
                Leg = _leg,
                DistanceToGoal = goal.HasValue ? ScoutRoute.LegDistance(Flat(transform.position, goal.Value), goal.Value.y - transform.position.y) : 0f,
                SecondsInLeg = Time.time - _legSince,
                WaitSeconds = cfg.ScoutWaitSeconds.Value,
                PlayerNearby = PlayerNearby(LanternTrip.WatchDistance),
                Trip = new LanternInput
                {
                    GoesInside = cfg.ScoutGoesInside.Value,
                    SlimesWander = cfg.SlimesWander.Value,
                    OnCompanyMoon = company,
                    ShipLanded = round.shipHasLanded,
                    DoorOpen = !round.hangarDoorsClosed,
                    RecallActive = ShipRecall.Active,
                    PlayerNearby = PlayerNearby(LanternTrip.WatchDistance),
                    InFacility = InFacility,
                    DoorsFound = outDoor.HasValue && inDoor.HasValue && _doorIn.HasValue,
                    CooldownActive = Time.time < _cooldownUntil,
                    DistanceToDoor = toDoor,
                    AboardWithRoute = IsAboard(round) && ShipWalkMap.CanLeave(transform.position),
                    NoProgressSeconds = Time.time - _moveAt,
                    SecondsGoingToDoor = _toDoorSince >= 0f ? Time.time - _toDoorSince : 0f,
                    NearestMonsterDistance = monster,
                    Aboard = IsAboard(round),
                    GaveUp = _holdGaveUp,
                    TurnBackDistance = turnBack,
                },
            });
            if (ScoutErrandTick(action)) return true;
            switch (action)
            {
                case ScoutAction.None:
                    if (_mode == Mode.ToDoor) { _mode = Mode.Idle; _toDoorSince = -1f; _plan.Rest(1f); }
                    return false;
                case ScoutAction.GoToDoor:
                    if (GaveUpLanding && _mode != Mode.ToDoor) return false;
                    if (_mode != Mode.ToDoor)
                    {
                        LogWhere(HasFireNow ? "going to the fire exit" : "going to the main entrance");
                        _mode = Mode.ToDoor;
                        _toDoorSince = Time.time;
                        _movePos = transform.position;
                        _moveAt = Time.time;
                        if (outDoor.HasValue) SetGoal3(outDoor.Value, false);
                    }
                    return true;
                case ScoutAction.TeleportToDoor:
                    if (outDoor.HasValue && TryDoorJump(round, TripDoorTarget()!.Value, true))
                    {
                        _doorFallback = true;
                        _toDoorSince = Time.time;
                        _mode = Mode.ToDoor;
                        return true;
                    }
                    LogWhere(IsAboard(round) ? "cannot leave the ship, jumping to the entrance" : "cannot reach the entrance on foot, jumping to it");
                    _doorFallback = true;
                    _toDoorSince = Time.time;
                    Teleport(round.elevatorTransform.InverseTransformPoint(outDoor!.Value), false);
                    _mode = Mode.ToDoor;
                    return true;
                case ScoutAction.Enter:
                    if (TripDoorTarget() is DoorTarget gate)
                    {
                        if (!DoorMayEnter(gate.Key)) { _plan.Rest(0.4f); return true; }
                        NoteDoorEntered(gate.Key);
                    }
                    LogWhere("entering the facility");
                    NoteDoorReached();
                    _tripEntered = true;
                    _indoorRetries = 0;
                    _toDoorSince = -1f;
                    Teleport(round.elevatorTransform.InverseTransformPoint(inDoor!.Value), true);
                    SetLeg(ScoutLeg.None);
                    return true;
                case ScoutAction.GoToMain:
                    if (_leg != ScoutLeg.ToMain)
                    {
                        LogWhere("scouting to the main entrance");
                        SetLeg(ScoutLeg.ToMain);
                        _mode = Mode.Inside;
                        if (_doorIn.HasValue) SetGoal3(_doorIn.Value, false);
                    }
                    return true;
                case ScoutAction.Wait:
                    if (_leg != ScoutLeg.Waiting)
                    {
                        LogWhere("waiting at the main entrance");
                        SetLeg(ScoutLeg.Waiting);
                        // The Scout's work is done at the main entrance: count the trip as finished once.
                        if (_tallyOpen && !_tripCounted) { _tripCounted = true; JobCourage.Tally.Finish(Kind.ToString()); }
                        _mode = Mode.Inside;
                        _plan.Rest(1f);
                        Celebrate(DanceReason.ScoutReachedMain);
                    }
                    return true;
                case ScoutAction.GoToStart:
                    if (_leg != ScoutLeg.ToStart)
                    {
                        LogWhere("scouting back to the start");
                        SetLeg(ScoutLeg.ToStart);
                        _startGoal = null;
                        PickOwnFire(true);
                        _mode = Mode.Inside;
                        var g = ScoutGoal(ScoutLeg.ToStart);
                        if (g.HasValue) SetGoal3(g.Value, false);
                    }
                    return true;
                case ScoutAction.TeleportToGoal:
                    {
                        var g = ScoutGoal(_leg);
                        if (!g.HasValue) return true;
                        LogWhere("stuck, jumping to the end of the leg");
                        var leg = _leg;
                        Teleport(round.elevatorTransform.InverseTransformPoint(g.Value), true);
                        SetLeg(leg);
                    }
                    return true;
                case ScoutAction.HoldBack:
                    return HoldTrip(round, InFacility ? goal : outDoor);
                case ScoutAction.FleeInside:
                    Flee(NearestMonster(turnBack + 1f) is EnemyAI m ? m.transform.position : transform.position);
                    return true;
                case ScoutAction.TeleportHome:
                    if (InFacility && !ShipRecall.Active) BeginIndoorHome(round, "trip ended");
                    else TeleportToShipIfOutside();
                    return true;
            }
            return false;
        }

        private float _trailRetryAt;
        private ScentTrailEffect? _trail;

        /// <summary>
        /// Host only. A too-big Scout cannot enter the facility. Once per landing it sends the route from the
        /// start (the fire exit, or the far side) to the main entrance, and every peer draws the motes.
        /// </summary>
        private void TickScoutTrail(StartOfRound round)
        {
            if (Kind != SlimeType.Scout) return;
            var cfg = GoodForBusinessPlugin.ModConfig;
            bool company = round.currentLevel != null && round.currentLevel.sceneName == SlimeWander.CompanySceneName;
            if (!GiantOnMoon.Value || company)
            {
                _trail?.HostStop();
                _trailRetryAt = 0f;
                _trailMisses.Reset();
                return;
            }
            if (_trail == null) _trail = GetComponent<ScentTrailEffect>();
            if (_trail == null || _trail.Active || Time.time < _trailRetryAt) return;
            _trailRetryAt = Time.time + 10f;
            RefreshDoors(round, true);
            if (!_doorIn.HasValue || !_doorOut.HasValue)
            {
                TrailMissOnce("doors", TrailMiss.DoorsUnknown, "");
                return;
            }
            float radius = TrailStart.SampleRadius(BodyRadius);
            string rs = radius.ToString("0.#");
            var door = _doorIn.Value;
            if (!NavMesh.SamplePosition(door, out var b, radius, NavMesh.AllAreas))
            {
                TrailMissOnce("door", TrailMiss.NoMeshNearDoor, $"within {rs} m ({door.x:0.#}, {door.y:0.#}, {door.z:0.#})");
                return;
            }
            var starts = new List<(string label, Vector3 pos)>();
            foreach (var e in _entrances) if (e.id >= 1) starts.Add(("fire exit " + e.id, e.inside));
            var far = _startGoal ?? FarthestNodeFrom(door);
            if (far.HasValue) starts.Add(("far node", far.Value));
            var tries = new List<TrailTry>();
            var raw = new List<Vector3[]>();
            var startMesh = new List<Vector3>();
            foreach (var st in starts)
            {
                var t = new TrailTry { Label = st.label };
                Vector3[] cs = System.Array.Empty<Vector3>();
                if (!NavMesh.SamplePosition(st.pos, out var a, radius, NavMesh.AllAreas))
                    TrailMissOnce("start " + st.label, TrailMiss.NoMeshNearStart, $"{st.label} within {rs} m ({st.pos.x:0.#}, {st.pos.y:0.#}, {st.pos.z:0.#})");
                else
                {
                    t.Sampled = true;
                    var path = new NavMeshPath();
                    bool ok = NavMesh.CalculatePath(a.position, b.position, NavMesh.AllAreas, path);
                    cs = path.corners;
                    t.Corners = new List<(float, float, float)>();
                    foreach (var c in cs) t.Corners.Add((c.x, c.y, c.z));
                    if (ok && path.status == NavMeshPathStatus.PathComplete && cs.Length >= 2) t.Complete = true;
                    else if (ok && path.status == NavMeshPathStatus.PathPartial && cs.Length >= 2)
                    {
                        t.Partial = true;
                        var end = cs[cs.Length - 1];
                        TrailMissOnce("partial " + st.label, TrailMiss.PathPartial,
                            $"{st.label} partial, ends at ({end.x:0.#}, {end.y:0.#}, {end.z:0.#}), {Vector3.Distance(end, b.position):0} m short of the main entrance");
                    }
                    else TrailMissOnce("invalid " + st.label, TrailMiss.PathInvalid, st.label);
                }
                tries.Add(t);
                raw.Add(cs);
                startMesh.Add(a.position);
            }
            int pick = TrailStart.Pick(tries, (b.position.x, b.position.y, b.position.z), out bool partial);
            if (pick < 0) return;
            var corners = raw[pick];
            string how = "";
            if (partial)
            {
                how = " partial";
                var back = new NavMeshPath();
                var end = corners[corners.Length - 1];
                if (NavMesh.SamplePosition(end, out var endMesh, radius, NavMesh.AllAreas)
                    && NavMesh.CalculatePath(b.position, endMesh.position, NavMesh.AllAreas, back) && back.corners.Length >= 1)
                {
                    var fwdL = new List<(float x, float y, float z)>();
                    foreach (var c in corners) fwdL.Add((c.x, c.y, c.z));
                    var backL = new List<(float x, float y, float z)>();
                    foreach (var c in back.corners) backL.Add((c.x, c.y, c.z));
                    var cfgJ = cfg;
                    if (TrailStart.Join(fwdL, backL, cfgJ.LadderJumpReachMeters.Value, cfgJ.LadderJumpMaxRiseMeters.Value, out var joined))
                    {
                        corners = joined.ConvertAll(j => new Vector3(j.x, j.y, j.z)).ToArray();
                        how = " joined";
                    }
                }
            }
            float lifetime = ScentTrail.Lifetime(cfg.TrailMoteSeconds.Value, SizeStage.Value, SizeConfig.DoorLimit);
            float spacing = cfg.TrailSpacingMeters.Value;
            var route = new List<(float x, float y, float z)>();
            foreach (var c in corners) route.Add((c.x, c.y, c.z));
            float length = ScentTrail.Length(route);
            int motes = ScentTrail.SpawnDistances(length, spacing).Count;
            _trail.HostStart(corners, _doorOut.Value, lifetime, spacing);
            if (ModLog.DebugOn)
                ModLog.Debug($"Scent trail starts from {tries[pick].Label}{how}: route {length:0} m, {corners.Length} corners, {motes} motes, mote life {lifetime:0} s, spacing {spacing:0.#} m.");
        }

        private readonly TrailMissLog _trailMisses = new TrailMissLog();

        private void TrailMissOnce(string key, TrailMiss miss, string detail)
        {
            if (_trailMisses.ShouldLog(key)) ModLog.Debug(TrailStart.MissLine(miss, detail));
        }
    }
}
