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

        private static readonly Dictionary<int, ScavengerRunner> LiveRuns = new Dictionary<int, ScavengerRunner>();

        private int Me => _goo.GetInstanceID();
        private int _seenEatGen = TurretRiskSlots.EatenGeneration;
        private readonly Dictionary<ulong, string> _leftLogged = new Dictionary<ulong, string>();
        private int _leftLanding = -1;
        private readonly Dictionary<int, TurretItemVerdict> _verdicts = new Dictionary<int, TurretItemVerdict>();

        private TurretHoldWatch? _holdWatch;
        private TurretHoldWatch HoldWatch => _holdWatch ??= new TurretHoldWatch(Log);

        private readonly BusinessGooAI _goo;
        private ScavPhase _phase = ScavPhase.Idle;
        private ulong _bodyId;
        private int _companyLogged = -1;
        private GrabbableObject? _body;           // a Sell Bodies body (grown trip)
        private DeathRecord? _death;              // a crewmate death
        private Vector3 _goal;
        private float _reachStart;
        private float _nextScan;
        private float _nextNoRouteLog;
        private readonly List<GrabbableObject> _items = new List<GrabbableObject>();
        private int _carriedPlayer = -1;
        private readonly Dictionary<ulong, float> _ignore = new Dictionary<ulong, float>();
        private readonly CargoSpitter _spitter;
        private bool _spitting;
        private string _bodyName = "";
        private (int id, Vector3 inside, Vector3 outside) _entrance;
        private Vector3 _exitOut;
        private readonly HashSet<int> _triedEntrances = new HashSet<int>();
        private string _doorHow = "on foot";
        private float _legBest;
        private float _legProgressAt;

        private readonly CarrierStuck _carrier;
        private bool _pulled;

        public ScavengerRunner(BusinessGooAI goo) { _goo = goo; _spitter = new CargoSpitter(goo); _carrier = new CarrierStuck(goo, Log); }

        /// <summary>The slime is on a trip, and the normal wander must not move it.</summary>
        public bool Active => _phase != ScavPhase.Idle;
        public bool Carrying => _phase == ScavPhase.Carry;
        public bool Waiting => _phase == ScavPhase.Reach;
        public Vector3 Goal => _goal;

        private static bool Debug => ModLog.DebugOn;
        private static void Log(string m) { if (Debug) ModLog.Debug("Scavenger Slime: " + m); }

        internal bool TryJump(StartOfRound round, bool stuck)
        {
            if (_goo.JobFleeActive || _spitting) return false;
            if (_phase == ScavPhase.Carry)
                return _goo.TryCarrierJump(round, _goo.CarrierJumpHome(round), CarrierLeg.CarryHome,
                    Load(), load: _items.Count + (_carriedPlayer >= 0 ? 1 : 0), routeBlocked: stuck);
            if (_phase == ScavPhase.ToDoor && _entrance.outside != default)
            {
                bool started = _goo.TryDoorJump(round, _goo.ScavDoorTarget(_entrance.id, _entrance.outside), stuck);
                if (started) _doorHow = "by jump";
                return started;
            }
            return _phase == ScavPhase.ToTarget && TryFetchJump(round, stuck);
        }

        private bool TryFetchJump(StartOfRound round, bool blocked)
        {
            if (!TargetAvailable() || (_death != null && _death.Inside)) return false;
            bool mine = _death != null || (_body != null && _body.NetworkObject != null
                && Claimed.Contains(_body.NetworkObject.NetworkObjectId));
            return _goo.TryCarrierJump(round, _goal, CarrierLeg.Fetch, _death != null ? "crewmate body" : _bodyName,
                mine, DangerScan.ActiveTurretCovers(_goal), routeBlocked: blocked);
        }

        /// <summary>Called every AI interval. Returns true when the trip owns this tick.</summary>
        public bool Tick(StartOfRound round, float monster, float turnBack)
        {
            if (_holdWatch != null && _holdWatch.Check(_goo.transform.position))
            {
                _ignore.Clear();
                _nextScan = 0f;
            }
            if (_seenEatGen != TurretRiskSlots.EatenGeneration)
            {
                // A turret was eaten: the bodies round it are free to fetch at once.
                _seenEatGen = TurretRiskSlots.EatenGeneration;
                _ignore.Clear();
                _nextScan = 0f;
                DangerScan.Reset();
            }
            try
            {
                var cfg = GoodForBusinessPlugin.ModConfig;
                ScavengerDeaths.Poll(round);
                bool landed = round.shipHasLanded && !round.inShipPhase && !round.shipIsLeaving;
                if (_phase == ScavPhase.Idle && round.hangarDoorsClosed) landed = false; // a trip starts only once the door is open
                var i = new ScavengerInput
                {
                    Phase = _phase,
                    ShipLanded = landed,
                    RecallActive = GoodForBusiness.Patches.ShipRecall.Active,
                    SlimeDead = _goo.isEnemyDead,
                    Fleeing = _goo.HeldByOther,
                    MonsterNear = cfg.BraveOnJobs.Value && _phase == ScavPhase.Idle ? _goo.TargetedNow : monster < turnBack,
                    GaveUp = _goo.TripGaveUp,
                    ReachSeconds = cfg.ScavengerReachSeconds.Value,
                    ReachElapsed = Time.time - _reachStart,
                    OnCompanyMoon = ItemPool.IsCompanyScene(round.currentLevel != null ? round.currentLevel.sceneName : null),
                };
                if ((_phase == ScavPhase.Carry || _phase == ScavPhase.CarryOut) && !_spitting)
                {
                    _items.RemoveAll(it => it == null || it.NetworkObject == null || !it.NetworkObject.IsSpawned);
                    if (ScavengerTrip.LoadGone(_items.Count, _carriedPlayer >= 0))
                    {
                        Log("the load is gone (despawned).");
                        Finish(true, "load gone");
                        return true;
                    }
                }
                if (_phase == ScavPhase.Idle && i.OnCompanyMoon)
                {
                    if (_companyLogged != SlimeLaunch.LandingId) { _companyLogged = SlimeLaunch.LandingId; Log(ScavengerTrip.CompanyOffLine); }
                    return false;
                }
                if (_phase == ScavPhase.Idle && _goo.ScavInFacility) return TickIdleInside(round, cfg, landed, i.RecallActive);
                if (_phase == ScavPhase.Idle)
                {
                    if (!landed || i.RecallActive || i.MonsterNear || Time.time < _nextScan) return false;
                    using var scan = FrameWatch.Time("scavenger candidates");
                    if (!PickCandidate(round, cfg))
                    {
                        if (DriveDeadline.Expired) return true;
                        if (TryPickInside(round, cfg, landed, i.RecallActive)) { BeginInside(); return true; }
                        _nextScan = Time.time + ScanSeconds;
                        return false;
                    }
                    i.HasCandidate = true;
                    i.RouteOk = RouteOk(round, _goal, out float len);
                    var a = ScavengerTrip.Decide(i);
                    if (a == ScavAction.NoRoute && _death != null)
                    {
                        bool recordedInside = _death.Inside;
                        if (!recordedInside) ScavengerDeaths.Recheck(_death);
                        if (ScavengerTrip.AfterNoRoute(recordedInside, _death.Inside))
                        {
                            var door = _goo.ScavMainDoor(round);
                            if (!door.HasValue)
                            {
                                ScavengerDeaths.Explain(_death, "the body lies inside and there is no main entrance");
                                ScavengerDeaths.Release(_death);
                                _death = null;
                                _nextScan = Time.time + ScanSeconds;
                                return false;
                            }
                            ScavengerDeaths.Explain(_death, $"the target lies inside by {_death.Source}, switching to the main entrance");
                            _goal = door.Value;
                            i.RouteOk = RouteOk(round, _goal, out len);
                            a = ScavengerTrip.Decide(i);
                        }
                    }
                    bool jumped = a == ScavAction.NoRoute && TryFetchJump(round, true);
                    if (CarrierJump.KeepClaim(jumped, a == ScavAction.GoToTarget))
                    {
                        Begin(jumped ? Flat(_goo.transform.position, _goal) : len);
                        return true;
                    }
                    // Let a grown slime try a fire exit while this main-door route is blocked.
                    if (a == ScavAction.NoRoute && _death != null && _death.Inside)
                        _death.RetryReachAt = Time.time + IgnoreSeconds;
                    if (a == ScavAction.NoRoute && Time.time >= _nextNoRouteLog)
                    {
                        _nextNoRouteLog = Time.time + 60f;
                        if (_death != null) ScavengerDeaths.Explain(_death, _death.Inside ? "no route to the main entrance" : "no outside route to the load");
                        else Log("no route to the target, staying on the deck.");
                    }
                    ReleaseCandidate(false);
                    _nextScan = Time.time + ScanSeconds;
                    return false;
                }
                if (_spitting) return TickSpit();
                i.HasCandidate = true;
                RefreshGoal();
                i.TargetAvailable = TargetAvailable();
                i.TargetInside = _death != null && _death.Inside && _goo.IsTooBig;
                var pos = _goo.transform.position;
                i.AtTarget = Flat(pos, _goal) <= _goo.BodyReach + (i.TargetInside ? HomeReach : TakeReach)
                    && (_phase != ScavPhase.Inside || Mathf.Abs(pos.y - _goal.y) < 3f);
                i.AtDoor = _phase == ScavPhase.ToDoor ? Flat(pos, _goal) <= _goo.BodyReach + HomeReach : Flat(pos, _goal) <= GrownHome.ArriveMeters;
                i.PlayerNearby = _goo.ScavPlayerNearby;
                i.HasOtherEntrance = _phase == ScavPhase.ToDoor && OtherEntranceIndex(round) >= 0;
                i.StuckSeconds = _phase == ScavPhase.Carry ? CarryWatch(round, pos) : Stuck(pos);
                i.AtDeliver = _goo.ScavAtHome(round);
                return Act(round, ScavengerTrip.Decide(i));
            }
            catch (Exception e)
            {
                ModLog.WarnEvery($"Scavenger trip problem: {e.Message}");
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
                case ScavAction.GoToDoor:
                case ScavAction.GoToExit:
                    _goo.ScavGoal(_goal, false);
                    return true;
                case ScavAction.OtherEntrance:
                    SwitchEntrance(round);
                    return true;
                case ScavAction.TeleportToDoor:
                    if (_goo.TryDoorJump(round, _goo.ScavDoorTarget(_entrance.id, _entrance.outside), true))
                    {
                        _doorHow = "by jump";
                        _goo.ScavDoorFallback();
                        Log("no progress to the " + DoorLanding.Label(_entrance.id) + ", jumping to it.");
                    }
                    else
                    {
                        _doorHow = "by fallback";
                        Log("cannot reach the " + DoorLanding.Label(_entrance.id) + " on foot or by jump, jumping to it unseen.");
                        _goo.ScavTeleportOutside(round, _entrance.outside);
                    }
                    ResetLeg();
                    return true;
                case ScavAction.EnterFacility:
                    Log(ScavengerTrip.ReachedDoorLine(DoorLanding.Label(_entrance.id), _doorHow));
                    _goo.ScavEnter(round, _entrance.inside);
                    _phase = ScavPhase.Inside;
                    _goal = _death != null ? DeathPlace(_death) : _body != null ? _body.transform.position : _entrance.inside;
                    Log(ScavengerTrip.InsideLine(_bodyName, RouteMeters(_entrance.inside, _goal)));
                    ResetLeg();
                    _goo.ScavGoal(_goal, false);
                    return true;
                case ScavAction.ExitFacility:
                    Log(ScavengerTrip.OutLine(LabelOutside(_exitOut)));
                    _goo.ScavExit(round, _exitOut);
                    if (_phase == ScavPhase.CarryOut)
                    {
                        BeginCarry(round);
                    }
                    else Finish(false, "left the facility");
                    return true;
                case ScavAction.TeleportToGoal:
                    Log("stuck in the facility, jumping to the goal.");
                    _goo.ScavTeleportInside(round, _goal);
                    ResetLeg();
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
                    if (_phase == ScavPhase.Inside) Log(ScavengerTrip.AtBodyLine(_bodyName));
                    Take(round);
                    return true;
                case ScavAction.CarryOn:
                    _goo.ScavGoal(_carrier.OtherGoal ?? _goo.ScavHome(round), true);
                    return true;
                case ScavAction.Unstick:
                    if (!_carrier.Step(round, _goo.transform.position, _goo.ScavHome(round), false,
                        g => _goo.ScavGoal(g, true), () => StuckSpit(), () => PlaceInside("stuck, last resort")))
                        _goo.ScavGoal(_carrier.OtherGoal ?? _goo.ScavHome(round), true);
                    return true;
                case ScavAction.PulledAboard:
                    PullAboard(round);
                    return true;
                case ScavAction.Deliver:
                    if (_body != null) Log($"brought {_bodyName} to the ship.");
                    if (_goo.IsTooBig && CargoSpit.UseSpit(_goo.IsTooBig))
                    {
                        if (TakingOff(round)) PlaceInside("ship taking off");
                        else BeginSpit();
                    }
                    else Put(round, _goo.ScavHome(round), "delivered");
                    return true;
                case ScavAction.Drop:
                    Put(round, _goo.transform.position, "dropped");
                    return true;
                case ScavAction.HoldBack:
                    return _goo.BeginTripHold(_goal);
                case ScavAction.Abort:
                    Finish(true, _phase == ScavPhase.ToDoor && Stuck(_goo.transform.position) >= ScavengerTrip.DoorAbortSeconds
                        ? ScavengerTrip.AbortDoorReason(DoorLanding.Label(_entrance.id), ScavengerTrip.DoorAbortSeconds) : "turned back");
                    return false;
            }
            return false;
        }

        // ---- Picking what to fetch ----

        private bool PickCandidate(StartOfRound round, Configuration.PluginConfig cfg)
        {
            if (_goo.IsTooBig)
            {
                var rec = ScavengerDeaths.Claim(round, true);
                if (rec != null)
                {
                    var goal = rec.Inside ? _goo.ScavMainDoor(round) : DeathPlace(rec);
                    var fire = !rec.Inside && goal.HasValue ? DangerScan.TurretFireAt(goal.Value, 0f) : null;
                    if (fire != null)
                    {
                        HoldWatch.Note(fire, _goo.transform.position);
                        LogDeathSkip(rec);
                    }
                    else if (goal.HasValue)
                    {
                        _death = rec;
                        _body = null;
                        _goal = goal.Value;
                        return true;
                    }
                    ScavengerDeaths.Release(rec);
                }
            }
            return PickBodyCandidate(round, cfg);
        }

        private readonly HashSet<int> _deathSkipLogged = new HashSet<int>();
        private int _deathSkipLanding = -1;

        /// <summary>One line per crewmate body per landing: it lies in a turret's fire and is left there.</summary>
        private void LogDeathSkip(DeathRecord rec)
        {
            if (!Debug) return;
            if (_deathSkipLanding != SlimeLaunch.LandingId) { _deathSkipLogged.Clear(); _deathSkipLanding = SlimeLaunch.LandingId; }
            if (!_deathSkipLogged.Add(rec.Player)) return;
            Log(ScavengerTrip.SkipLine("crewmate body", TurretItemRules.WaitReason));
        }

        private bool PickBodyCandidate(StartOfRound round, Configuration.PluginConfig cfg)
        {
            var list = new List<ScavengerTrip.Body>();
            var objs = new List<GrabbableObject>();
            ScanBodies(list, objs);
            var ship = round.elevatorTransform.position;
            var me = _goo.transform.position;
            float range = ScavengerTrip.RangeFor(_goo.IsTooBig, cfg.ScavengerHaulRangeMeters.Value, cfg.ScavengerHaulRangeMetersTooBig.Value);
            int pick = ScavengerTrip.PickBody(list, ship.x, ship.y, ship.z, range, me.x, me.y, me.z);
            LogLeft(list, objs, ship, range, pick);
            if (pick < 0) return false;
            Claim(objs[pick]);
            _goal = _body!.transform.position;
            return true;
        }

        /// <summary>One line per body per reason per landing for every body that is seen and left.</summary>
        private void LogLeft(List<ScavengerTrip.Body> list, List<GrabbableObject> objs, Vector3 ship, float range, int pick)
        {
            if (!Debug) return;
            if (_leftLanding != SlimeLaunch.LandingId) { _leftLogged.Clear(); _leftLanding = SlimeLaunch.LandingId; }
            for (int k = 0; k < list.Count; k++)
            {
                if (k == pick) continue;
                var b = list[k];
                var g = objs[k];
                var no = g.NetworkObject;
                ulong id = no.NetworkObjectId;
                float ignored = _ignore.TryGetValue(id, out var until) ? until - Time.time : 0f;
                float shipM = Mathf.Sqrt((b.X - ship.x) * (b.X - ship.x) + (b.Y - ship.y) * (b.Y - ship.y) + (b.Z - ship.z) * (b.Z - ship.z));
                string? reason = ScavengerTrip.LeftWhy(b, shipM, range, Claimed.Contains(id), ignored, _verdicts.TryGetValue(k, out var v) ? v.Reason : null);
                if (reason == null) continue;
                if (_leftLogged.TryGetValue(id, out var last) && last == reason) continue;
                _leftLogged[id] = reason;
                Log(ScavengerTrip.SkipLine(g.itemProperties != null ? g.itemProperties.itemName : g.name, reason));
            }
        }

        private static string? NeverCarryWhy(GrabbableObject g)
            => LooseItemCarrier.NeverCarryWhy(new PorterItemFacts
            {
                Name = g.itemProperties != null ? g.itemProperties.itemName : "",
                InCart = PorterRun.InCart(g),
                OnCompanyCounter = SellCounterWatch.Has(g),
            });

        private void LogSkipped(GrabbableObject g, ulong id, string reason)
        {
            if (!Debug) return;
            if (_leftLanding != SlimeLaunch.LandingId) { _leftLogged.Clear(); _leftLanding = SlimeLaunch.LandingId; }
            if (_leftLogged.TryGetValue(id, out var last) && last == reason) return;
            _leftLogged[id] = reason;
            Log(ScavengerTrip.SkipLine(g.itemProperties != null ? g.itemProperties.itemName : g.name, reason));
        }

        private void Claim(GrabbableObject body)
        {
            _body = body;
            _death = null;
            _bodyName = body.itemProperties != null ? body.itemProperties.itemName : "body";
            _bodyId = body.NetworkObject.NetworkObjectId;
            Claimed.Add(_bodyId);
            if (body is DeadSlimeItem ds) Log($"takes Dead Slime ({ds.SlimeKind}).");
        }

        /// <summary>Every free monster body and Dead Slime, with its place. Sell Bodies gates only the monster bodies.</summary>
        private void ScanBodies(List<ScavengerTrip.Body> list, List<GrabbableObject> objs)
        {
            _verdicts.Clear();
            var all = ItemSnapshot.Items;
            foreach (var g in all)
            {
                if (DriveDeadline.Expired) break;
                if (g == null || g.deactivated || FinishedCargo.Contains(g)) continue;
                bool slime = g is DeadSlimeItem;
                bool sellBody = SellBodies.Usable && SellBodies.IsBody(g);
                if (!slime && !sellBody) continue;
                var no = g.NetworkObject;
                if (no == null || !no.IsSpawned) continue;
                string? reason = NeverCarryWhy(g);
                if (reason != null)
                {
                    LogSkipped(g, no.NetworkObjectId, reason);
                    continue;
                }
                // The one carrier rule: a body that a slime made is a Forager's.
                var kind = new PorterItemFacts { IsBody = sellBody, IsDeadSlime = slime, MadeBySlime = SlimeMade.Has(g) };
                if (!LooseItemCarrier.IsScavengerKind(kind))
                {
                    LogSkipped(g, no.NetworkObjectId, LooseItemCarrier.OtherCarrierWhy(ItemCarrier.Forager, "made by a slime"));
                    continue;
                }
                bool taken = Claimed.Contains(no.NetworkObjectId) || (_ignore.TryGetValue(no.NetworkObjectId, out var until) && Time.time < until);
                var p = g.transform.position;
                bool held = g.isHeld || g.isHeldByEnemy;
                bool inShip = g.isInShipRoom || g.isInElevator || ShipClearance.InShip(p);
                bool inside = !held && !inShip && GooSpawner.InFacilityAt(p);
                bool skip = taken;
                if (!taken && !held && !inShip && !inside)
                {
                    var v = TurretVerdict(p);
                    _verdicts[objs.Count] = v;
                    skip = v.Action == TurretItemAction.Wait;
                }
                list.Add(new ScavengerTrip.Body
                {
                    Id = objs.Count, X = p.x, Y = p.y, Z = p.z, Held = held, InShip = inShip, DeadSlime = slime,
                    Inside = inside, Skip = skip,
                });
                objs.Add(g);
            }
        }

        /// <summary>The Porter's verdict for a load in a turret's fire. A Scavenger never hunts the turret.</summary>
        private TurretItemVerdict TurretVerdict(Vector3 pos)
        {
            var turret = DangerScan.TurretFireAt(pos, 0f);
            var verdict = TurretItemRules.Decide(new TurretItemFacts { Covered = turret != null });
            if (turret != null) HoldWatch.Note(turret, _goo.transform.position);
            return verdict;
        }

        private const int InsideScanMax = 6;
        private string? _insideWhy;

        private void LogInsideWhy(string why)
        {
            if (_insideWhy == why) return;
            _insideWhy = why;
            Log("will not go into the facility: " + why + ".");
        }

        /// <summary>A grown slime with nothing outside looks for a body inside. Sets up a trip to the door when it finds one.</summary>
        private bool TryPickInside(StartOfRound round, Configuration.PluginConfig cfg, bool landed, bool recall)
        {
            if (_goo.IsTooBig || !cfg.ScavengerEntersFacility.Value || !landed || recall) return false;
            if (Time.time < _nextInsideScan) return false;
            _nextInsideScan = Time.time + 10f;
            var ents = _goo.ScavEntrances(round);
            var pos = _goo.transform.position;
            if (_goo.ScavAboard(round) && ShipWalkMap.Ready && !ShipWalkMap.CanLeave(pos)) { LogInsideWhy("cannot leave the ship from here"); return false; }
            if (ents.Count == 0) { LogInsideWhy("no entrance in the list (0 known)"); return false; }
            var death = ScavengerDeaths.Claim(round, false);
            var cand = InsideCandidates(pos);
            if (death == null && cand.Count == 0) return false;
            var from = _goo.ScavRamp() ?? pos;
            var outLegs = new float?[ents.Count];
            bool jumpOn = cfg.SuperJumpEnabled.Value;
            float jumpMax = _goo.ScavJumpMeters;
            for (int e = 0; e < ents.Count; e++)
                outLegs[e] = ScavengerTrip.OutsideLeg(BusinessGooAI.NavLength(from, ents[e].outside, out float l) ? l : (float?)null,
                    Vector2.Distance(new Vector2(from.x, from.z), new Vector2(ents[e].outside.x, ents[e].outside.z)), jumpOn, jumpMax).meters;
            float limit = cfg.ScavengerFacilityHaulMeters.Value;
            var res = new List<ScavengerTrip.InsideBody>();
            var entOf = new Dictionary<int, int>();

            void AddRoute(int id, Vector3 target, bool slime)
            {
                var legs = new List<(float? outside, float? inside)>();
                for (int e = 0; e < ents.Count; e++)
                {
                    float? indoor = BusinessGooAI.RouteLength(ents[e].inside, target, out float il) ? il : (float?)null;
                    legs.Add((outLegs[e], indoor <= limit ? indoor : null));
                }
                int best = ScavengerTrip.PickEntrance(legs);
                if (best < 0) return;
                entOf[id] = best;
                res.Add(new ScavengerTrip.InsideBody { Id = id, DeadSlime = slime, RouteMeters = legs[best].inside, TotalMeters = legs[best].outside!.Value + legs[best].inside!.Value });
            }

            if (death != null)
            {
                AddRoute(0, DeathPlace(death), false);
                if (ScavengerTrip.PickInside(res, limit) >= 0)
                {
                    _death = death;
                    _body = null;
                    _bodyName = $"crewmate {death.Player}'s body";
                    _entrance = ents[entOf[0]];
                    _goal = _entrance.outside;
                    Log($"goes into the facility for {_bodyName} by {death.Source} (route {res[0].RouteMeters:0} m).");
                    return true;
                }
                ScavengerDeaths.Explain(death, $"no route (walk or super jump to a door, then walk) to the body within {limit:0} m of an entrance");
                death.RetryEntryAt = Time.time + IgnoreSeconds;
                ScavengerDeaths.Release(death);
                return false;
            }
            foreach (var (obj, k) in cand)
            {
                if (DriveDeadline.Expired) break;
                AddRoute(k, obj.transform.position, obj is DeadSlimeItem);
            }
            int pick = ScavengerTrip.PickInside(res, cfg.ScavengerFacilityHaulMeters.Value);
            if (pick < 0) return false;
            var chosen = cand.Find(c => c.k == pick).obj;
            var ent = ents[entOf[pick]];
            Claim(chosen);
            _entrance = ent;
            _goal = ent.outside;
            float total = 0f;
            foreach (var r in res) if (r.Id == pick) total = r.RouteMeters ?? 0f;
            Log($"goes into the facility for {_bodyName} (route {total:0} m).");
            return true;
        }

        private float _nextInsideScan;

        private List<(GrabbableObject obj, int k)> InsideCandidates(Vector3 pos)
        {
            var list = new List<ScavengerTrip.Body>();
            var objs = new List<GrabbableObject>();
            ScanBodies(list, objs);
            var found = new List<(GrabbableObject obj, int k)>();
            for (int k = 0; k < list.Count; k++) if (list[k].Inside && !list[k].Skip) found.Add((objs[k], k));
            found.Sort((a, b) => Flat(pos, a.obj.transform.position).CompareTo(Flat(pos, b.obj.transform.position)));
            if (found.Count > InsideScanMax) found.RemoveRange(InsideScanMax, found.Count - InsideScanMax);
            return found;
        }

        private void BeginInside()
        {
            _phase = ScavPhase.ToDoor;
            _triedEntrances.Clear();
            _doorHow = "on foot";
            JobCourage.Tally.Start("Scavenger");
            _items.Clear();
            _carriedPlayer = -1;
            ResetLeg();
            _goo.ScavGoal(_goal, false);
        }

        /// <summary>The slime stands inside with no trip: it picks up the next body in reach of its route, or walks out.</summary>
        private bool TickIdleInside(StartOfRound round, Configuration.PluginConfig cfg, bool landed, bool recall)
        {
            if (_goo.isEnemyDead || _goo.HeldByOther || recall) return false;
            var pos = _goo.transform.position;
            if (landed && cfg.ScavengerEntersFacility.Value && !_goo.TripGaveUp && !_goo.IsTooBig)
            {
                int best = -1;
                float bestD = float.MaxValue;
                bool bestSlime = true;
                GrabbableObject? pickObj = null;
                foreach (var (obj, k) in InsideCandidates(pos))
                {
                    if (!BusinessGooAI.RouteLength(pos, obj.transform.position, out float len) || len > cfg.ScavengerFacilityHaulMeters.Value) continue;
                    bool slime = obj is DeadSlimeItem;
                    if (best < 0 || (bestSlime && !slime) || (bestSlime == slime && len < bestD)) { best = k; bestD = len; bestSlime = slime; pickObj = obj; }
                }
                if (pickObj != null)
                {
                    Claim(pickObj);
                    _entrance = default;
                    _goal = pickObj.transform.position;
                    Log($"goes into the facility for {_bodyName} (route {bestD:0} m).");
                    _phase = ScavPhase.Inside;
                    JobCourage.Tally.Start("Scavenger");
                    _items.Clear();
                    _carriedPlayer = -1;
                    ResetLeg();
                    _goo.ScavGoal(_goal, false);
                    return true;
                }
            }
            return BeginLeave(round);
        }

        /// <summary>Picks the nearest exit and starts the walk out.</summary>
        private bool BeginLeave(StartOfRound round)
        {
            if (!PickExit(round, default)) return false;
            _phase = ScavPhase.Leave;
            ResetLeg();
            _goo.ScavGoal(_goal, false);
            return true;
        }

        /// <summary>Sets the goal to the nearest exit by walking route. <paramref name="fallback"/> is the door the slime came by.</summary>
        private bool PickExit(StartOfRound round, (int id, Vector3 inside, Vector3 outside) fallback)
        {
            var ents = _goo.ScavEntrances(round);
            var pos = _goo.transform.position;
            var opts = new List<EntranceOption>();
            foreach (var e in ents) opts.Add(new EntranceOption(e.id, BusinessGooAI.NavLength(pos, e.inside, out float l) ? l : (float?)null, Flat(pos, e.inside)));
            int id = GrownHome.PickNearest(opts);
            foreach (var e in ents)
                if (e.id == id) { _goal = e.inside; _exitOut = e.outside; return true; }
            if (fallback.inside != default) { _goal = fallback.inside; _exitOut = fallback.outside; return true; }
            return false;
        }

        private string LabelOutside(Vector3 outside)
        {
            foreach (var e in _goo.ScavEntrances(StartOfRound.Instance)) if (Flat(e.outside, outside) < 2f) return DoorLanding.Label(e.id);
            return DoorLanding.Label(0);
        }

        /// <summary>The nearest entrance not tried yet this trip with a walk inside from its inside point, or -1.</summary>
        private int OtherEntranceIndex(StartOfRound round)
        {
            var ents = _goo.ScavEntrances(round);
            var legs = new List<(float? outside, float? inside)>();
            var target = _death != null ? DeathPlace(_death) : _body != null ? _body.transform.position : _goal;
            for (int e = 0; e < ents.Count; e++)
            {
                if (ents[e].id == _entrance.id || _triedEntrances.Contains(ents[e].id)) { legs.Add((null, null)); continue; }
                float? inside = BusinessGooAI.RouteLength(ents[e].inside, target, out float il) ? il : (float?)null;
                legs.Add((Flat(_goo.transform.position, ents[e].outside), inside));
            }
            return ScavengerTrip.PickEntrance(legs);
        }

        private void SwitchEntrance(StartOfRound round)
        {
            int k = OtherEntranceIndex(round);
            if (k < 0) return;
            var ents = _goo.ScavEntrances(round);
            _triedEntrances.Add(_entrance.id);
            string from = DoorLanding.Label(_entrance.id);
            _entrance = ents[k];
            _goal = _entrance.outside;
            _doorHow = "on foot";
            Log(ScavengerTrip.OtherEntranceLine(from, DoorLanding.Label(_entrance.id), ScavengerTrip.DoorNoProgressSeconds));
            ResetLeg();
            _goo.ScavGoal(_goal, false);
        }

        /// <summary>Host only. A teleporter pad moved the slime: the best distance so far no longer counts as progress.</summary>
        internal void OnPadMoved() => ResetLeg();

        private void ResetLeg()
        {
            _legBest = float.MaxValue;
            _legProgressAt = Time.time;
        }

        private float Stuck(Vector3 pos)
        {
            float d = Flat(pos, _goal);
            if (d < _legBest - 1f || _legBest == float.MaxValue) { _legBest = d; _legProgressAt = Time.time; }
            return Time.time - _legProgressAt;
        }

        private void ReleaseCandidate(bool ignoreIt)
        {
            if (_bodyId != 0)
            {
                Claimed.Remove(_bodyId);
                if (ignoreIt && _body != null) _ignore[_bodyId] = Time.time + IgnoreSeconds;
                _bodyId = 0;
            }
            if (_death != null) ScavengerDeaths.Release(_death);
            _body = null;
            _death = null;
        }

        private static Vector3 DeathPlace(DeathRecord rec)
        {
            var body = SlimeCarry.BodyOf(rec.Player);
            if (body != null && !body.deactivated) return ScavengerDeaths.BodyPos(body);
            return rec.Place;
        }

        private void RefreshGoal()
        {
            if (_phase == ScavPhase.Carry || _phase == ScavPhase.CarryOut || _phase == ScavPhase.Leave || _phase == ScavPhase.ToDoor) return;
            if (_body != null) _goal = _body.transform.position;
            else if (_death != null && (!_death.Inside || _phase == ScavPhase.Inside)) _goal = DeathPlace(_death);
        }

        private bool TargetAvailable()
        {
            if (_body != null)
                return !_body.deactivated && !_body.isHeld && !_body.isHeldByEnemy && !_body.isInShipRoom && !_body.isInElevator
                    && NeverCarryWhy(_body) == null;
            if (_death != null)
            {
                var scripts = StartOfRound.Instance.allPlayerScripts;
                if (_death.Player < 0 || _death.Player >= scripts.Length) return false;
                var p = scripts[_death.Player];
                if (p == null || !p.isPlayerDead || p.disconnectedMidGame) return false;
                var body = SlimeCarry.BodyOf(_death.Player);
                if (body != null && body.grabBodyObject != null && NeverCarryWhy(body.grabBodyObject) != null) return false;
                if ((_phase == ScavPhase.ToDoor || _phase == ScavPhase.Inside) && (body == null || body.deactivated)) return false;
                return true;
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

        private void Begin(float routeLength)
        {
            _phase = ScavPhase.ToTarget;
            JobCourage.Tally.Start("Scavenger");
            _items.Clear();
            _carriedPlayer = -1;
            string what = _death != null ? $"crewmate {_death.Player} ({(_death.Inside ? "died inside" : "died outside")}, by {_death.Source})" : "a monster body";
            Log($"trip starts: target {what} at {_goal}, route {routeLength:0} m.");
            _goo.ScavGoal(_goal, false);
        }

        // ---- Taking and putting down ----

        private void Take(StartOfRound round)
        {
            var sync = _goo.Sync;
            if (sync == null) { Finish(true, "no sync"); return; }
            bool pull = _phase == ScavPhase.Reach;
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
                    if (it.NetworkObject == null || !it.NetworkObject.IsSpawned || NeverCarryWhy(it) != null) continue;
                    if (pull ? !it.isInFactory : Flat(pos, it.transform.position) > 10f) continue;
                    _items.Add(it);
                    sync.CarryItemClientRpc(it.NetworkObject, true, pullTo, pull);
                }
                if (pull) sync.TendrilClientRpc(_goal, false);
            }
            bool indoors = _phase == ScavPhase.Inside;
            if (indoors && _death == null) Log($"took {_bodyName} inside the facility.");
            else Log($"took {Load()}.");
            if (_carriedPlayer < 0 && _items.Count == 0)
            {
                Finish(true, "nothing to bring back");
                return;
            }
            if (indoors)
            {
                _phase = ScavPhase.CarryOut;
                if (!PickExit(round, _entrance)) { Put(round, _goo.transform.position, "no exit known"); return; }
                ResetLeg();
                _goo.ScavGoal(_goal, false);
                return;
            }
            BeginCarry(round);
        }

        /// <summary>The load is taken and the slime heads for the ship. The stuck watch and the goal start fresh.</summary>
        private void BeginCarry(StartOfRound round)
        {
            _phase = ScavPhase.Carry;
            _goal = _goo.ScavHome(round);
            _carrier.Reset();
            ResetLeg();
            _goo.ScavGoal(_goal, true);
            int bodies = _items.Count + (_carriedPlayer >= 0 ? 1 : 0);
            Log($"heading home with {bodies} {(bodies == 1 ? "body" : "bodies")}, route {RouteMeters(_goo.transform.position, _goal):0} m.");
        }

        private static float RouteMeters(Vector3 from, Vector3 to)
        {
            var path = new NavMeshPath();
            if (!NavMesh.CalculatePath(from, to, NavMesh.AllAreas, path) || path.status != NavMeshPathStatus.PathComplete || path.corners.Length < 2) return Flat(from, to);
            float len = 0f;
            for (int k = 1; k < path.corners.Length; k++) len += Vector3.Distance(path.corners[k - 1], path.corners[k]);
            return len;
        }

        /// <summary>Carry tick: logs a refusal that lasts, and returns the seconds without progress toward home.</summary>
        private float CarryWatch(StartOfRound round, Vector3 pos)
        {
            var home = _carrier.OtherGoal ?? _goo.ScavHome(round);
            float quiet = _carrier.Watch(pos, home, false);
            _carrier.LogRefusal(pos);
            return quiet;
        }

        /// <summary>A too-big slime that cannot reach the stand point spits its load in from where it is.</summary>
        private void StuckSpit()
        {
            _goo.HaltForSpit();
            _spitter.Begin("Scavenger", CargoList(), true);
            _spitting = true;
        }

        /// <summary>The ship takes off. The load goes on the ship floor now. The trip is counted as pulled aboard, not delivered.</summary>
        private void PullAboard(StartOfRound round)
        {
            _pulled = true;
            if (_goo.IsTooBig) PlaceInside("pulled aboard at take-off");
            else Put(round, _goo.ScavHome(round), "pulled aboard at take-off");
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
                Log($"{how} {Load()} {(aboard ? "on the ship" : "at " + origin)}. {OnShipFloor()}.");
            }
            if (_body != null && !how.StartsWith("delivered") && !_pulled) Log($"left {_bodyName} ({how}).");
            _carriedPlayer = -1;
            Finish(false, how);
        }

        /// <summary>Host. Sends the carried items and body to one late client. Returns how many.</summary>
        internal int ResendTo(SlimeNetworkSync sync, ClientRpcParams target)
        {
            int sent = 0;
            foreach (var it in _items)
            {
                if (it == null || it.NetworkObject == null || !it.NetworkObject.IsSpawned) continue;
                sync.CarryItemClientRpc(it.NetworkObject, true, default, false, target);
                sent++;
            }
            if (_carriedPlayer >= 0) { sync.CarryBodyClientRpc(_carriedPlayer, true, default, false, target); sent++; }
            return sent;
        }

        private string Load() => ScavengerLoad.Describe(_carriedPlayer >= 0, _body != null, _items.Count - (_body != null ? 1 : 0), _body is DeadSlimeItem);

        private static bool TakingOff(StartOfRound round) => GoodForBusiness.Patches.ShipRecall.Active || round.shipIsLeaving || round.inShipPhase;

        private List<Cargo> CargoList()
        {
            var list = new List<Cargo>();
            if (_carriedPlayer >= 0) list.Add(new Cargo(_carriedPlayer));
            foreach (var it in _items) if (it != null) list.Add(new Cargo(it, false));
            return list;
        }

        /// <summary>A too-big slime is in front of the doorway: it spits the whole load in, one thing at a time.</summary>
        private void BeginSpit()
        {
            _goo.HaltForSpit();
            _spitter.Begin("Scavenger", CargoList());
            _spitting = true;
        }

        private bool TickSpit()
        {
            if (!_spitter.Tick()) return true;
            _spitting = false;
            Log($"delivered {Load()} by spitting through the doorway. {OnShipFloor()}.");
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
        private void PlaceInside(string why)
        {
            ReclaimSpit();
            _spitter.PlaceInsideNow("Scavenger", CargoList(), why);
            Log($"{(_pulled ? "" : "delivered ")}({why}) {Load()} on the ship. {OnShipFloor()}.");
            _carriedPlayer = -1;
            Finish(false, why);
        }

        private static Vector3 Local(StartOfRound round, Vector3 world, bool aboard) =>
            aboard && round.elevatorTransform != null ? round.elevatorTransform.InverseTransformPoint(world) : world;

        /// <summary>How many of the carried things lie on the ship floor. The game's body count sees crewmate corpses only.</summary>
        private string OnShipFloor()
        {
            int total = 0, aboard = 0;
            foreach (var it in _items)
            {
                if (it == null) continue;
                total++;
                if (it.isInShipRoom || ShipClearance.InShip(it.transform.position)) aboard++;
            }
            return $"{aboard} of {total} on the ship floor";
        }

        /// <summary>Ends the trip. With abort, the unclaimed target goes back and the slime heads home.</summary>
        private void Finish(bool abort, string why)
        {
            if (_phase == ScavPhase.Reach) _goo.Sync?.TendrilClientRpc(_goal, false);
            _holdWatch?.Clear();
            LiveRuns.Remove(Me);
            bool delivered = !abort;
            if (_phase != ScavPhase.Idle && _phase != ScavPhase.Leave)
            {
                if (abort) JobCourage.Tally.Abandon("Scavenger", why);
                else if (_pulled) JobCourage.Tally.PulledAtTakeOff("Scavenger");
                else JobCourage.Tally.Finish("Scavenger");
            }
            if (abort) { ReleaseCandidate(true); Log("trip ended: " + why + "."); }
            else
            {
                if (_bodyId != 0) Claimed.Remove(_bodyId);
                _bodyId = 0;
                _body = null;
                _death = null;
            }
            _items.Clear();
            _carriedPlayer = -1;
            _spitting = false;
            _pulled = false;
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
            if ((_phase == ScavPhase.Carry || _phase == ScavPhase.CarryOut) && round != null) Put(round, _goo.transform.position, "dropped (fled)");
            else Finish(true, "fled");
        }

        public void OnDeath()
        {
            if (_phase == ScavPhase.Idle) return;
            var round = StartOfRound.Instance;
            if ((_phase == ScavPhase.Carry || _phase == ScavPhase.CarryOut) && round != null) Put(round, _goo.transform.position, "dropped (slime died)");
            else Finish(true, "slime died");
        }

        /// <summary>The ship is leaving and the slime is pulled back. A load goes on the deck now, before the game counts bodies.</summary>
        public void OnRecall(StartOfRound round, string reason = "ship taking off")
        {
            if (_phase == ScavPhase.Idle) return;
            if (_phase == ScavPhase.CarryOut) Put(round, _goo.transform.position, reason);
            else if (_phase == ScavPhase.Carry) PullAboard(round);
            else Finish(true, reason);
        }

        private static float Flat(Vector3 a, Vector3 b)
        {
            float dx = a.x - b.x, dz = a.z - b.z;
            return Mathf.Sqrt(dx * dx + dz * dz);
        }
    }
}
