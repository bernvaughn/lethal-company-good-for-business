using System;
using System.Collections.Generic;
using GoodForBusiness.Compat;
using GoodForBusiness.Logic;
using Unity.Netcode;
using UnityEngine;
using UnityEngine.AI;

namespace GoodForBusiness.Slimes
{
    /// <summary>
    /// Host only. Runs one Scavenger Slime trip. The rules are in ScavengerTrip.Decide.
    /// This class reads the game, asks the rules, and carries out the answer.
    /// </summary>
    internal sealed class ScavengerRunner
    {
        private const float TakeReach = 2f;
        private const float HomeReach = 2.5f;
        private const float ScanSeconds = 3f;
        private const float IgnoreSeconds = 30f;
        private static readonly HashSet<ulong> Claimed = new HashSet<ulong>();

        private readonly BusinessGooAI _goo;
        private ScavPhase _phase = ScavPhase.Idle;
        private GrabbableObject? _body;           // a Sell Bodies body (grown trip)
        private DeathRecord? _death;              // a crewmate death (too-big trip)
        private Vector3 _goal;
        private float _turnBack;
        private float _reachStart;
        private float _nextScan;
        private float _nextNoRouteLog;
        private readonly List<GrabbableObject> _items = new List<GrabbableObject>();
        private int _carriedPlayer = -1;
        private readonly Dictionary<ulong, float> _ignore = new Dictionary<ulong, float>();
        private readonly CargoSpitter _spitter;
        private bool _spitting;
        private int _bodiesBefore;

        public ScavengerRunner(BusinessGooAI goo) { _goo = goo; _spitter = new CargoSpitter(goo); }

        /// <summary>The slime is on a trip, and the normal wander must not move it.</summary>
        public bool Active => _phase != ScavPhase.Idle;
        public bool Carrying => _phase == ScavPhase.Carry;
        public bool Waiting => _phase == ScavPhase.Reach;
        public Vector3 Goal => _goal;

        private static bool Debug => GoodForBusinessPlugin.ModConfig.DebugLogging.Value;
        private static void Log(string m) { if (Debug) GoodForBusinessPlugin.Log.LogInfo("[GoodForBusiness] Scavenger Slime: " + m); }

        /// <summary>Called every AI interval. Returns true when the trip owns this tick.</summary>
        public bool Tick(StartOfRound round, float monster, float turnBack)
        {
            _turnBack = turnBack;
            try
            {
                var cfg = GoodForBusinessPlugin.ModConfig;
                if (_goo.IsTooBig) ScavengerDeaths.Poll(round);
                bool landed = round.shipHasLanded && !round.inShipPhase && !round.shipIsLeaving;
                if (_phase == ScavPhase.Idle && round.hangarDoorsClosed) landed = false; // a trip starts only once the door is open
                var i = new ScavengerInput
                {
                    Phase = _phase,
                    ShipLanded = landed,
                    RecallActive = GoodForBusiness.Patches.ShipRecall.Active,
                    SlimeDead = _goo.isEnemyDead,
                    Fleeing = _goo.Captured,
                    MonsterNear = cfg.BraveOnJobs.Value && _phase == ScavPhase.Idle ? _goo.TargetedNow : monster < turnBack,
                    GaveUp = _goo.TripGaveUp,
                    ReachSeconds = cfg.ScavengerReachSeconds.Value,
                    ReachElapsed = Time.time - _reachStart,
                };
                if (_phase == ScavPhase.Idle)
                {
                    if (!landed || i.RecallActive || i.MonsterNear || Time.time < _nextScan) return false;
                    if (!PickCandidate(round, cfg)) { _nextScan = Time.time + ScanSeconds; return false; }
                    i.HasCandidate = true;
                    i.RouteOk = RouteOk(round, _goal, out float len);
                    var a = ScavengerTrip.Decide(i);
                    if (a == ScavAction.GoToTarget) { Begin(round, len); return true; }
                    if (a == ScavAction.NoRoute && Time.time >= _nextNoRouteLog)
                    {
                        _nextNoRouteLog = Time.time + 60f;
                        Log("no route to the target, staying on the deck.");
                    }
                    ReleaseCandidate(false);
                    _nextScan = Time.time + ScanSeconds;
                    return false;
                }
                if (_spitting) return TickSpit(round);
                i.HasCandidate = true;
                RefreshGoal(round);
                i.TargetAvailable = TargetAvailable();
                i.TargetInside = _death != null && _death.Inside;
                var pos = _goo.transform.position;
                i.AtTarget = Flat(pos, _goal) <= _goo.BodyReach + (i.TargetInside ? HomeReach : TakeReach);
                i.AtDeliver = _goo.ScavAtHome(round);
                return Act(round, ScavengerTrip.Decide(i));
            }
            catch (Exception e)
            {
                GoodForBusinessPlugin.Log.LogWarning($"[GoodForBusiness] Scavenger trip problem: {e.Message}");
                Finish(true, "error");
                return false;
            }
        }

        private bool Act(StartOfRound round, ScavAction action)
        {
            switch (action)
            {
                case ScavAction.GoToTarget:
                    _goo.ScavGoal(_goal, false);
                    return true;
                case ScavAction.StartReach:
                    _phase = ScavPhase.Reach;
                    _reachStart = Time.time;
                    _goo.ScavHalt();
                    _goo.Sync?.TendrilClientRpc(_goal + (_goal - _goo.transform.position).normalized * 3f, true);
                    Log($"reach starts at the main entrance, {GoodForBusinessPlugin.ModConfig.ScavengerReachSeconds.Value:0} s.");
                    return true;
                case ScavAction.KeepReaching:
                    return true;
                case ScavAction.Take:
                    Take(round);
                    return true;
                case ScavAction.CarryOn:
                    _goo.ScavGoal(_goo.ScavHome(round), true);
                    return true;
                case ScavAction.Deliver:
                    if (_goo.IsTooBig && CargoSpit.UseSpit(_goo.IsTooBig))
                    {
                        if (TakingOff(round)) PlaceInside(round, "ship taking off");
                        else BeginSpit(round);
                    }
                    else Put(round, _goo.ScavHome(round), "delivered");
                    return true;
                case ScavAction.Drop:
                    Put(round, _goo.transform.position, "dropped");
                    return true;
                case ScavAction.HoldBack:
                    return _goo.BeginTripHold(_turnBack, _goal);
                case ScavAction.Abort:
                    Finish(true, "turned back");
                    return false;
            }
            return false;
        }

        // ---- Picking what to fetch ----

        private bool PickCandidate(StartOfRound round, Configuration.PluginConfig cfg)
        {
            if (_goo.IsTooBig)
            {
                var rec = ScavengerDeaths.Claim();
                if (rec != null)
                {
                    var p = round.allPlayerScripts[rec.Player];
                    if (p != null && p.isPlayerDead)
                    {
                        _death = rec;
                        _body = null;
                        _goal = rec.Inside ? (_goo.ScavMainDoor(round) ?? rec.Place) : DeathPlace(rec);
                        if (!rec.Inside || _goo.ScavMainDoor(round).HasValue) return true;
                        // No main entrance known: put the death back and stay on the deck.
                        ScavengerDeaths.Release(rec);
                        _death = null;
                        Log("no main entrance found for a death inside, staying on the deck.");
                        return false;
                    }
                }
            }
            return PickBodyCandidate(round, cfg);
        }

        private bool PickBodyCandidate(StartOfRound round, Configuration.PluginConfig cfg)
        {
            if (!SellBodies.Usable) return false;
            var all = UnityEngine.Object.FindObjectsOfType<GrabbableObject>();
            var list = new List<ScavengerTrip.Body>();
            var objs = new List<GrabbableObject>();
            foreach (var g in all)
            {
                if (g == null || g.deactivated || g.isInFactory || !SellBodies.IsBody(g) || FinishedCargo.Contains(g)) continue;
                var no = g.NetworkObject;
                if (no == null || !no.IsSpawned || Claimed.Contains(no.NetworkObjectId)) continue;
                if (_ignore.TryGetValue(no.NetworkObjectId, out var until) && Time.time < until) continue;
                var p = g.transform.position;
                list.Add(new ScavengerTrip.Body { Id = objs.Count, X = p.x, Y = p.y, Z = p.z, Held = g.isHeld || g.isHeldByEnemy, InShip = g.isInShipRoom || g.isInElevator });
                objs.Add(g);
            }
            var ship = round.elevatorTransform.position;
            var me = _goo.transform.position;
            int pick = ScavengerTrip.PickBody(list, ship.x, ship.y, ship.z, cfg.ScavengerHaulRangeMeters.Value, me.x, me.y, me.z);
            if (pick < 0) return false;
            _body = objs[pick];
            _death = null;
            _goal = _body.transform.position;
            Claimed.Add(_body.NetworkObject.NetworkObjectId);
            return true;
        }

        private void ReleaseCandidate(bool ignoreIt)
        {
            if (_body != null && _body.NetworkObject != null)
            {
                Claimed.Remove(_body.NetworkObject.NetworkObjectId);
                if (ignoreIt) _ignore[_body.NetworkObject.NetworkObjectId] = Time.time + IgnoreSeconds;
            }
            if (_death != null) ScavengerDeaths.Release(_death);
            _body = null;
            _death = null;
        }

        private static Vector3 DeathPlace(DeathRecord rec)
        {
            var body = SlimeCarry.BodyOf(rec.Player);
            if (body != null && !body.deactivated) return BodyPos(body);
            return rec.Place;
        }

        private static Vector3 BodyPos(DeadBodyInfo body)
        {
            if (body.bodyParts != null && body.bodyParts.Length > 0 && body.bodyParts[0] != null) return body.bodyParts[0].transform.position;
            return body.transform.position;
        }

        private void RefreshGoal(StartOfRound round)
        {
            if (_phase == ScavPhase.Carry) return;
            if (_body != null) _goal = _body.transform.position;
            else if (_death != null && !_death.Inside) _goal = DeathPlace(_death);
        }

        private bool TargetAvailable()
        {
            if (_body != null)
                return !_body.deactivated && !_body.isHeld && !_body.isHeldByEnemy && !_body.isInShipRoom && !_body.isInElevator;
            if (_death != null)
            {
                var p = StartOfRound.Instance.allPlayerScripts[_death.Player];
                return p != null && p.isPlayerDead;
            }
            return false;
        }

        private bool RouteOk(StartOfRound round, Vector3 goal, out float length)
        {
            length = 0f;
            var pos = _goo.transform.position;
            if (_goo.ScavAboard(round) && ShipWalkMap.Ready && !ShipWalkMap.CanLeave(pos)) return false;
            var door = _goo.ScavRamp();
            var from = door ?? pos;
            var path = new NavMeshPath();
            if (!NavMesh.SamplePosition(from, out var a, 3f, NavMesh.AllAreas) || !NavMesh.SamplePosition(goal, out var b, 4f, NavMesh.AllAreas)) return false;
            if (!NavMesh.CalculatePath(a.position, b.position, NavMesh.AllAreas, path) || path.status != NavMeshPathStatus.PathComplete) return false;
            for (int k = 1; k < path.corners.Length; k++) length += Vector3.Distance(path.corners[k - 1], path.corners[k]);
            return true;
        }

        private void Begin(StartOfRound round, float routeLength)
        {
            _phase = ScavPhase.ToTarget;
            JobCourage.Tally.Start("Scavenger");
            _items.Clear();
            _carriedPlayer = -1;
            string what = _death != null ? $"crewmate {_death.Player} ({(_death.Inside ? "died inside" : "died outside")})" : "a monster body";
            Log($"trip starts: target {what} at {_goal}, route {routeLength:0} m.");
            _goo.ScavGoal(_goal, false);
        }

        // ---- Taking and putting down ----

        private void Take(StartOfRound round)
        {
            var sync = _goo.Sync;
            if (sync == null) { Finish(true, "no sync"); return; }
            bool pull = _death != null && _death.Inside;
            var pullTo = _goal;
            if (_body != null)
            {
                _items.Add(_body);
                sync.CarryItemClientRpc(_body.NetworkObject, true, default, false);
            }
            else if (_death != null)
            {
                var body = SlimeCarry.BodyOf(_death.Player);
                if (ScavengerLoad.FetchBody(body != null, body != null && body.deactivated) && body != null
                    && (body.grabBodyObject == null || (!body.grabBodyObject.isHeld && !body.grabBodyObject.isHeldByEnemy)))
                {
                    _carriedPlayer = _death.Player;
                    sync.CarryBodyClientRpc(_death.Player, true, pullTo, pull);
                }
                var pos = _goo.transform.position;
                foreach (var it in _death.Items)
                {
                    if (it == null || it.isHeld || it.isHeldByEnemy || it.isInShipRoom || it.isInElevator || it.deactivated || FinishedCargo.Contains(it)) continue;
                    if (it.NetworkObject == null || !it.NetworkObject.IsSpawned) continue;
                    if (pull ? !it.isInFactory : Flat(pos, it.transform.position) > 10f) continue;
                    _items.Add(it);
                    sync.CarryItemClientRpc(it.NetworkObject, true, pullTo, pull);
                }
                if (pull) sync.TendrilClientRpc(_goal, false);
            }
            Log($"took {ScavengerLoad.Describe(_carriedPlayer >= 0, _body != null, _items.Count - (_body != null ? 1 : 0))}.");
            if (_carriedPlayer < 0 && _items.Count == 0)
            {
                Finish(true, "nothing to bring back");
                return;
            }
            _phase = ScavPhase.Carry;
            _goo.ScavGoal(_goo.ScavHome(round), true);
        }

        /// <summary>Puts the whole load down at a point. Delivered at home means the deck.</summary>
        private void Put(StartOfRound round, Vector3 origin, string how)
        {
            ReclaimSpit();
            var sync = _goo.Sync;
            if (sync != null)
            {
                bool aboard = round.shipInnerRoomBounds != null && ShipClearance.InShip(origin);
                float radius = EquipmentDrop.BodyRadius(_goo);
                int before = Bodies(round);
                if (_carriedPlayer >= 0)
                {
                    var spot = EquipmentDrop.FindSpot(origin, origin + Vector3.up * 0.4f, radius, aboard, round, out _);
                    sync.CarryBodyClientRpc(_carriedPlayer, false, Local(round, spot, aboard), aboard);
                }
                foreach (var it in _items)
                {
                    if (it == null || it.NetworkObject == null || !it.NetworkObject.IsSpawned) continue;
                    var spot = EquipmentDrop.FindSpot(origin, origin + Vector3.up * 0.4f, radius, aboard, round, out _);
                    sync.CarryItemClientRpc(it.NetworkObject, false, Local(round, spot, aboard), aboard);
                }
                Log($"{how} {Load()} {(aboard ? "on the ship" : "at " + origin)}. Bodies in ship before {before}, after {Bodies(round)}.");
            }
            _carriedPlayer = -1;
            Finish(false, how);
        }

        private string Load() => ScavengerLoad.Describe(_carriedPlayer >= 0, _body != null, _items.Count - (_body != null ? 1 : 0));

        private static bool TakingOff(StartOfRound round) => GoodForBusiness.Patches.ShipRecall.Active || round.shipIsLeaving || round.inShipPhase;

        private List<Cargo> CargoList()
        {
            var list = new List<Cargo>();
            if (_carriedPlayer >= 0) list.Add(new Cargo(_carriedPlayer));
            foreach (var it in _items) if (it != null) list.Add(new Cargo(it, false));
            return list;
        }

        /// <summary>A too-big slime is in front of the doorway: it spits the whole load in, one thing at a time.</summary>
        private void BeginSpit(StartOfRound round)
        {
            _goo.HaltForSpit();
            _bodiesBefore = Bodies(round);
            _spitter.Begin("Scavenger", CargoList());
            _spitting = true;
        }

        private bool TickSpit(StartOfRound round)
        {
            if (!_spitter.Tick()) return true;
            _spitting = false;
            Log($"delivered {Load()} by spitting through the doorway. Bodies in ship before {_bodiesBefore}, after {Bodies(round)}.");
            _carriedPlayer = -1;
            Finish(false, "delivered");
            return true;
        }

        /// <summary>Takes back what the spitter has not sent, so a flee or a hit puts it down the old way.</summary>
        private void ReclaimSpit()
        {
            if (!_spitting) return;
            _spitting = false;
            var left = _spitter.TakeRemaining();
            var keep = new HashSet<GrabbableObject>();
            bool body = false;
            foreach (var c in left) { if (c.Item != null) keep.Add(c.Item); else body = true; }
            _items.RemoveAll(it => it == null || !keep.Contains(it));
            if (!body) _carriedPlayer = -1;
        }

        /// <summary>Take-off or recall: the load goes on clear ship floor inside the doorway now. Never at the outside door point.</summary>
        private void PlaceInside(StartOfRound round, string why)
        {
            ReclaimSpit();
            int before = Bodies(round);
            _spitter.PlaceInsideNow("Scavenger", CargoList(), why);
            Log($"delivered ({why}) {Load()} on the ship. Bodies in ship before {before}, after {Bodies(round)}.");
            _carriedPlayer = -1;
            Finish(false, why);
        }

        private static Vector3 Local(StartOfRound round, Vector3 world, bool aboard) =>
            aboard && round.elevatorTransform != null ? round.elevatorTransform.InverseTransformPoint(world) : world;

        private static int Bodies(StartOfRound round)
        {
            try { return round.GetBodiesInShip(); } catch (Exception) { return -1; }
        }

        /// <summary>Ends the trip. With abort, the unclaimed target goes back and the slime heads home.</summary>
        private void Finish(bool abort, string why)
        {
            if (_phase == ScavPhase.Reach) _goo.Sync?.TendrilClientRpc(_goal, false);
            bool delivered = !abort;
            if (_phase != ScavPhase.Idle)
            {
                if (abort) JobCourage.Tally.Abandon("Scavenger", why);
                else JobCourage.Tally.Finish("Scavenger");
            }
            if (abort) { ReleaseCandidate(true); Log("trip ended: " + why + "."); }
            else
            {
                if (_body != null && _body.NetworkObject != null) Claimed.Remove(_body.NetworkObject.NetworkObjectId);
                _body = null;
                _death = null;
            }
            _items.Clear();
            _carriedPlayer = -1;
            _spitting = false;
            _phase = ScavPhase.Idle;
            _nextScan = Time.time + (delivered ? 5f : 20f);
            var round = StartOfRound.Instance;
            if (round != null) _goo.ScavHeadHome(round);
        }

        // ---- Hooks from the slime ----

        /// <summary>The slime flees or is captured: it lets go of the load where it stands.</summary>
        public void OnFlee()
        {
            if (!_goo.IsServer || _phase == ScavPhase.Idle) return;
            var round = StartOfRound.Instance;
            if (_phase == ScavPhase.Carry && round != null) Put(round, _goo.transform.position, "dropped (fled)");
            else Finish(true, "fled");
        }

        public void OnDeath()
        {
            if (_phase == ScavPhase.Idle) return;
            var round = StartOfRound.Instance;
            if (_phase == ScavPhase.Carry && round != null) Put(round, _goo.transform.position, "dropped (slime died)");
            else Finish(true, "slime died");
        }

        /// <summary>The ship is leaving and the slime is pulled back. A load goes on the deck now, before the game counts bodies.</summary>
        public void OnRecall(StartOfRound round, string reason = "ship taking off")
        {
            if (_phase == ScavPhase.Idle) return;
            if (_phase == ScavPhase.Carry && _goo.IsTooBig) PlaceInside(round, reason);
            else if (_phase == ScavPhase.Carry) Put(round, _goo.ScavHome(round), $"delivered ({reason})");
            else Finish(true, reason);
        }

        private static float Flat(Vector3 a, Vector3 b)
        {
            float dx = a.x - b.x, dz = a.z - b.z;
            return Mathf.Sqrt(dx * dx + dz * dz);
        }
    }
}
