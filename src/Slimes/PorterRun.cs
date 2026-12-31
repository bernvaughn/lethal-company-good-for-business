using System;
using System.Collections.Generic;
using System.Linq;
using GoodForBusiness.Compat;
using GoodForBusiness.Core;
using GoodForBusiness.Logic;
using GoodForBusiness.Patches;
using Unity.Netcode;
using UnityEngine;

namespace GoodForBusiness.Slimes
{
    /// <summary>
    /// Host only. One Porter Slime run: go to a pile of held-before scrap at the main entrance, or to the dropship items,
    /// take some, carry them to the ship and drop them. The rules are in <see cref="PorterRules"/>.
    /// </summary>
    internal sealed class PorterRun
    {
        private enum Phase { Idle, ToDropship, ToTrap, ToPile, ToCart, ToShip, Spitting }

        private const float ScanSeconds = 3f;
        private const float CartReachMeters = 1.8f;

        private static readonly ClaimBook<GrabbableObject> Claimed = new ClaimBook<GrabbableObject>();
        /// <summary>Runs that are on a job now, by slime id. A claim of any other owner is free.</summary>
        private static readonly Dictionary<int, PorterRun> Live = new Dictionary<int, PorterRun>();
        private static readonly TrapWatch Watch = new TrapWatch();
        private static int _trapWatchLanding = -1;
        private static readonly TrapDecisionLog Decisions = new TrapDecisionLog();
        private float _nextWatch;
        private readonly Dictionary<int, NetworkObject> _watchObjs = new Dictionary<int, NetworkObject>();

        private int Me => _goo.GetInstanceID();
        private bool IsLiveRun => _phase != Phase.Idle && _goo != null && !_goo.isEnemyDead && !_goo.Captured;
        private static bool OwnerLive(int owner) => Live.TryGetValue(owner, out var r) && r.IsLiveRun;

        // Back-off after a run that carried nothing.
        private int _emptyStreak, _backoffLanding = -1;
        private float _backoffUntil;
        private readonly HashSet<int> _backoffKeys = new HashSet<int>();
        private readonly HashSet<int> _runKeys = new HashSet<int>();
        private readonly Dictionary<int, string> _skipLogged = new Dictionary<int, string>();
        private int _skipLanding = -1;
        private static readonly HashSet<GrabbableObject> Refused = new HashSet<GrabbableObject>();
        /// <summary>Items a Porter dropped on a hit or a time-out. Any later run takes them, like a delivered item.</summary>
        internal static readonly HashSet<GrabbableObject> Dropped = new HashSet<GrabbableObject>();

        /// <summary>Host side: where a player-dropped item lay when it was last seen, and since when it has lain still.</summary>
        private static readonly Dictionary<GrabbableObject, (Vector3 pos, float since)> SurfaceDrops = new Dictionary<GrabbableObject, (Vector3, float)>();
        private const float DropMoveMeters = 0.5f;

        private readonly Dictionary<GrabbableObject, PorterItemSource> _source = new Dictionary<GrabbableObject, PorterItemSource>();
        private bool _tallied;
        private float _nextPathCheck;
        private int _pathMisses;

        private readonly BusinessGooAI _goo;
        private readonly System.Random _rng = new System.Random();
        private readonly List<GrabbableObject> _pile = new List<GrabbableObject>();
        /// <summary>Items that lie in an active turret's fire: the time each may be taken.</summary>
        private static readonly Dictionary<GrabbableObject, float> TurretDeferred = new Dictionary<GrabbableObject, float>();
        private readonly List<GrabbableObject> _carried = new List<GrabbableObject>();
        private RunClock _clock;
        private Phase _phase = Phase.Idle;
        private GrabbableObject? _cart;
        private bool _pushing;
        private float _nextScan, _nextTrapScan, _nextRefill, _limit = PorterRules.TimeoutMin, _routeMeters;
        private readonly List<(float t, Vector3 p)> _samples = new List<(float t, Vector3 p)>();
        private readonly HashSet<string> _diag = new HashSet<string>();
        private int _diagLanding = -1;
        private readonly List<string> _leftOut = new List<string>();
        private int _noted;
        private List<NetworkObject> _traps = new List<NetworkObject>();
        private NetworkObject? _hunt;
        private Turret? _huntTurret;
        private readonly TrapApproach _approach = new TrapApproach();
        private bool _waitNearNow, _scaredShown;
        private bool _waiting;
        private bool _finishNow;
        private float _nextSpot;
        private Vector3? _waitSpot;
        private bool _freePending;
        /// <summary>Traps that a Porter gave up on this landing. A give-up ends after a while or when the turret is held.</summary>
        private static readonly TrapGiveUps GiveUps = new TrapGiveUps();

        private bool GaveUp(NetworkObject t)
        {
            var tu = t.GetComponentInChildren<Turret>();
            return GiveUps.Blocks(TrapId(t), Time.time, tu != null && TurretAuraHold.IsHeld(tu));
        }

        /// <summary>The turret this Porter goes to eat now, or null. That one turret does not send it away.</summary>
        internal Turret? HuntTurret => _waiting ? null : TrapTurret;
        internal Turret? TrapTurret => _phase == Phase.ToTrap && _hunt != null && _hunt.IsSpawned ? _huntTurret : null;

        private readonly CargoSpitter _spitter;

        public PorterRun(BusinessGooAI goo, bool forager = false) { _goo = goo; _spitter = new CargoSpitter(goo); Forager = forager; }

        /// <summary>True for a Forager Slime: the same run, with a pile of loose outdoor items (see <see cref="ForageRules"/>).</summary>
        public bool Forager { get; }

        /// <summary>The run carries cargo to the ship and is on its way.</summary>
        internal IReadOnlyList<GrabbableObject> CarriedList => _carried;
        public bool CarryingToShip => _phase == Phase.ToShip && _carried.Count > 0;
        private string Label => Forager ? "Forager" : "Porter";

        public bool Active => _phase != Phase.Idle;
        public Vector3? GoalPoint { get; private set; }
        public bool Returning { get; private set; }
        public int CarriedCount => _carried.Count + (_pushing ? 1 : 0);

        private static bool DebugOn => ModLog.DebugOn;
        private void Log(string text) { if (DebugOn) ModLog.Debug(Label + " Slime: " + text); }

        private static float Flat(Vector3 a, Vector3 b) { a.y = 0f; b.y = 0f; return (a - b).magnitude; }

        /// <summary>The facts the pure rules need about an item.</summary>
        internal static PorterItemFacts Facts(GrabbableObject g, bool delivered)
        {
            var props = g.itemProperties;
            var round = StartOfRound.Instance;
            var parent = g.transform.parent;
            bool inContainer = parent != null && parent != (round != null ? round.propsContainer : null)
                && parent != (round != null ? round.elevatorTransform : null)
                && parent != (RoundManager.Instance != null ? RoundManager.Instance.spawnedScrapContainer : null)
                && parent.GetComponentInParent<GrabbableObject>() != null;
            bool made = SlimeMade.Has(g);
            return new PorterItemFacts
            {
                Name = props != null ? props.itemName : "",
                Held = g.isHeld,
                HeldByEnemy = g.isHeldByEnemy,
                Pocketed = g.isPocketed,
                Deactivated = g.deactivated,
                HasParent = g.parentObject != null,
                InContainer = inContainer,
                InShipRoom = InShipNow(g),
                ShipMeters = ShipMeters(g),
                FlaggedInShip = g.isInShipRoom || g.isInElevator,
                // A spawned item keeps isInFactory at its default (true), so a slime-made item is judged by its position.
                InFactory = made ? GooSpawner.InFacilityAt(g.transform.position) : g.isInFactory,
                MadeBySlime = made,
                PorterDropped = Dropped.Contains(g),
                HasBeenHeld = g.hasBeenHeld,
                FromDropship = delivered,
                IsBody = g is RagdollGrabbableObject || (SellBodies.Usable && SellBodies.IsBody(g)),
                IsDeadSlime = g is DeadSlimeItem,
                IsSlime = g is BabySlimeItem || g.GetComponent<BabySlime>() != null,
                IsEgg = g is Egg.SlimeEggItem,
                Finished = FinishedCargo.Contains(g),
                IsScrap = props != null && props.isScrap,
            };
        }

        /// <summary>True when the item lies in the ship, judged by position. The item's own flags count only when the round has no ship room bounds.</summary>
        internal static bool InShipNow(GrabbableObject g)
        {
            var round = StartOfRound.Instance;
            if (round == null || round.shipInnerRoomBounds == null) return g.isInShipRoom || g.isInElevator;
            return ShipClearance.InShip(g.transform.position);
        }

        /// <summary>Flat distance in metres from the item to the ship, or -1 when the ship is unknown.</summary>
        internal static float ShipMeters(GrabbableObject g)
        {
            var round = StartOfRound.Instance;
            if (round == null) return -1f;
            Vector3 c;
            if (round.shipInnerRoomBounds != null) c = round.shipInnerRoomBounds.bounds.center;
            else if (round.elevatorTransform != null) c = round.elevatorTransform.position;
            else return -1f;
            var d = g.transform.position - c;
            return new Vector2(d.x, d.z).magnitude;
        }

        /// <summary>Called every AI interval. Returns true while the run owns the slime.</summary>
        public bool Tick(StartOfRound round, float monster, float turnBack, bool company)
        {
            var cfg = GoodForBusinessPlugin.ModConfig;
            AirNet(_goo);
            bool monsterNear = monster < turnBack;
            bool open = round.shipHasLanded && !round.hangarDoorsClosed && !round.inShipPhase && !round.shipIsLeaving;
            bool aboard = !_goo.IsTooBig && _goo.AboardNow(round);
            if (_holdWatch != null && Time.time >= _nextHoldCheck)
            {
                _nextHoldCheck = Time.time + 1f;
                CheckHold();
            }
            if (_phase == Phase.Idle)
            {
                if (!cfg.SlimesWander.Value || ShipRecall.Active || !open || Time.time < _nextScan) return false;
                _nextScan = Time.time + ScanSeconds;
                BuildPile(company);
                var input = new PorterStartInput
                {
                    Open = open, WanderOn = true, Recall = false,
                    GaveUp = _goo.TripGaveUp, Home = _goo.PorterAtHome(round),
                    Brave = cfg.BraveOnJobs.Value, Targeted = _goo.TargetedNow, MonsterNear = monsterNear,
                    PileCount = _pile.Count, NotedCount = _noted,
                    Aboard = aboard, TooBig = _goo.IsTooBig, CanWalkOut = _goo.PorterCanStart(round),
                    LaunchOn = _goo.PorterLaunchOn, LaunchBusy = _goo.PorterLaunchBusy(),
                };
                float landedFor = 0f;
                ItemDropship? ship = null;
                if (!Forager && cfg.GiantsOpenDropship.Value && (!aboard || _goo.PorterLaunchOn) && DropshipOpenPatch.TryGetIncoming(out var incoming, out bool isLanded, out float timeLeft)
                    && DropshipOpenPatch.Claim.CanTake(_goo.GetInstanceID(), Time.time))
                {
                    ship = incoming;
                    if (isLanded) DropshipOpenPatch.TryGetLanded(out _, out landedFor);
                    input.OpenDropship = true;
                    _incomingTimeLeft = timeLeft;
                }
                var d = PorterStart.Decide(input);
                if (d.ClearGaveUp) _goo.PorterClearGaveUp();
                switch (d.Step)
                {
                    case PorterStartStep.Blocked:
                        if (_pile.Count == 0 && TryTrapOnlyRun(d.Reason)) break;
                        if (_pile.Count == 0)
                        {
                            if (_noted > 0) DiagLine($"noted {_noted} item(s), pile empty: {string.Join(", ", _leftOut)}.", "pile empty:" + _noted + ":" + string.Join(",", _leftOut));
                        }
                        else
                        {
                            string reason = d.Reason;
                            if (reason.StartsWith("a monster")) { _goo.PorterThreat(out var who); reason = $"{who} {monster:0.0} m away, turn-back distance {turnBack:0.0} m"; }
                            Diag(string.IsNullOrEmpty(reason) ? "unknown" : reason);
                        }
                        return false;
                    case PorterStartStep.Launch:
                        var why = _goo.PorterLaunchOut(round);
                        if (why == null) Log("leaves the ship by launch for a run.");
                        else Diag(why);
                        return false;
                    case PorterStartStep.Begin:
                        if (_backoffLanding == SlimeLaunch.LandingId
                            && RunBackoff.Blocks(Time.time, _backoffUntil, _pile.Select(p => p.GetInstanceID()), _backoffKeys))
                        {
                            DiagLine($"cannot start a run ({_pile.Count} item(s) in the pile): {RunBackoff.BlockedReason(_backoffUntil - Time.time, _emptyStreak)}.", "backoff:" + _emptyStreak);
                            return false;
                        }
                        Begin();
                        break;
                    case PorterStartStep.OpenDropship:
                        if (ship == null || !DropshipOpenPatch.Claim.TryAssign(_goo.GetInstanceID())) return false;
                        BeginDropship(ship, landedFor, _incomingTimeLeft);
                        break;
                    default:
                        return false;
                }
            }
            float now = Time.time;
            _lastTickTime = now;
            _clock.Tick(now, _goo.JobFleeActive || _phase == Phase.Spitting || (_phase == Phase.ToTrap && _waiting)); // a hold, a flee, a hop or a detour does not count
            _samples.Add((now, _goo.transform.position));
            while (_samples.Count > 1 && now - _samples[0].t > 12f) _samples.RemoveAt(0);
            if (ShipRecall.Active || !open)
            {
                End(!open ? "the ship door is shut or the ship leaves" : "recall");
                return false;
            }
            if (PorterRules.TimedOut(_clock.Active, _limit, CloserLast12s()))
            {
                if (_phase == Phase.ToDropship) { FailDropship("run timed out"); return false; }
                TimeOut();
                return false;
            }
            if (_phase == Phase.Spitting) { TickSpit(); return _phase != Phase.Idle; }
            if (_phase == Phase.ToDropship && DropshipOpenPatch.Claim.FleeTick(_goo.GetInstanceID(), _goo.JobFleeActive, now)) { FailDropship("fled for more than 20 s"); return false; }
            if (_phase == Phase.ToDropship && TryOpenNow(round)) return _phase != Phase.Idle;
            if (_goo.Hopping) return true;
            if (_goo.TripGaveUp && !(_phase == Phase.ToTrap && _waiting))
            {
                if (_phase == Phase.ToDropship) { FailDropship("gave up the trip"); return false; }
                if (_carried.Count == 0 && !_pushing && _phase != Phase.ToCart) { End("gave up"); return false; }
                if (_phase == Phase.ToPile) Leave();
                if (_phase == Phase.Idle) return false;
            }
            else if (monsterNear)
            {
                if (!aboard)
                {
                    float d = _goo.PorterThreat(out var who);
                    Log(PorterRules.HoldLine(who, d, turnBack, CarriedCount));
                    _goo.BeginTripHold(GoalPoint);
                    return true;
                }
                if (_phase == Phase.ToDropship) { FailDropship("a monster is near"); return false; }
                if ((_phase == Phase.ToPile || _phase == Phase.ToTrap) && CarriedCount == 0) { End("a monster is near"); return false; }
            }
            if (_freePending) FreeTurretItems(round);
            ScanTraps(false);
            switch (_phase)
            {
                case Phase.ToDropship: TickDropship(round, company); break;
                case Phase.ToTrap: TickTrap(round); break;
                case Phase.ToPile: TickPile(round); break;
                case Phase.ToCart: TickCart(round); break;
                case Phase.ToShip: TickShip(round); break;
            }
            return _phase != Phase.Idle;
        }

        private static string DiagKey(string reason) => SlimeLaunch.LandingId + ":" + reason;

        /// <summary>One line per reason per landing, so a stuck start shows in the log without a flood.</summary>
        private void DiagLine(string line, string key)
        {
            if (_diagLanding != SlimeLaunch.LandingId) { _diag.Clear(); _diagLanding = SlimeLaunch.LandingId; }
            if (!_diag.Add(DiagKey(key))) return;
            Log(line);
        }

        private void Diag(string reason)
        {
            if (_diagLanding != SlimeLaunch.LandingId) { _diag.Clear(); _diagLanding = SlimeLaunch.LandingId; }
            if (!_diag.Add(DiagKey(reason))) return;
            Log($"cannot start a run ({_pile.Count} item(s) in the pile): {reason}.");
        }

        /// <summary>How many metres closer to its goal the slime got in the last 12 s. A run does not time out while this is 2 m or more.</summary>
        private float CloserLast12s()
        {
            if (_samples.Count == 0 || !GoalPoint.HasValue) return 0f;
            return Flat(_samples[0].p, GoalPoint.Value) - Flat(_goo.transform.position, GoalPoint.Value);
        }

        /// <summary>Host only. The route bends round a monster: the run may take as long as the extra walk needs.</summary>
        public void AddDetour(float extraMeters)
        {
            if (_phase != Phase.Idle && extraMeters > 0f) _limit = Math.Min(_limit + extraMeters * PorterRules.TimeoutPerMeter, PorterRules.TimeoutMax * 2f);
        }

        private void TimeOut()
        {
            var here = _goo.transform.position;
            if (_phase == Phase.ToShip && _carried.Count > 0 && !_pushing && CargoDoor.TryGet(_goo, StartOfRound.Instance, out var nearDoor)
                && Flat(here, nearDoor.Threshold) <= PorterStuck.SpitReachMeters)
            {
                // Out of time with cargo near the ship: the cargo still goes in. It never goes back on the pile.
                if (_goo.IsTooBig) { Log(PorterStuck.SpitHereLine(Flat(here, nearDoor.Threshold))); BeginSpit(true); }
                else LastResort();
                return;
            }
            var goal = GoalPoint ?? here;
            var path = new UnityEngine.AI.NavMeshPath();
            bool complete = UnityEngine.AI.NavMesh.CalculatePath(here, goal, UnityEngine.AI.NavMesh.AllAreas, path) && path.status == UnityEngine.AI.NavMeshPathStatus.PathComplete;
            float moved = _samples.Count > 0 ? Flat(here, _samples[0].p) : 0f;
            _goo.HopRefusalNow(out string refusal, out string refusalObj);
            string blocker = PorterRules.TimeoutBlocker(complete, moved, _goo.Hopping, refusal, refusalObj);
            string phase = _phase == Phase.ToDropship ? "to the dropship" : _phase == Phase.ToTrap ? "to a trap" : _phase == Phase.ToPile ? "to the pile" : _phase == Phase.ToCart ? "to the cart" : "to the ship";
            string line = PorterRules.TimeoutLine(_clock.Active, _limit, _routeMeters, here.x, here.z, phase, goal.x, goal.z, Flat(here, goal), blocker);
            var held = new List<GrabbableObject>(_carried);
            End("run timed out", line);
            foreach (var g in held) if (g != null) Requeue(g, StartOfRound.Instance);
        }

        private void Begin()
        {
            _phase = Phase.ToPile;
            _scaredShown = false;
            _hunt = null;
            _huntTurret = null;
            Stuck.Reset();
            _clock.Reset();
            _samples.Clear();
            _cart = null;
            if (!Forager && ShoppingCart.Usable)
            {
                float reach = GoodForBusinessPlugin.ModConfig.PorterPickupMeters.Value;
                foreach (var c in ShoppingCart.FindCarts())
                {
                    if (c == null || c.isHeld || c.isHeldByEnemy || InShipNow(c) || Claimed.HolderOf(c) != 0) continue;
                    if (Flat(c.transform.position, _pile[0].transform.position) > reach) continue;
                    if (ShoppingCart.Room(c, _pile[0]) <= 0) continue;
                    _cart = c;
                    Claimed.Force(Me, c);
                    break;
                }
            }
            // Claim only what one Porter can carry, so a second Porter takes the rest of the pile.
            int take = _cart != null ? PorterRules.MaxCarry : Limit();
            if (_pile.Count > take)
            {
                foreach (var cut in _pile.GetRange(take, _pile.Count - take))
                    if (DropshipOpenPatch.Delivered.Contains(cut) && cut != null)
                        ModLog.Debug(PorterRules.PileLine(cut.itemProperties != null ? cut.itemProperties.itemName : cut.name, "waits: carry limit " + take));
                _pile.RemoveRange(take, _pile.Count - take);
            }
            ClaimPile();
            Live[Me] = this;
            _runKeys.Clear();
            foreach (var g in _pile) _runKeys.Add(g.GetInstanceID());
            var here = _goo.transform.position;
            _routeMeters = Flat(here, _pile[0].transform.position) + Flat(_pile[0].transform.position, _goo.PorterHome(StartOfRound.Instance));
            _limit = PorterRules.RunTimeoutSeconds(_routeMeters);
            if (!_tallied) JobCourage.Tally.Start(Label);
            _tallied = true;
            Log($"starts a run, {_pile.Count} item(s) in the pile{(_cart != null ? ", with a cart" : "")}, time limit {_limit:0} s.");
            StartHunt();
        }

        /// <summary>An idle too-big Porter with an empty pile starts a run for a delivered trap alone.</summary>
        private bool TryTrapOnlyRun(string blockReason)
        {
            if (Forager || !_goo.IsTooBig || !RandomDelivery.Loaded || !blockReason.StartsWith("no item in the pile")) return false;
            _waitNearNow = false;
            bool go = ScanTraps(true);
            if (!go && !_waitNearNow) return false;
            _phase = Phase.ToPile;
            Stuck.Reset();
            _clock.Reset();
            _samples.Clear();
            _cart = null;
            Live[Me] = this;
            _runKeys.Clear();
            _routeMeters = 0f;
            _limit = PorterRules.RunTimeoutSeconds(PorterTrapHunt.ReachMeters * 2f);
            StartHunt();
            if (_hunt == null)
            {
                Live.Remove(Me);
                _phase = Phase.Idle;
                return false;
            }
            if (!_tallied) JobCourage.Tally.Start(Label);
            _tallied = true;
            Log($"starts a run for a delivered trap, time limit {_limit:0} s.");
            if (_waiting) Log(_huntTurret != null ? "stays near the turret while it deploys." : "stays outside the landmine's blast range while it deploys.");
            return true;
        }

        /// <summary>A too-big Porter goes to a delivered trap near the pile before the items: turrets first, then landmines.</summary>
        private void StartHunt()
        {
            _hunt = null;
            _huntTurret = null;
            _waiting = false;
            _finishNow = false;
            _waitSpot = null;
            if (!_goo.IsTooBig || !RandomDelivery.Loaded) return;
            ScanTraps(true);
            var traps = DeliveredTraps();
            var here = _goo.transform.position;
            var facts = new List<TrapFacts>();
            var turrets = new List<Turret?>();
            foreach (var t in traps)
            {
                var tu = t != null ? t.GetComponentInChildren<Turret>() : null;
                bool bad = t == null || !t.IsSpawned || (tu != null && !DangerScan.IsTrapPresent(tu));
                float pile = float.MaxValue;
                if (!bad)
                {
                    var tp = t!.transform.position;
                    foreach (var g in _pile) if (g != null) pile = Math.Min(pile, Flat(g.transform.position, tp));
                    foreach (var kv in TurretDeferred) if (kv.Key != null) pile = Math.Min(pile, Flat(kv.Key.transform.position, tp));
                    // A pile or fire zone is not needed: a delivered item or the slime in reach is enough.
                    foreach (var g in DropshipOpenPatch.Delivered) if (g != null) pile = Math.Min(pile, Flat(g.transform.position, tp));
                    pile = Math.Min(pile, Flat(here, tp));
                }
                facts.Add(new TrapFacts
                {
                    IsTurret = tu != null,
                    PileMeters = pile,
                    SlimeMeters = bad ? float.MaxValue : Flat(here, t!.transform.position),
                    GivenUp = !bad && (GaveUp(t!) || Live.Values.Any(run => run != this && run.IsLiveRun && run._hunt == t)),
                    Gone = bad,
                    Spent = !bad && DeliveredMines.IsSpent(t),
                    Settling = !bad && !Watch.Settled(TrapId(t!), Time.time),
                    Held = !bad && tu != null && TurretAuraHold.IsHeld(tu),
                    ApproachClear = bad || tu == null || ApproachClearOf(tu),
                });
                turrets.Add(tu);
            }
            int i = PorterTrapHunt.Pick(facts, PorterTrapHunt.ReachMeters, includeWaiting: true);
            if (i < 0) return;
            _hunt = traps[i];
            _huntTurret = turrets[i];
            _phase = Phase.ToTrap;
            if (_huntTurret != null)
            {
                RetryTurret();
                return;
            }
            if (facts[i].Settling)
            {
                // A landmine that is still coming out of the dropship: wait outside its blast range, then eat it first.
                RetryTurret();
                Log(MineKeepClear.WaitLine(facts[i].SlimeMeters));
                return;
            }
            _approach.Start(Time.time, facts[i].SlimeMeters);
            Log(PorterTrapHunt.GoLine(_hunt.name, facts[i].SlimeMeters));
        }

        /// <summary>The straight leg from the slime to this turret's eat reach lies outside the sweep of every other live turret.</summary>
        private bool ApproachClearOf(Turret tu)
        {
            var zones = DangerScan.TurretZones();
            var here = new System.ValueTuple<float, float>(_goo.transform.position.x, _goo.transform.position.z);
            var others = new List<DangerZone>();
            foreach (var z in zones) if (!DangerScan.IsZoneOf(z, tu)) others.Add(z);
            if (others.Count == 0) return true;
            var at = tu.transform.position;
            float reach = EquipmentDrop.BodyRadius(_goo) + PorterRules.LoadMeters;
            var d = (x: here.Item1 - at.x, z: here.Item2 - at.z);
            float len = Mathf.Sqrt(d.x * d.x + d.z * d.z);
            var end = len <= reach ? (here.Item1, here.Item2) : (at.x + d.x * reach / len, at.z + d.z * reach / len);
            return TurretCone.SamplesInside((here.Item1, here.Item2), end, others, EquipmentDrop.BodyRadius(_goo)) == 0;
        }

        private static int TrapId(NetworkObject t) => unchecked((int)t.NetworkObjectId);

        /// <summary>
        /// Looks for delivered traps all run long, once a second. Logs each trap once when first seen, logs why a too-big Porter
        /// does not go for a trap in reach, and starts a hunt when a trap has settled on the ground.
        /// </summary>
        private bool ScanTraps(bool force)
        {
            if (Forager || !RandomDelivery.Loaded) return false;
            if (!force && Time.time < _nextWatch) return false;
            _nextWatch = Time.time + 1f;
            if (_trapWatchLanding != SlimeLaunch.LandingId) { Watch.Reset(); Decisions.Reset(); GiveUps.Reset(); _trapWatchLanding = SlimeLaunch.LandingId; }
            _traps = RandomDelivery.Traps(DropshipOpenPatch.Delivered);
            var all = DeliveredTrapsListed();
            var round = StartOfRound.Instance;
            var here = _goo.transform.position;
            _watchObjs.Clear();
            var sights = new List<TrapSighting>();
            foreach (var (t, isListed) in all)
            {
                var p = t.transform.position;
                float? pile = null;
                foreach (var g in _pile) if (g != null) pile = MinOf(pile, Flat(g.transform.position, p));
                foreach (var kv in TurretDeferred) if (kv.Key != null) pile = MinOf(pile, Flat(kv.Key.transform.position, p));
                bool grounded = round != null && Physics.Raycast(p + Vector3.up * 0.5f, Vector3.down, 2f, round.collidersAndRoomMaskAndDefault, QueryTriggerInteraction.Ignore);
                int id = TrapId(t);
                _watchObjs[id] = t;
                sights.Add(new TrapSighting
                {
                    Id = id, IsTurret = t.GetComponentInChildren<Turret>() != null, Spent = DeliveredMines.IsSpent(t), Listed = isListed, Spawned = t.IsSpawned, Grounded = grounded,
                    X = p.x, Y = p.y, Z = p.z, PileMeters = pile, SlimeMeters = Flat(here, p),
                });
            }
            var fresh = Watch.Update(Time.time, sights);
            var freshIds = new HashSet<int>();
            if (DebugOn)
                foreach (var s in fresh)
                {
                    freshIds.Add(s.Id);
                    Log(TrapWatch.SeenLine(s.IsTurret ? "turret" : "landmine", s.PileMeters, s.SlimeMeters, _goo.IsTooBig ? "too-big Porter" : "grown Porter"));
                    if (!_goo.IsTooBig && s.IsTurret && _watchObjs.TryGetValue(s.Id, out var seenNo))
                    {
                        var seenTu = seenNo.GetComponentInChildren<Turret>();
                        Log(TrapWatch.GrownDecisionLine(seenTu != null && TurretAuraHold.IsHeld(seenTu), seenTu != null && DangerScan.IsActive(seenTu), DangerZones.TurretRange + EquipmentDrop.BodyRadius(_goo) + GrownTrapGate.MarginMeters));
                    }
                }
            if (!_goo.IsTooBig) return false;
            bool busy = _carried.Count > 0 || _phase == Phase.ToShip || _phase == Phase.ToCart;
            bool goNow = false;
            foreach (var s in sights)
            {
                _watchObjs.TryGetValue(s.Id, out var no);
                var tu = no != null ? no.GetComponentInChildren<Turret>() : null;
                bool mine = _hunt != null && no == _hunt;
                float near = s.PileMeters.HasValue ? Math.Min(s.PileMeters.Value, s.SlimeMeters) : s.SlimeMeters;
                foreach (var g in DropshipOpenPatch.Delivered) if (g != null && no != null) near = Math.Min(near, Flat(g.transform.position, no.transform.position));
                bool held = tu != null && TurretAuraHold.IsHeld(tu);
                var input = new TrapDecisionInput
                {
                    TooBig = true, Forager = Forager, IsTurret = tu != null, Spent = s.Spent, Listed = s.Listed, Spawned = s.Spawned,
                    GivenUp = no != null && GaveUp(no),
                    ClaimedByOther = !mine && no != null && Live.Values.Any(run => run != this && run.IsLiveRun && run._hunt == no),
                    BusyCarrying = busy, Held = held, Active = tu != null && DangerScan.IsActive(tu),
                    Settled = Watch.Settled(s.Id, Time.time),
                    NearMeters = near, Reach = PorterTrapHunt.ReachMeters,
                };
                var why = mine ? null : PorterTrapDecision.Decide(input);
                if (!mine && near > 3f * PorterTrapHunt.ReachMeters && why != null && !freshIds.Contains(s.Id)) continue; // far traps stay quiet after the first line
                string kind = s.IsTurret ? "turret" : "landmine";
                string? line = Decisions.Note(Me, s.Id, kind, why, s.SlimeMeters, held);
                if (line != null && DebugOn) Log(line);
                if (why == null && !mine && _hunt == null && s.Listed) goNow = true;
                else if (!mine && _hunt == null && PorterTrapDecision.WaitsNear(input)) _waitNearNow = true;
            }
            if (goNow && !force && _phase == Phase.ToPile) StartHunt();
            return goNow;
        }

        /// <summary>The listed delivered traps plus the turrets and landmines the scan finds near a delivered item. Each trap once.</summary>
        private List<(NetworkObject no, bool listed)> DeliveredTrapsListed()
        {
            var all = new List<(NetworkObject no, bool listed)>();
            if (!RandomDelivery.Loaded) return all;
            var ids = new HashSet<int>();
            foreach (var t in RandomDelivery.Traps(DropshipOpenPatch.Delivered)) if (t != null && ids.Add(TrapId(t))) all.Add((t, true));
            if (DropshipOpenPatch.Delivered.Count > 0)
            {
                float r2 = PorterRules.TrapFallbackMeters * PorterRules.TrapFallbackMeters;
                foreach (var tu in ItemSnapshot.Turrets)
                    if (tu != null && tu.NetworkObject != null && NearDelivered(tu.transform.position, r2) && ids.Add(TrapId(tu.NetworkObject))) all.Add((tu.NetworkObject, false));
                foreach (var m in ItemSnapshot.Mines)
                    if (m != null && m.NetworkObject != null && NearDelivered(m.transform.position, r2) && ids.Add(TrapId(m.NetworkObject))) all.Add((m.NetworkObject, false));
            }
            return all;
        }

        /// <summary>Every delivered trap this Porter should treat as one set: listed or found near the delivery.</summary>
        private List<NetworkObject> DeliveredTraps()
        {
            var r = new List<NetworkObject>();
            foreach (var (no, _) in DeliveredTrapsListed()) r.Add(no);
            return r;
        }

        private static float MinOf(float? a, float b) => a.HasValue ? Math.Min(a.Value, b) : b;

        private static bool NearDelivered(Vector3 p, float r2)
        {
            foreach (var i in DropshipOpenPatch.Delivered)
                if (i != null && (i.transform.position - p).sqrMagnitude <= r2) return true;
            return false;
        }

        private void NextAfterTrap()
        {
            _hunt = null;
            _huntTurret = null;
            _phase = Phase.ToPile;
            StartHunt();
        }

        private void TickTrap(StartOfRound round)
        {
            if (_hunt == null || !_hunt.IsSpawned) { CheckHold(); NextAfterTrap(); return; }
            if (_huntTurret != null && !DangerScan.IsTrapPresent(_huntTurret))
            {
                CheckHold();
                _freePending = true;
                NextAfterTrap();
                return;
            }
            var here = _goo.transform.position;
            var pos = _hunt.transform.position;
            float d = Flat(here, pos);
            if (_huntTurret != null)
            {
                bool settled = Watch.Settled(TrapId(_hunt), Time.time);
                if (!settled && !_waiting) RetryTurret();
                if (_waiting)
                {
                    // No clock here: the Porter waits for as long as the turret is active.
                    NoteHold(_huntTurret);
                    CheckHold();
                    bool ready = _goo.ReadyForTurret(round, _huntTurret, settled, ref _waitSpot, ref _nextSpot, out string side);
                    if (PorterTurretWait.WaitStep(settled, ready, true) != TurretWaitStep.Approach)
                    {
                        if (!ready && _waitSpot.HasValue) SetGoal(_waitSpot.Value, false);
                        return;
                    }
                    _waiting = false;
                    _approach.Start(Time.time, d);
                    Log($"stops waiting: the turret is out of the dropship. Approaches {side}, {d:0.0} m away.");
                }
            }
            if (_huntTurret == null)
            {
                if (DeliveredMines.IsSpent(_hunt))
                {
                    Log(MineKeepClear.SpentLine(_hunt.name));
                    NextAfterTrap();
                    return;
                }
                bool settled = Watch.Settled(TrapId(_hunt), Time.time);
                if (!settled && !_waiting) RetryTurret();
                if (_waiting)
                {
                    if (!settled)
                    {
                        var disk = new MineDisk(pos.x, pos.z, EquipmentDrop.BodyRadius(_goo));
                        if (disk.Inside(here.x, here.z) || d > disk.Range + 3f)
                        {
                            var (wx, wz) = MineKeepClear.WaitSpot(pos.x, pos.z, here.x, here.z, disk.Range);
                            var spot = new Vector3(wx, here.y, wz);
                            if (UnityEngine.AI.NavMesh.SamplePosition(spot, out var nav, 6f, UnityEngine.AI.NavMesh.AllAreas)) spot = nav.position;
                            SetGoal(spot, false);
                        }
                        else SetGoal(here, false);
                        return;
                    }
                    _waiting = false;
                    _approach.Start(Time.time, d);
                    Log($"stops waiting: the landmine is out of the dropship. Eats it first, {d:0.0} m away.");
                }
            }
            _approach.Tick(Time.time, d, _goo.Hopping || _goo.JobFleeActive);
            if (d <= PorterRules.LoadMeters + EquipmentDrop.BodyRadius(_goo))
            {
                EatTrap(_hunt);
                _freePending = true; // the trap is gone by the next tick: items it held back go free
                NextAfterTrap();
                return;
            }
            if (_approach.Stalled(Time.time))
            {
                GiveUps.Note(TrapId(_hunt), Time.time, _huntTurret != null && TurretAuraHold.IsHeld(_huntTurret));
                string name = _huntTurret != null ? $"Turret #{TurretAuraDriver.IdOf(_huntTurret)}" : _hunt.name;
                Log(PorterTrapHunt.GiveUpLine(name, d));
                Log(GiveUpDiagnosis(here, d));
                NextAfterTrap();
                return;
            }
            SetGoal(pos, false);
        }

        internal void LogWait(string side, float meters) => Log($"waits {side}, {meters:0.0} m away.");

        private void RetryTurret()
        {
            _waiting = true;
            _finishNow = false;
            _waitSpot = null;
            _nextSpot = 0f;
        }

        /// <summary>One line that says why the approach stalled: moved metres, path, hop, escape and the nearest other slime.</summary>
        private string GiveUpDiagnosis(Vector3 here, float d)
        {
            float moved = _samples.Count > 0 ? Flat(here, _samples[0].p) : 0f;
            string path = "unknown";
            try { path = _goo.agent != null ? _goo.agent.pathStatus.ToString() : "no agent"; } catch (Exception) { }
            string other = "none";
            float best = float.MaxValue;
            foreach (var o in GooSpawner.Live)
            {
                if (o == null || o == _goo || o.Kind == _goo.Kind) continue;
                float m = Flat(here, o.transform.position);
                if (m < best) { best = m; other = o.Kind + " " + m.ToString("0.0", System.Globalization.CultureInfo.InvariantCulture) + " m"; }
            }
            return $"gave up because: {d:0.0} m left, moved {moved:0.0} m in the last 12 s, path {path}, hopping {_goo.Hopping}, escape {_goo.JobFleeActive}, nearest other slime {other}.";
        }

        internal bool ShotAtTurret(float escapeMeters)
        {
            if (_huntTurret == null || _hunt == null || !_hunt.IsSpawned) return false;
            var pos = _hunt.transform.position;
            float eat = Mathf.Max(0f, Flat(_goo.transform.position, pos) - PorterRules.LoadMeters - EquipmentDrop.BodyRadius(_goo));
            _finishNow = PorterTurretWait.Finish(Watch.Settled(TrapId(_hunt), Time.time), !_waiting, eat, escapeMeters);
            Log($"turret shot: {eat:0.0} m to eat, {escapeMeters:0.0} m to escape. "
                + (_finishNow ? "Finishes the approach." : "Moves off and waits to retry."));
            if (_finishNow) SetGoal(pos, false);
            else RetryTurret();
            return _finishNow;
        }

        /// <summary>Items left out for turret fire go free at once when no active turret covers them now.</summary>
        private void FreeTurretItems(StartOfRound round)
        {
            _freePending = false;
            DangerScan.Reset();
            var free = new List<GrabbableObject>();
            _gatesAt = -1f;
            var slimeAt = _goo.transform.position;
            foreach (var kv in TurretDeferred)
                if (!kv.Key || (!DangerScan.ActiveTurretCovers(kv.Key.transform.position)
                    && !LiveTurretNear(kv.Key.transform.position)
                    && !GrownLegBlocked(slimeAt, kv.Key.transform.position, out _, out _)
                    && !MineHolds(kv.Key.transform.position))) free.Add(kv.Key);
            foreach (var k in free) TurretDeferred.Remove(k);
            if (free.Count > 0) Log(PorterTrapHunt.FreedLine(free.Count));
            if (_phase == Phase.ToPile)
            {
                _nextRefill = 0f;
                Refill(round);
            }
        }

        private void EatTrap(NetworkObject t)
        {
            if (DeliveredMines.IsSpent(t))
            {
                // A mine that already went off is not a trap any more. Leave it: nothing is eaten.
                Log(MineKeepClear.SpentLine(t.name));
                _traps.Remove(t);
                return;
            }
            var turret = t.GetComponentInChildren<Turret>();
            var name = turret != null ? $"Turret #{TurretAuraDriver.IdOf(turret)}" : t.name;
            if (turret != null) TurretRiskSlots.RaiseTurretEaten(TurretAuraDriver.IdOf(turret));
            t.Despawn(true);
            _traps.Remove(t);
            _goo.PorterBangClientRpc();
            _goo.Sync?.SetEmotion(SlimeEmotion.Hurt, 1.5f);
            Log($"ate a trap ({name}) safely. No item came with it, so nothing was spat out.");
        }

        private bool _leapTried, _leapPending;
        private float _incomingTimeLeft;
        private DropshipPlan _plan;
        private float _walkEta;
        private Vector3 _lever;

        private void BeginDropship(ItemDropship ship, float landedFor, float timeLeft)
        {
            _leapTried = false;
            _leapPending = false;
            _phase = Phase.ToDropship;
            Live[Me] = this;
            _runKeys.Clear();
            _clock.Reset();
            _samples.Clear();
            _pile.Clear();
            _cart = null;
            _pathMisses = 0;
            _nextPathCheck = Time.time + 3f;
            _routeMeters = 0f;
            _limit = PorterRules.RunTimeoutSeconds(Flat(_goo.transform.position, DropshipPoint()) * 2f);
            JobCourage.Tally.Start("Porter");
            _tallied = true;
            _plan = EstimateDropship(ship, timeLeft);
            bool backup = DropshipOpenPatch.Claim.Backup == _goo.GetInstanceID();
            Log(DropshipDispatch.PlanLine($"{_goo.GetInstanceID()} ({(_goo.IsTooBig ? "too big" : "grown")})", _plan, timeLeft) + (backup ? ", backup: " + DropshipOpenPatch.Claim.BackupReason : "")
                + (landedFor > 0f ? " (landed " + landedFor.ToString("0.0") + " s ago)" : ""));
            if (!backup && DropshipDispatch.NeedBackup(_plan.Eta, timeLeft, 0f, false, false)) DropshipOpenPatch.Claim.RequestBackup("the first Porter is late (ETA " + _plan.Eta.ToString("0.0") + " s, " + timeLeft.ToString("0.0") + " s left)");
        }

        /// <summary>Host only. The dropship is announced: pick the Porter with the best ETA, and wake every Porter now.</summary>
        internal static void DispatchDropship(ItemDropship ship)
        {
            var cfg = GoodForBusinessPlugin.ModConfig;
            var round = StartOfRound.Instance;
            if (round == null || !cfg.GiantsOpenDropship.Value) return;
            var ids = new List<int>();
            var offers = new List<(float eta, bool tooBig)>();
            foreach (var goo in GooSpawner.Live.ToArray())
            {
                if (goo == null || !goo.IsSpawned || goo.Kind != SlimeType.Porter) continue;
                var run = goo.Porter;
                if (run == null || run._phase != Phase.Idle) continue;
                run._nextScan = Time.time;
                bool aboard = !goo.IsTooBig && goo.AboardNow(round);
                if (aboard && !goo.PorterLaunchOn) continue;
                ids.Add(goo.GetInstanceID());
                offers.Add((run.EstimateDropship(ship, DropshipOpenPatch.StaySeconds).Eta, goo.IsTooBig));
            }
            var best = DropshipDispatch.PickBest(offers);
            if (best.HasValue) DropshipOpenPatch.Claim.Prefer(ids[best.Value], Time.time + 4f);
        }

        /// <summary>How this Porter would get to the dropship, and how long it takes. The walk is measured on the nav mesh.</summary>
        private DropshipPlan EstimateDropship(ItemDropship ship, float timeLeft)
        {
            var here = _goo.transform.position;
            var round = StartOfRound.Instance;
            bool aboard = !_goo.IsTooBig && round != null && _goo.AboardNow(round);
            float flat = Flat(here, ship.transform.position);
            float speed = DropshipDispatch.DefaultSpeed;
            if (_samples.Count > 1)
            {
                float dt = _samples[_samples.Count - 1].t - _samples[0].t;
                if (dt > 3f) speed = Math.Max(speed, Flat(_samples[0].p, _samples[_samples.Count - 1].p) / dt);
            }
            float? walk = null;
            var spot = ship.transform.position;
            if (UnityEngine.AI.NavMesh.SamplePosition(new Vector3(spot.x, here.y, spot.z), out var hit, 12f, UnityEngine.AI.NavMesh.AllAreas)) spot = hit.position;
            var path = new UnityEngine.AI.NavMeshPath();
            if (!aboard && UnityEngine.AI.NavMesh.CalculatePath(here, spot, UnityEngine.AI.NavMesh.AllAreas, path) && path.status == UnityEngine.AI.NavMeshPathStatus.PathComplete)
            {
                float len = 0f;
                for (int i = 1; i < path.corners.Length; i++) len += Vector3.Distance(path.corners[i - 1], path.corners[i]);
                walk = DropshipDispatch.WalkSeconds(len, speed);
            }
            float fly = DropshipLeap.Duration(flat) + 1.5f;
            var e = new DropshipEta
            {
                Walk = walk,
                Leap = aboard && !GoodForBusinessPlugin.ModConfig.SuperJumpEnabled.Value ? (float?)null : fly,
                Launch = aboard ? 6f + DropshipDispatch.WalkSeconds(flat, speed) : fly,
                TimeLeft = timeLeft,
                TooBig = _goo.IsTooBig,
                LeapOn = _goo.IsTooBig ? GoodForBusinessPlugin.ModConfig.GiantPorterLeap.Value : GoodForBusinessPlugin.ModConfig.SuperJumpEnabled.Value,
            };
            _walkEta = walk ?? float.PositiveInfinity;
            return DropshipDispatch.Choose(e);
        }

        private static Vector3 DropshipPoint()
        {
            var d = UnityEngine.Object.FindObjectOfType<ItemDropship>();
            return d != null ? d.transform.position : Vector3.zero;
        }

        private void FailDropship(string reason)
        {
            if (DropshipOpenPatch.Claim.Owner == _goo.GetInstanceID()) DropshipOpenPatch.Claim.RequestBackup("the first Porter failed: " + reason);
            DropshipOpenPatch.Claim.Release(_goo.GetInstanceID(), true);
            Log(DropshipOpen.CannotLine(reason));
            End("dropship: " + reason);
        }

        private void TickDropship(StartOfRound round, bool company)
        {
            int id = _goo.GetInstanceID();
            var here = _goo.transform.position;
            if (!DropshipOpenPatch.TryGetLanded(out var ship, out float landedFor))
            {
                if (DropshipOpenPatch.TryGetIncoming(out var coming, out bool landed, out _) && !landed)
                {
                    // The dropship is still coming down: wait beside the landing place.
                    var wait = coming.transform.position;
                    if (UnityEngine.AI.NavMesh.SamplePosition(new Vector3(wait.x, here.y, wait.z), out var h, 12f, UnityEngine.AI.NavMesh.AllAreas)) wait = h.position;
                    if (Flat(here, wait) > 7f) SetGoal(wait, false);
                    return;
                }
                // A player opened it, or it left.
                DropshipOpenPatch.Claim.Release(id, false);
                BuildPile(company);
                if (_pile.Count > 0) Begin();
                else if (!TryTrapOnlyRun("no item in the pile")) End("the dropship was opened by a player or left");
                return;
            }
            float timeLeft = Math.Max(0f, DropshipOpenPatch.StaySeconds - landedFor);
            _lever = BusinessGooAI.DropshipLever(ship);
            if (_leapPending && !_goo.Hopping)
            {
                _leapPending = false;
                Log(DropshipLeap.LandLine(Flat(here, _lever), DropshipGap(ship, out _, out _, out _)));
            }
            if (_leapPending) return;
            var spot = ship.transform.position;
            if (UnityEngine.AI.NavMesh.SamplePosition(spot, out var hit, 8f, UnityEngine.AI.NavMesh.AllAreas)) spot = hit.position;
            float reach = DropshipOpen.ReachMeters(EquipmentDrop.BodyRadius(_goo));
            if (TryOpenNow(round)) return;
            if (DropshipOpen.InReach(DropshipGap(ship, out _, out _, out _))) return; // in reach: it waits for the open delay
            if (DropshipOpenPatch.Claim.Owner == id)
            {
                float stuck = StuckSeconds();
                if (DropshipDispatch.NeedBackup(null, timeLeft, stuck, false, false)) DropshipOpenPatch.Claim.RequestBackup("the first Porter is stuck for " + stuck.ToString("0.0") + " s");
            }
            bool walkLate = Time.time >= _nextPathCheck - 3f && _walkEta + DropshipDispatch.Margin > timeLeft;
            bool wantFly = _plan.Way != DropshipWay.Walk || walkLate;
            bool allowed = _goo.IsTooBig ? GoodForBusinessPlugin.ModConfig.GiantPorterLeap.Value : true;
            if (!_leapTried && wantFly && allowed)
            {
                _leapTried = true;
                if (_goo.TryDropshipLeap(round, ship, _lever, reach, out float lm, out float ls, out string why))
                {
                    Log(DropshipLeap.LeapLine(lm, ls));
                    _leapPending = true;
                    return;
                }
                Log(DropshipLeap.NoLeapLine(why));
            }
            SetGoal(spot, false);
            if (Time.time >= _nextPathCheck)
            {
                _nextPathCheck = Time.time + 3f;
                var path = new UnityEngine.AI.NavMeshPath();
                bool ok = UnityEngine.AI.NavMesh.CalculatePath(here, spot, UnityEngine.AI.NavMesh.AllAreas, path) && path.status == UnityEngine.AI.NavMeshPathStatus.PathComplete;
                _pathMisses = ok ? 0 : _pathMisses + 1;
                if (ok)
                {
                    float len = 0f;
                    for (int i = 1; i < path.corners.Length; i++) len += Vector3.Distance(path.corners[i - 1], path.corners[i]);
                    _walkEta = DropshipDispatch.WalkSeconds(len, DropshipDispatch.DefaultSpeed);
                }
                if (_pathMisses >= 2) FailDropship("no nav path to it");
            }
        }

        /// <summary>Seconds this Porter has moved less than 2 m, over the last 4 s. 0 while it hops or leaps.</summary>
        private float StuckSeconds()
        {
            if (_goo.Hopping || _leapPending || _samples.Count < 2) return 0f;
            var last = _samples[_samples.Count - 1];
            for (int i = _samples.Count - 2; i >= 0; i--)
            {
                if (Flat(_samples[i].p, last.p) >= 2f) return 0f;
                if (last.t - _samples[i].t >= DropshipDispatch.StuckSeconds) return last.t - _samples[i].t;
            }
            return 0f;
        }

        /// <summary>Opens the dropship the moment the Porter is in reach, whether or not it hops or leaps. True when it tried to open.</summary>
        private bool TryOpenNow(StartOfRound round)
        {
            if (!DropshipOpenPatch.TryGetLanded(out var ship, out float landedFor)) return false;
            float timeLeft = Math.Max(0f, DropshipOpenPatch.StaySeconds - landedFor);
            float delay = DropshipDispatch.OpenDelay(GoodForBusinessPlugin.ModConfig.DropshipOpenDelaySeconds.Value, timeLeft, 0f);
            bool inReach = DropshipOpen.InReach(DropshipGap(ship, out _, out _, out _));
            if (!DropshipOpen.OpenNow(_phase == Phase.ToDropship, true, ship.shipDoorsOpened, landedFor >= delay, inReach)) return false;
            int id = _goo.GetInstanceID();
            bool midHop = _goo.Hopping || _leapPending;
            DropshipOpenPatch.OpenedByPorter = true;
            try { ship.TryOpeningShip(); }
            catch (Exception e) { DropshipOpenPatch.OpenedByPorter = false; FailDropship("the open call failed: " + e.Message); return true; }
            DropshipOpenPatch.OpenedByPorter = false;
            if (!ship.shipDoorsOpened) { FailDropship("the dropship did not open"); return true; }
            Log(DropshipOpen.OpenedLine() + " (" + _plan.Way.ToString().ToLowerInvariant() + ", " + landedFor.ToString("0.0") + " s after landing" + (midHop ? ", mid-hop" : "") + ")");
            DropshipOpenPatch.Claim.Release(id, false);
            bool company = round.currentLevel != null && round.currentLevel.sceneName == SlimeWander.CompanySceneName;
            BuildPile(company);
            if (_pile.Count > 0) Begin();
            else if (!TryTrapOnlyRun("no item in the pile")) End("opened the dropship, nothing to carry");
            return true;
        }

        /// <summary>Metres from the body surface to the nearest part of the dropship: its lever or its hull footprint.</summary>
        private float DropshipGap(ItemDropship ship, out float lever, out float hull, out float radius)
        {
            var here = _goo.transform.position;
            radius = Math.Max(EquipmentDrop.BodyRadius(_goo), _goo.JobRadius);
            lever = Flat(here, BusinessGooAI.DropshipLever(ship));
            var b = BusinessGooAI.DropshipHull(ship);
            hull = DropshipOpen.FootprintMeters(here.x, here.z, b.min.x, b.max.x, b.min.z, b.max.z);
            return DropshipOpen.SurfaceMeters(lever, hull, radius);
        }

        private readonly NearWatch _watch = new NearWatch();
        private int _watchLanding = -1;
        private float _lastTickTime = -1f;

        /// <summary>Host only, every AI interval, before any early return. Logs once per landing why an assigned Porter near the dropship has not opened it.</summary>
        public void WatchDropship(StartOfRound round)
        {
            if (_watchLanding != SlimeLaunch.LandingId) { _watchLanding = SlimeLaunch.LandingId; _watch.Reset(); }
            if (!DropshipOpenPatch.Claim.Holds(_goo.GetInstanceID()) || !DropshipOpenPatch.TryGetLanded(out var ship, out _)) { _watch.Reset(); return; }
            if (_phase == Phase.ToDropship && TryOpenNow(round)) return;
            float gap = DropshipGap(ship, out float lever, out float hull, out float radius);
            if (!_watch.Tick(Time.time, gap, false)) return;
            string blocker;
            if (_phase != Phase.ToDropship) blocker = "phase is " + _phase;
            else if (_goo.Hopping || _leapPending) blocker = "mid-hop or mid-leap";
            else if (_goo.JobFleeActive) blocker = "a flee";
            else if (Time.time - _lastTickTime > 1.5f) blocker = "the Porter tick did not run (a hold or another action took the interval)";
            else if (!DropshipOpen.InReach(gap)) blocker = "gap over reach";
            else blocker = "unknown";
            Log(DropshipOpen.StuckLine(gap, lever, hull, radius, blocker));
        }

        private float NearestPlayer(Vector3 p)
        {
            float best = float.MaxValue;
            var round = StartOfRound.Instance;
            if (round == null) return best;
            foreach (var pl in round.allPlayerScripts)
            {
                if (pl == null || !pl.isPlayerControlled || pl.isPlayerDead) continue;
                best = Math.Min(best, (pl.transform.position - p).magnitude);
            }
            return best;
        }

        /// <summary>Tracks an item a player dropped. True when it has lain still long enough and no player is near.</summary>
        private bool PlayerDropOk(GrabbableObject g)
        {
            float now = Time.time;
            if (g.isHeld || g.isPocketed || g.isHeldByEnemy) { SurfaceDrops.Remove(g); return false; }
            var pos = g.transform.position;
            if (!SurfaceDrops.TryGetValue(g, out var e) || (e.pos - pos).magnitude > DropMoveMeters)
            {
                SurfaceDrops[g] = (pos, now);
                e = (pos, now);
            }
            var cfg = GoodForBusinessPlugin.ModConfig;
            return PorterRules.PlayerDropReady(now - e.since, cfg.PlayerDropWaitSeconds.Value, NearestPlayer(pos), cfg.PlayerDropClearMeters.Value);
        }

        private void BuildPile(bool company, List<GrabbableObject>? keep = null)
        {
            if (Forager) { BuildForagePile(keep); return; }
            var items = ItemSnapshot.Items;
            bool resume = _pileResume.TryResume(items, keep == null, Time.time);
            if (!resume)
            {
                if (keep == null) ReleaseClaims();
                SweepClaims();
                _pile.Clear();
                _leftOut.Clear();
                _noted = 0;
            }
            var cfg = GoodForBusinessPlugin.ModConfig;
            Vector3? door = company ? null : _goo.PorterEntrance();
            float pick = cfg.PorterPickupMeters.Value;
            var delivered = DropshipOpenPatch.Delivered;
            delivered.RemoveWhere(d => d == null);
            if (keep == null && !resume) _source.Clear();
            if (!resume)
            {
                _goneBuf.Clear();
                foreach (var k in SurfaceDrops.Keys) if (!k) _goneBuf.Add(k);
                foreach (var k in _goneBuf) SurfaceDrops.Remove(k);
                Dropped.RemoveWhere(d => d == null);
            }
            using var timer = FrameWatch.Time("porter candidates");
            bool paused = false;
            for (int gi = resume ? _pileResume.Index : 0; gi < items.Length; gi++)
            {
                if (DriveDeadline.Expired) { _pileResume.Pause(items, keep == null, Time.time, gi); paused = true; break; }
                var g = items[gi];
                if (g == null || (keep != null && keep.Contains(g))) continue;
                bool fromShip = delivered.Contains(g) || Dropped.Contains(g);
                if (fromShip) _noted++;
                string name = g.itemProperties != null ? g.itemProperties.itemName : g.name;
                int holder = Claimed.HolderOf(g);
                if (holder != 0 && holder != Me) { if (fromShip) { _leftOut.Add(name + " (claimed by #" + holder + ")"); NoteSkip(g, name, "claimed by Porter #" + holder + " on a run", holder); } continue; }
                if (Refused.Contains(g)) { if (fromShip) _leftOut.Add(name + " (refused: trap)"); continue; }
                if (g.NetworkObject == null || !g.NetworkObject.IsSpawned) { if (fromShip) _leftOut.Add(name + " (not spawned)"); continue; }
                bool atDoor = door.HasValue && Flat(g.transform.position, door.Value) <= pick;
                bool playerDrop = false;
                if (!fromShip && !atDoor)
                {
                    // A player's drop outdoors. Not on the Company moon: the crew lays scrap by the counter to sell it.
                    if (company || !g.hasBeenHeld || InShipNow(g)) continue;
                    if (!PlayerDropOk(g)) continue;
                    playerDrop = true;
                }
                string? why = PorterRules.LeftOutWhy(Facts(g, fromShip));
                if (why != null) { if (fromShip) _leftOut.Add(name + " (" + why + ")"); continue; }
                if (MineHolds(g.transform.position)) { if (fromShip) _leftOut.Add(name + " (" + MineKeepClear.Reason + ")"); NoteSkip(g, name, MineKeepClear.Reason, 0); continue; }
                if (GrownInFire(g.transform.position)) { if (fromShip) _leftOut.Add(name + " (" + GrownTrapGate.Reason + ")"); NoteSkip(g, name, GrownTrapGate.Reason, 0); continue; }
                var verdict = TurretVerdict(g);
                if (verdict.Action == TurretItemAction.Wait) { if (fromShip) _leftOut.Add(name + " (" + verdict.Reason + ")"); NoteSkip(g, name, verdict.Reason, verdict.Holder); continue; }
                _source[g] = delivered.Contains(g) ? PorterItemSource.Dropship : Dropped.Contains(g) ? PorterItemSource.Porter : PorterItemSource.Player;
                if (playerDrop) _source[g] = PorterItemSource.Player;
                _pile.Add(g);
            }
            if (!paused) _pileResume.Finish();
            var here = _goo.transform.position;
            _pile.Sort((a, b) => Flat(a.transform.position, here).CompareTo(Flat(b.transform.position, here)));
        }

        private readonly PileResume _pileResume = new PileResume();
        private readonly List<GrabbableObject> _goneBuf = new List<GrabbableObject>();
        private readonly List<string> _reasonsBuf = new List<string>();
        private int _fgInRange;

        /// <summary>Host only: where a loose item lay when it was last seen, and since when it has lain still.</summary>
        private static readonly Dictionary<GrabbableObject, (Vector3 pos, float since)> ForageStill = new Dictionary<GrabbableObject, (Vector3, float)>();
        private int _forageNoted;

        /// <summary>The Forager's pile: loose items outdoors that no player held and the dropship did not bring.</summary>
        private void BuildForagePile(List<GrabbableObject>? keep)
        {
            var items = ItemSnapshot.Items;
            bool resume = _pileResume.TryResume(items, keep == null, Time.time);
            if (!resume)
            {
                if (keep == null) ReleaseClaims();
                SweepClaims();
                _pile.Clear();
                _leftOut.Clear();
                _noted = 0;
                _fgInRange = 0;
                _reasonsBuf.Clear();
            }
            var cfg = GoodForBusinessPlugin.ModConfig;
            var never = SlimeCombat.ParseNamesCached(cfg.NeverTakes.Value);
            float range = ForageRules.RangeFor(_goo.IsTooBig, cfg.ForageRangeMeters.Value, cfg.ForageRangeMetersTooBig.Value);
            var delivered = DropshipOpenPatch.Delivered;
            delivered.RemoveWhere(d => d == null);
            if (!resume)
            {
                _goneBuf.Clear();
                foreach (var k in ForageStill.Keys) if (!k) _goneBuf.Add(k);
                foreach (var k in _goneBuf) ForageStill.Remove(k);
            }
            var reasons = _reasonsBuf;
            float now = Time.time;
            using var timer = FrameWatch.Time("porter candidates");
            bool paused = false;
            for (int gi = resume ? _pileResume.Index : 0; gi < items.Length; gi++)
            {
                if (DriveDeadline.Expired) { _pileResume.Pause(items, keep == null, Time.time, gi); paused = true; break; }
                var g = items[gi];
                if (g == null || (keep != null && keep.Contains(g))) continue;
                string name = g.itemProperties != null ? g.itemProperties.itemName : g.name;
                bool atRest = false;
                if (g.isHeld || g.isPocketed || g.isHeldByEnemy) ForageStill.Remove(g);
                else
                {
                    var pos = g.transform.position;
                    if (!ForageStill.TryGetValue(g, out var e) || (e.pos - pos).magnitude > DropMoveMeters) { e = (pos, now); ForageStill[g] = e; }
                    atRest = ForageRules.AtRest(now - e.since);
                }
                var f = Facts(g, delivered.Contains(g));
                float meters = f.ShipMeters;
                f.InRange = meters >= 0f && meters <= range;
                f.AtRest = atRest;
                var gpos = g.transform.position;
                f.InCasino = CasinoWatch.InFootprint(gpos, 0f);
                f.ScrapValue = g.scrapValue;
                if (ForageRules.NeedsRoofCheck(f) && !f.InCasino) f.UnderRoof = RoofAbove(g);
                string? why = ForageRules.LeftOutWhy(f, never, cfg.IgnoreZeroValueItems.Value);
                // Count only what lies outdoors in range, so the ship's own scrap does not flood the log. An item that another carrier owns is listed with its reason.
                bool relevant = !f.InShipRoom && !f.InFactory && !f.Held && !f.Pocketed && !f.HeldByEnemy && !f.HasParent && f.InRange;
                if (relevant) _fgInRange++;
                if (relevant && ForageRules.IsNotLootReason(why)) DiagLine(ForageRules.SkipLine(name, why!), "skip:" + g.GetInstanceID());
                if (why != null) { if (relevant) reasons.Add(name + " (" + why + ")"); continue; }
                int holder = Claimed.HolderOf(g);
                if (holder != 0 && holder != Me) { reasons.Add(name + " (claimed by #" + holder + ")"); NoteSkip(g, name, "claimed by Forager #" + holder + " on a run", holder); continue; }
                var verdict = TurretVerdict(g);
                if (verdict.Action == TurretItemAction.Wait) { reasons.Add(name + " (" + verdict.Reason + ")"); NoteSkip(g, name, verdict.Reason, verdict.Holder); continue; }
                if (g.NetworkObject == null || !g.NetworkObject.IsSpawned) { reasons.Add(name + " (not spawned)"); continue; }
                _pile.Add(g);
            }
            _noted = _fgInRange;
            _forageNoted = _pile.Count;
            if (!paused)
            {
                _pileResume.Finish();
                _leftOut.AddRange(reasons);
                if (keep == null) DiagLine(ForageRules.InRangeLine(_pile.Count, reasons), "forage:" + SlimeLaunch.LandingId);
            }
            var here = _goo.transform.position;
            _pile.Sort((a, b) => Flat(a.transform.position, here).CompareTo(Flat(b.transform.position, here)));
        }

        /// <summary>True when a solid collider lies within 30 m above the item. Ignores triggers and anything that moves (items, monsters, players, slimes, the ship).</summary>
        private static bool RoofAbove(GrabbableObject g)
        {
            var round = StartOfRound.Instance;
            if (round == null) return false;
            var origin = g.transform.position + Vector3.up * 0.3f;
            var hits = Physics.RaycastAll(origin, Vector3.up, 30f, round.collidersAndRoomMaskAndDefault, QueryTriggerInteraction.Ignore);
            foreach (var h in hits)
            {
                var c = h.collider;
                if (c == null) continue;
                if (c.GetComponentInParent<GrabbableObject>() != null || c.GetComponentInParent<EnemyAI>() != null
                    || c.GetComponentInParent<GameNetcodeStuff.PlayerControllerB>() != null || c.GetComponentInParent<BusinessGooAI>() != null) continue;
                if (round.shipInnerRoomBounds != null && ShipClearance.InShip(h.point)) continue;
                if (round.elevatorTransform != null && c.transform.IsChildOf(round.elevatorTransform)) continue;
                return true;
            }
            return false;
        }

        private PorterItemSource SourceOf(GrabbableObject g)
            => _source.TryGetValue(g, out var s) ? s : DropshipOpenPatch.Delivered.Contains(g) ? PorterItemSource.Dropship : Dropped.Contains(g) ? PorterItemSource.Porter : PorterItemSource.Player;

        private void ReleaseClaims()
        {
            Claimed.ReleaseAll(Me);
        }

        /// <summary>Frees the claims of owners that are not on a run, and of items that are gone.</summary>
        private static void SweepClaims()
        {
            Claimed.Sweep(OwnerLive);
            Claimed.Prune(g => g == null);
        }

        private void ClaimPile()
        {
            foreach (var g in _pile) Claimed.Force(Me, g);
        }

        /// <summary>The one verdict for an item in turret fire. The start test and the pick test both use it.</summary>
        private TurretItemVerdict TurretVerdict(GrabbableObject g)
        {
            var pos = g.transform.position;
            var turret = DangerScan.TurretFireAt(pos);
            var f = new TurretItemFacts { Covered = turret != null, LiveTrapNear = LiveTurretNear(pos) };
            if (f.Covered) f.CanHunt = EatableTurretNear(pos);
            var verdict = TurretItemRules.Decide(f);
            if (verdict.Action != TurretItemAction.Take) NoteHold(turret);
            return verdict;
        }

        // ---- Hold and release: one debug line each, per turret that keeps this run away from a target ----

        private TurretHoldWatch? _holdWatch;
        private TurretHoldWatch HoldWatch => _holdWatch ??= new TurretHoldWatch(Log);
        private float _nextHoldCheck;

        private void NoteHold(Turret? t) { if (t != null) HoldWatch.Note(t, _goo.transform.position); }

        /// <summary>A release frees the deferred items, so the pile refills now.</summary>
        private void CheckHold()
        {
            if (_holdWatch == null || !_holdWatch.Check(_goo.transform.position)) return;
            _nextScan = 0f;
            _freePending = true;
        }

        /// <summary>A too-big Porter, and a present, active, unheld delivered turret within hunt reach of the item.</summary>
        private bool LiveTurretNear(Vector3 pos)
        {
            if (Forager || !_goo.IsTooBig || !RandomDelivery.Loaded) return false;
            foreach (var t in DeliveredTraps())
            {
                if (t == null || !t.IsSpawned || GaveUp(t)) continue;
                var tu = t.GetComponentInChildren<Turret>();
                if (tu == null || !DangerScan.IsTrapPresent(tu) || !DangerScan.IsActive(tu) || TurretAuraHold.IsHeld(tu)) continue;
                if (Flat(pos, t.transform.position) <= PorterTrapHunt.ReachMeters) return true;
            }
            return false;
        }

        /// <summary>A too-big Porter, and a delivered turret within hunt reach of the item that this run did not give up on.</summary>
        private bool EatableTurretNear(Vector3 pos)
        {
            if (Forager || !_goo.IsTooBig || !RandomDelivery.Loaded) return false;
            foreach (var t in DeliveredTraps())
            {
                if (t == null || !t.IsSpawned || GaveUp(t)) continue;
                var tu = t.GetComponentInChildren<Turret>();
                if (tu != null && !DangerScan.IsTrapPresent(tu)) continue;
                if (Flat(pos, t.transform.position) <= PorterTrapHunt.ReachMeters) return true;
            }
            return false;
        }

        private void NoteSkip(GrabbableObject g, string name, string reason, int holder)
        {
            if (_skipLanding != SlimeLaunch.LandingId) { _skipLogged.Clear(); _skipLanding = SlimeLaunch.LandingId; }
            int id = g.GetInstanceID();
            if (_skipLogged.TryGetValue(id, out var last) && last == reason) return;
            _skipLogged[id] = reason;
            ModLog.Debug(Label + " Slime: " + TurretItemRules.SkipLine(name, reason, holder));
        }

        private int Limit() => Forager
            ? ForageRules.CarryCountFor(GoodForBusinessPlugin.ModConfig.ForagerCarryCountPerSizeStage.Value, _goo.SizeStage.Value, _goo.IsTooBig)
            : PorterRules.CarryCountFor(GoodForBusinessPlugin.ModConfig.PorterCarryCountPerSizeStage.Value, _goo.SizeStage.Value);

        private void SetGoal(Vector3 p, bool returning) { GoalPoint = p; Returning = returning; _goo.PorterGoTo(p, returning); }

        // The current pile head can change after a refill or a player pickup. Read it again before take-off.
        internal bool TryJump(StartOfRound round, bool stuck)
        {
            if (_goo.JobFleeActive || _pushing || !GoalPoint.HasValue) return false;
            if (_phase == Phase.ToShip && Returning)
                return _goo.TryCarrierJump(round, _goo.CarrierJumpHome(round), CarrierLeg.CarryHome,
                    $"{_carried.Count} items", load: _carried.Count, routeBlocked: stuck);
            if (_phase == Phase.ToTrap && !_waiting && !_finishNow && _hunt != null && _hunt.IsSpawned)
            {
                if (_huntTurret == null) return false; // a landmine: walk in, a jump could land on its trigger
                var aim = _hunt.transform.position;
                if (_huntTurret != null && TurretAuraHold.IsHeld(_huntTurret)) return false; // a held turret is safe: walk straight in, a jump lands short of it
                if (_huntTurret != null)
                {
                    var towardSlime = _goo.transform.position - aim;
                    towardSlime.y = 0f;
                    aim += towardSlime.normalized * EquipmentDrop.BodyRadius(_goo);
                }
                return _goo.TryCarrierJump(round, aim, CarrierLeg.Trap,
                    _huntTurret != null ? "Turret" : "Landmine", routeBlocked: stuck);
            }
            if (_phase != Phase.ToPile || _pile.Count == 0 || _cart != null) return false;
            var item = _pile[0];
            if (item == null || item.isHeld || item.isHeldByEnemy || !item.NetworkObject.IsSpawned || InShipNow(item)) return false;
            return _goo.TryCarrierJump(round, item.transform.position, CarrierLeg.Fetch,
                item.itemProperties != null ? item.itemProperties.itemName : item.name,
                Claimed.HolderOf(item) == Me, TurretVerdict(item).Action != TurretItemAction.Take, routeBlocked: stuck);
        }

        private bool _retreat;

        /// <summary>
        /// A grown Porter inside any live delivered turret's range leaves it now, with its load. It runs at the top of the
        /// pile, ship and cart ticks. True when it used this tick.
        /// </summary>
        private bool GrownRetreatTick()
        {
            if (Forager || _goo.IsTooBig) { _retreat = false; return false; }
            var gates = new List<GrownTrapGate>();
            var list = Gates();
            foreach (var g in list) gates.Add(g.gate);
            var pos = _goo.transform.position;
            var here = (pos.x, pos.z);
            if (!GrownRetreat.Must(GrownRetreat.InsideAny(here, gates), _phase != Phase.Idle && _phase != Phase.ToTrap))
            {
                _retreat = false;
                return false;
            }
            if (!_retreat)
            {
                _retreat = true;
                float nearest = float.MaxValue;
                foreach (var g in list) nearest = Math.Min(nearest, Flat(pos, g.pos));
                _goo.ShowScared();
                Log(GrownRetreat.Line(nearest));
            }
            var (ex, ez) = GrownRetreat.ExitPoint(here, gates);
            var exit = new Vector3(ex, pos.y, ez);
            if (UnityEngine.AI.NavMesh.SamplePosition(exit, out var nav, 10f, UnityEngine.AI.NavMesh.AllAreas)) exit = nav.position;
            SetGoal(exit, false);
            return true;
        }

        private void TickPile(StartOfRound round)
        {
            if (GrownRetreatTick()) return;
            foreach (var gone in _pile.FindAll(g => g == null || !g.NetworkObject.IsSpawned || g.isHeld || g.isHeldByEnemy || g.parentObject != null || InShipNow(g)))
            {
                if (gone != null) Claimed.Release(Me, gone);
                _pile.Remove(gone!);
            }
            DeferTurretItems();
            bool cartMode = _cart != null;
            if (!cartMode && _carried.Count + _pile.Count < Limit() && Time.time >= _nextRefill) Refill(round);
            if (cartMode && (_cart!.isHeld || _cart.isHeldByEnemy)) { _cart = null; cartMode = false; }
            bool full = cartMode ? false : _carried.Count >= Limit();
            if (_pile.Count == 0 || full) { Leave(); return; }
            var target = _pile[0];
            var here = _goo.transform.position;
            if (!Forager && CheckTraps(here)) return;
            if (_pile.Count == 0) { Leave(); return; }
            target = _pile[0];
            float d = Flat(here, target.transform.position);
            if (MineLegBlocked(here, target.transform.position, out var mineAt, out var mineDisk, out bool targetInMine))
            {
                if (mineDisk.Inside(here.x, here.z))
                {
                    // Standing in a live delivered landmine's blast range: walk out first.
                    if (!_scaredShown) { _scaredShown = true; _goo.ShowScared(); Log(MineKeepClear.KeepOutLine()); }
                    var (ex, ez) = MineKeepClear.WaitSpot(mineAt.x, mineAt.z, here.x, here.z, mineDisk.Range);
                    var exit = new Vector3(ex, here.y, ez);
                    if (UnityEngine.AI.NavMesh.SamplePosition(exit, out var nav, 10f, UnityEngine.AI.NavMesh.AllAreas)) exit = nav.position;
                    SetGoal(exit, false);
                    return;
                }
                if (targetInMine)
                {
                    TurretDeferred[target] = Time.time + PorterRules.TurretDeferSeconds;
                    Claimed.Release(Me, target);
                    _pile.RemoveAt(0);
                    NoteSkip(target, target.itemProperties != null ? target.itemProperties.itemName : target.name, MineKeepClear.Reason, 0);
                    return;
                }
            }
            if (d > PorterRules.LoadMeters + EquipmentDrop.BodyRadius(_goo))
            {
                if (GrownLegBlocked(here, target.transform.position, out var turretAt, out var gate))
                {
                    if (_carried.Count == 0 && gate.Inside(here.x, here.z))
                    {
                        // Standing in a live turret's range: walk out first, then look at the items again.
                        if (!_scaredShown) { _scaredShown = true; _goo.ShowScared(); Log("keeps out of a live delivered turret's range."); }
                        var away = here - turretAt;
                        away.y = 0f;
                        var exit = turretAt + (away.sqrMagnitude < 0.01f ? Vector3.forward : away.normalized) * (gate.Range + 2f);
                        if (UnityEngine.AI.NavMesh.SamplePosition(exit, out var nav, 10f, UnityEngine.AI.NavMesh.AllAreas)) exit = nav.position;
                        SetGoal(exit, false);
                        return;
                    }
                    TurretDeferred[target] = Time.time + PorterRules.TurretDeferSeconds;
                    Claimed.Release(Me, target);
                    _pile.RemoveAt(0);
                    NoteSkip(target, target.itemProperties != null ? target.itemProperties.itemName : target.name, GrownTrapGate.Reason, 0);
                    return;
                }
                SetGoal(target.transform.position, false);
                return;
            }
            if (cartMode)
            {
                if (Flat(_cart!.transform.position, target.transform.position) > GoodForBusinessPlugin.ModConfig.PorterPickupMeters.Value || ShoppingCart.Room(_cart, target) <= 0)
                {
                    Log("the cart is full or out of reach.");
                    Leave();
                    return;
                }
                _goo.PorterCartLoadClientRpc(_cart.NetworkObject, target.NetworkObject, ShoppingCart.PlacePoint(_cart, _rng));
                ShoppingCart.Recount(_cart);
                Log($"loaded {target.itemProperties.itemName} from {PorterRules.SourceText(SourceOf(target))} into the cart.");
            }
            else
            {
                int slot = _carried.Count;
                _carried.Add(target);
                _goo.PorterGrabClientRpc(target.NetworkObject, slot, Limit());
                if (Forager) Log(ForageRules.TakesLine(target.itemProperties.itemName, Math.Max(0f, ShipMeters(target))));
                else Log($"picked up {target.itemProperties.itemName} from {PorterRules.SourceText(SourceOf(target))} ({_carried.Count} of {Limit()}).");
            }
            Claimed.Release(Me, target);
            Dropped.Remove(target);
            _pile.RemoveAt(0);
        }

        /// <summary>
        /// The pick test. It asks the same question as the start test (<see cref="TurretVerdict"/>). An item that the verdict
        /// refuses now leaves the pile and its claim goes free. A hunt that has not happened by now does not count.
        /// </summary>
        private void DeferTurretItems()
        {
            for (int i = _pile.Count - 1; i >= 0; i--)
            {
                var g = _pile[i];
                if (g == null) continue;
                var v = TurretVerdict(g);
                if (v.Action != TurretItemAction.Wait && v.Action != TurretItemAction.Hunt) continue;
                TurretDeferred[g] = Time.time + PorterRules.TurretDeferSeconds;
                Claimed.Release(Me, g);
                _pile.RemoveAt(i);
                NoteSkip(g, g.itemProperties != null ? g.itemProperties.itemName : g.name, v.Reason, v.Holder);
            }
            if (TurretDeferred.Count > 0)
            {
                var old = new List<GrabbableObject>();
                foreach (var kv in TurretDeferred) if (!kv.Key || !PorterRules.Deferred(kv.Value, Time.time)) old.Add(kv.Key);
                foreach (var k in old) TurretDeferred.Remove(k);
            }
        }

        /// <summary>Adds unclaimed items to the pile while this Porter has room. The nearest come first.</summary>
        private void Refill(StartOfRound round)
        {
            _nextRefill = Time.time + ScanSeconds;
            var held = new List<GrabbableObject>(_pile);
            bool company = round.currentLevel != null && round.currentLevel.sceneName == SlimeWander.CompanySceneName;
            BuildPile(company, held);
            int room = Limit() - _carried.Count - held.Count;
            for (int i = 0; i < _pile.Count && room > 0; i++)
            {
                held.Add(_pile[i]);
                room--;
            }
            _pile.Clear();
            _pile.AddRange(held);
            ClaimPile();
        }

        // ---- A grown Porter keeps out of a live delivered turret's range until the turret is held or eaten ----

        private readonly List<(Vector3 pos, GrownTrapGate gate)> _gates = new List<(Vector3, GrownTrapGate)>();
        private float _gatesAt = -1f;

        /// <summary>Live delivered turrets (present, not held) as keep-out disks. Empty for a too-big Porter or a Forager.</summary>
        private List<(Vector3 pos, GrownTrapGate gate)> Gates()
        {
            if (Forager || _goo.IsTooBig || !RandomDelivery.Loaded) { _gates.Clear(); return _gates; }
            if (_gatesAt >= 0f && Time.time - _gatesAt < 0.5f) return _gates;
            _gatesAt = Time.time;
            _gates.Clear();
            var seen = new HashSet<int>();
            void Add(Turret? tu)
            {
                if (tu == null || tu.NetworkObject == null || !tu.NetworkObject.IsSpawned || !seen.Add(TrapId(tu.NetworkObject))) return;
                if (!DangerScan.IsTrapPresent(tu) || TurretAuraHold.IsHeld(tu)) return;
                var p = tu.transform.position;
                _gates.Add((p, new GrownTrapGate(p.x, p.z, EquipmentDrop.BodyRadius(_goo))));
            }
            foreach (var t in RandomDelivery.Traps(DropshipOpenPatch.Delivered)) if (t != null) Add(t.GetComponentInChildren<Turret>());
            if (DropshipOpenPatch.Delivered.Count > 0)
            {
                float r2 = PorterRules.TrapFallbackMeters * PorterRules.TrapFallbackMeters;
                foreach (var tu in ItemSnapshot.Turrets)
                    if (tu != null && NearDelivered(tu.transform.position, r2)) Add(tu);
            }
            return _gates;
        }

        // ---- Every Porter keeps out of a live delivered landmine's blast range until it is eaten ----

        /// <summary>The slime stands in, or the target lies in or the leg to it crosses, a live delivered landmine's disk.</summary>
        private bool MineLegBlocked(Vector3 from, Vector3 target, out Vector3 mineAt, out MineDisk disk, out bool targetInside)
        {
            if (RandomDelivery.Loaded)
                foreach (var (d, no) in DeliveredMines.Disks(EquipmentDrop.BodyRadius(_goo), null))
                {
                    bool inside = d.Inside(target.x, target.z);
                    if (!inside && !d.Blocks(from.x, from.z, target.x, target.z)) continue;
                    mineAt = no.transform.position;
                    disk = d;
                    targetInside = inside;
                    return true;
                }
            mineAt = default;
            disk = default;
            targetInside = false;
            return false;
        }

        /// <summary>The item itself lies in a live delivered landmine's disk.</summary>
        private bool MineHolds(Vector3 target)
        {
            if (!RandomDelivery.Loaded) return false;
            foreach (var (d, _) in DeliveredMines.Disks(EquipmentDrop.BodyRadius(_goo), null)) if (d.Inside(target.x, target.z)) return true;
            return false;
        }

        /// <summary>The landmine this too-big Porter walks in to eat (settled, on its final approach), or null.</summary>
        internal NetworkObject? HuntMineEating => _phase == Phase.ToTrap && !_waiting && _huntTurret == null && _hunt != null && _hunt.IsSpawned ? _hunt : null;

        /// <summary>The item itself lies in a live delivered turret's range.</summary>
        private bool GrownInFire(Vector3 target)
        {
            foreach (var (_, gate) in Gates()) if (gate.Inside(target.x, target.z)) return true;
            return false;
        }

        /// <summary>The slime stands in, or the straight leg to the target crosses, a live delivered turret's range.</summary>
        private bool GrownLegBlocked(Vector3 from, Vector3 target, out Vector3 turretAt, out GrownTrapGate gate)
        {
            foreach (var g in Gates())
                if (g.gate.Blocks(from.x, from.z, target.x, target.z)) { turretAt = g.pos; gate = g.gate; return true; }
            turretAt = default;
            gate = default;
            return false;
        }

        /// <summary>Handles a trap near the slime. Returns true when it used this tick.</summary>
        private bool CheckTraps(Vector3 here)
        {
            if (!RandomDelivery.Loaded) return false;
            if (Time.time >= _nextTrapScan)
            {
                _nextTrapScan = Time.time + 1f;
                _traps = DeliveredTraps();
            }
            NetworkObject? nearest = null;
            float best = float.MaxValue;
            foreach (var t in _traps)
            {
                if (t == null || !t.IsSpawned) continue;
                var turret = t.GetComponentInChildren<Turret>();
                if (turret != null && !DangerScan.IsTrapPresent(turret)) continue;
                if (DeliveredMines.IsSpent(t)) continue;
                float d = Flat(here, t.transform.position);
                if (d < best) { best = d; nearest = t; }
            }
            if (nearest == null) return false;
            if (_goo.IsTooBig)
            {
                if (best > PorterRules.LoadMeters + EquipmentDrop.BodyRadius(_goo)) return false;
                if (!Watch.Settled(TrapId(nearest), Time.time)) return false;
                EatTrap(nearest);
                _freePending = true;
                return true;
            }
            if (best > PorterRules.ScaredMeters) return false;
            _goo.ShowScared();
            int removed = 0;
            for (int i = _pile.Count - 1; i >= 0; i--)
            {
                if (Flat(_pile[i].transform.position, nearest.transform.position) > PorterRules.TrapFallbackMeters) continue;
                Refused.Add(_pile[i]);
                Claimed.Release(Me, _pile[i]);
                _pile.RemoveAt(i);
                removed++;
            }
            Log($"refused a trapped delivery ({nearest.name}) and skipped {removed} item(s) near it.");
            return true;
        }

        private void Leave()
        {
            if (_cart != null && ShoppingCart.Usable && _cart.GetComponentsInChildren<GrabbableObject>().Length > 1) { _phase = Phase.ToCart; return; }
            if (_carried.Count > 0) { _phase = Phase.ToShip; Stuck.Reset(); Stuck.HeadingHome(_carried.Count, _goo.transform.position, _goo.PorterHome(StartOfRound.Instance), "item", "items"); return; }
            End("nothing to carry");
        }

        private void TickCart(StartOfRound round)
        {
            if (GrownRetreatTick()) return;
            if (_cart == null || _cart.isHeld || _cart.isHeldByEnemy) { End("the cart was taken"); return; }
            var here = _goo.transform.position;
            float d = Flat(here, _cart.transform.position);
            if (d > CartReachMeters + EquipmentDrop.BodyRadius(_goo)) { SetGoal(_cart.transform.position, false); return; }
            _goo.PorterPushClientRpc(_cart.NetworkObject, true);
            _pushing = true;
            Log("started pushing the cart to the ship.");
            _phase = Phase.ToShip;
            Stuck.Reset();
            Stuck.HeadingHome(1, _goo.transform.position, _goo.PorterHome(round), "cart", "carts");
        }

        private void TickShip(StartOfRound round)
        {
            if (GrownRetreatTick()) return;
            var home = _goo.PorterHome(round);
            var here = _goo.transform.position;
            if (_carried.Count > 0) Stuck.LogRefusal(here);
            if (_carried.Count > 0 && !_pushing && !_goo.JobFleeActive && Stuck.Step(round, here, home, false, g => SetGoal(g, true), () => BeginSpit(true), LastResort)) return;
            if (_goo.IsTooBig && CargoSpit.UseSpit(_goo.IsTooBig) && CargoDoor.TryGet(_goo, round, out var door))
            {
                float toDoor = Flat(here, door.Threshold);
                float radius = EquipmentDrop.BodyRadius(_goo);
                if (Flat(here, home) > _goo.CargoStandReach)
                {
                    if (!CargoSpit.InRange(toDoor, radius) || !_spitter.ArcClear(door)) { SetGoal(Stuck.OtherGoal ?? home, true); return; }
                    Log(CargoSpit.RangeLine(toDoor, CargoSpit.Range(radius)));
                }
                BeginSpit(true);
                return;
            }
            float reach = _goo.IsTooBig ? 3.5f : 1.6f;
            if (Flat(here, home) > reach + EquipmentDrop.BodyRadius(_goo) * 0.5f || (!_goo.IsTooBig && !_goo.AboardNow(round)))
            {
                SetGoal(home, true);
                return;
            }
            int count = _carried.Count;
            if (_pushing && _cart != null) count += Math.Max(0, _cart.GetComponentsInChildren<GrabbableObject>().Length - 1);
            foreach (var g in _carried) Dropped.Remove(g);
            if (Forager) foreach (var g in _carried) if (g != null) Log(ForageRules.BroughtLine(g.itemProperties.itemName));
            DropAll("delivered");
            if (!Forager) Log(PorterRules.DeliveredLine(count));
            End("delivered");
        }

        private CarrierStuck? _stuck;
        private CarrierStuck Stuck => _stuck ??= new CarrierStuck(_goo, Log);

        /// <summary>Last resort: the cargo goes on the ship floor, never on the ground outside. The run counts as finished.</summary>
        private void LastResort()
        {
            var round = StartOfRound.Instance;
            var cargo = new List<Cargo>();
            foreach (var g in _carried)
            {
                if (g == null) continue;
                cargo.Add(new Cargo(g, true));
                Claimed.Release(Me, g);
                Dropped.Remove(g);
                Log(PorterStuck.LastResortLine(g.itemProperties != null ? g.itemProperties.itemName : g.name));
            }
            _carried.Clear();
            if (round != null && cargo.Count > 0) _spitter.PlaceInsideNow(Label, cargo, "stuck by the ship door, last resort");
            _spitCount = cargo.Count;
            if (Forager) foreach (var c in cargo) { if (c.Item != null) Log(ForageRules.BroughtLine(c.Item.itemProperties.itemName)); }
            else Log(PorterRules.DeliveredLine(_spitCount));
            End("delivered");
        }

        private static readonly Dictionary<GrabbableObject, int> Retries = new Dictionary<GrabbableObject, int>();
        private static int _retryLanding = -1;

        /// <summary>After a set-down: back on the pile if a route exists now and retries are left; otherwise finished for this landing.</summary>
        private void Requeue(GrabbableObject g, StartOfRound round)
        {
            if (_retryLanding != SlimeLaunch.LandingId) { Retries.Clear(); _airFixed.Clear(); _retryLanding = SlimeLaunch.LandingId; }
            Retries.TryGetValue(g, out int used);
            var path = new UnityEngine.AI.NavMeshPath();
            var home = _goo.PorterHome(round);
            bool route = UnityEngine.AI.NavMesh.CalculatePath(g.transform.position, home, UnityEngine.AI.NavMesh.AllAreas, path)
                && path.status == UnityEngine.AI.NavMeshPathStatus.PathComplete;
            if (!route && _goo.IsTooBig && CargoDoor.TryGet(_goo, round, out var door))
                route = CargoSpit.InRange(Flat(g.transform.position, door.Threshold), EquipmentDrop.BodyRadius(_goo));
            var (requeue, reason) = PorterStuck.Requeue(route, used, PorterStuck.RetryCap);
            string name = g.itemProperties != null ? g.itemProperties.itemName : g.name;
            if (requeue)
            {
                Retries[g] = used + 1;
                if (!Forager) Dropped.Add(g);
                Log($"{name} goes back on the pile ({reason}).");
            }
            else
            {
                Dropped.Remove(g);
                FinishedCargo.Add(g);
                Log($"{name} stays by the door ({reason}).");
            }
        }

        private int _spitCount;
        private readonly List<string> _spitNames = new List<string>();
        private bool _spitCart;

        /// <summary>In front of the doorway: the items go through it one at a time. A cart stays on the deck by the doorway.</summary>
        private void BeginSpit(bool forced = false)
        {
            _goo.HaltForSpit();
            _spitCount = _carried.Count;
            _spitCart = _pushing && _cart != null;
            if (_pushing && _cart != null) _spitCount += Math.Max(0, _cart.GetComponentsInChildren<GrabbableObject>().Length - 1);
            var cargo = new List<Cargo>();
            foreach (var g in _carried) if (g != null) cargo.Add(new Cargo(g, true));
            _spitNames.Clear();
            foreach (var g in _carried) if (g != null) _spitNames.Add(g.itemProperties.itemName);
            _carried.Clear();
            _spitter.Begin(Label, cargo, forced);
            _phase = Phase.Spitting;
        }

        private void TickSpit()
        {
            if (!_spitter.Tick()) return;
            if (_spitCart && _cart != null) FinishedCargo.Add(_cart);
            DropAll("delivered"); // only the cart is left to put down
            if (Forager) foreach (var n in _spitNames) Log(ForageRules.BroughtLine(n));
            else Log(PorterRules.DeliveredLine(_spitCount));
            End("delivered");
        }

        private static bool TakingOff(StartOfRound round) => ShipRecall.Active || round.shipIsLeaving || round.inShipPhase;

        /// <summary>Casts the spot down to real ground. A spot far above the ground under the slime falls back to that ground.</summary>
        private static Vector3 GroundSpot(Vector3 spot, Vector3 under)
        {
            const int mask = 268437761;
            float underY = under.y;
            if (Physics.Raycast(under + Vector3.up * 1f, Vector3.down, out var u, 80f, mask, QueryTriggerInteraction.Ignore)) underY = u.point.y;
            float spotY = spot.y;
            if (Physics.Raycast(spot + Vector3.up * 0.5f, Vector3.down, out var h, 80f, mask, QueryTriggerInteraction.Ignore)) spotY = h.point.y;
            float floorY = PorterDrop.FloorFor(spotY, underY);
            if (Mathf.Abs(floorY - spotY) > 0.01f) return new Vector3(under.x, floorY, under.z);
            return new Vector3(spot.x, floorY, spot.z);
        }

        /// <summary>Host only. Items dropped by a run: after 3 s any still in the air get the fall again, once.</summary>
        private static readonly Dictionary<GrabbableObject, float> _airWatch = new Dictionary<GrabbableObject, float>();
        private static readonly HashSet<GrabbableObject> _airFixed = new HashSet<GrabbableObject>();

        internal static void AirNet(BusinessGooAI goo)
        {
            if (_airWatch.Count == 0) return;
            List<GrabbableObject>? done = null;
            foreach (var kv in _airWatch)
            {
                var g = kv.Key;
                if (g == null) { (done ??= new List<GrabbableObject>()).Add(g!); continue; }
                if (Time.time < kv.Value) continue;
                (done ??= new List<GrabbableObject>()).Add(g);
                try
                {
                    var floor = g.GetItemFloorPosition(g.transform.position);
                    if (!PorterDrop.StillInAir(g.transform.position.y, floor.y, g.isHeld || g.isHeldByEnemy || g.isPocketed)) continue;
                    if (!_airFixed.Add(g) || g.NetworkObject == null || !g.NetworkObject.IsSpawned) continue;
                    var parent = g.transform.parent;
                    bool aboard = g.isInElevator;
                    var spot = new Vector3(g.transform.position.x, floor.y, g.transform.position.z);
                    goo.PorterFallClientRpc(g.NetworkObject, parent != null ? parent.InverseTransformPoint(spot) : spot, aboard);
                    ModLog.Debug($"Porter Slime: {g.itemProperties.itemName} was still in the air after its drop; sent it to the ground.");
                }
                catch (Exception e) { ModLog.WarnEvery("Porter air check failed: " + e.Message); }
            }
            if (done != null) foreach (var d in done) _airWatch.Remove(d);
        }

        /// <summary>Drops what the slime carries, beside it. Safe to call at any time. Each drop writes one log line.</summary>
        public void DropAll(string reason)
        {
            try
            {
                var round = StartOfRound.Instance;
                if (round == null || (_carried.Count == 0 && !_pushing)) return;
                bool aboard = !_goo.IsTooBig && round.shipInnerRoomBounds != null && ShipClearance.InShip(_goo.transform.position);
                var origin = _goo.transform.position;
                float radius = EquipmentDrop.BodyRadius(_goo);
                var parent = aboard ? round.elevatorTransform : RoundManager.Instance != null ? RoundManager.Instance.spawnedScrapContainer : null;
                var list = new List<GrabbableObject>(_carried);
                if (_pushing && _cart != null) list.Add(_cart);
                foreach (var g in list)
                {
                    if (g == null || g.NetworkObject == null || !g.NetworkObject.IsSpawned) continue;
                    var spot = EquipmentDrop.FindSpot(origin, origin + Vector3.up * 0.4f, radius, aboard, round, out _);
                    if (!aboard) spot = GroundSpot(spot, origin);
                    var local = parent != null ? parent.InverseTransformPoint(spot) : spot;
                    if (aboard && reason == "delivered") _goo.PorterDropClientRpc(g.NetworkObject, local, aboard, aboard);
                    else
                    {
                        _goo.PorterFallClientRpc(g.NetworkObject, local, aboard);
                        if (reason != "delivered") _airWatch[g] = Time.time + PorterDrop.SafetyNetSeconds;
                    }
                    Log($"dropped {g.itemProperties.itemName} ({reason}){(aboard ? " inside the ship" : "")}.");
                }
            }
            catch (Exception e) { ModLog.WarnEvery("Porter drop failed: " + e.Message); }
            finally
            {
                foreach (var g in _carried)
                {
                    Claimed.Release(Me, g);
                    if (g != null && reason != "delivered" && !Forager) Dropped.Add(g);
                }
                _carried.Clear();
                if (_pushing && _cart != null) Claimed.Release(Me, _cart);
                _pushing = false;
            }
        }

        /// <summary>
        /// Host only. A monster hit this slime. It drops what it carries and picks it up again on its next try.
        /// Nothing else makes a run drop its load, except a recall, a shut door or a time-out.
        /// </summary>
        public void OnHit(string attacker)
        {
            if (!Forager && _phase != Phase.Idle)
            {
                string state = _phase == Phase.ToTrap ? (_waiting ? "waiting for the turret" :
                    _huntTurret != null ? "approaching the turret" : "approaching a landmine") :
                    CarriedCount > 0 ? $"carrying {CarriedCount} item(s)" : $"on the {_phase} leg";
                ModLog.Debug($"Porter Slime: hit by {attacker} while {state}{(_retreat ? " (retreating)" : "")}.");
            }
            LetGo("hit by " + attacker, n => PorterRules.HitLine(attacker, n));
        }

        /// <summary>Host only. A Forager that runs from a monster drops its load where it stands. The items go back on its pile.</summary>
        public void OnFlee()
        {
            if (Forager) LetGo("fled", n => "ran from a monster, dropped " + n + " item(s); they go back on the pile.");
        }

        private void LetGo(string reason, Func<int, string> line)
        {
            if (_phase == Phase.Idle) return;
            if (_phase == Phase.Spitting)
            {
                foreach (var c in _spitter.TakeRemaining()) if (c.Item != null) _carried.Add(c.Item);
                _phase = Phase.ToShip;
            }
            if (_carried.Count == 0 && !_pushing) return;
            var items = new List<GrabbableObject>(_carried);
            Log(line(items.Count));
            DropAll(reason);
            _cart = null;
            for (int i = items.Count - 1; i >= 0; i--)
            {
                if (items[i] == null) continue;
                _pile.Insert(0, items[i]);
                Claimed.Force(Me, items[i]);
            }
            _phase = _pile.Count > 0 ? Phase.ToPile : Phase.Idle;
            if (_phase == Phase.Idle) End("hit with nothing left to carry");
        }

        /// <summary>
        /// What a run still carries when it ends. A too-big slime at take-off places it on ship floor inside the doorway.
        /// A shut door while landed leaves it on the deck. Both finish the cargo for this landing. The rest drops where the slime stands.
        /// </summary>
        private void PutDownCargo(string reason)
        {
            var round = StartOfRound.Instance;
            bool doorShut = round != null && round.hangarDoorsClosed;
            if (round != null && _goo.IsTooBig && _carried.Count > 0 && (TakingOff(round) || doorShut) && reason != "delivered")
            {
                var items = new List<GrabbableObject>(_carried);
                if (TakingOff(round))
                {
                    var cargo = new List<Cargo>();
                    foreach (var g in items) if (g != null) cargo.Add(new Cargo(g, true));
                    _spitter.PlaceInsideNow(Label, cargo, "ship taking off");
                    foreach (var g in items) { Claimed.Release(Me, g); Dropped.Remove(g); }
                    if (Forager) foreach (var n in cargo) if (n.Item != null) Log(ForageRules.BroughtLine(n.Item.itemProperties.itemName));
                    _carried.Clear();
                    if (_pushing) DropAll(reason);
                    return;
                }
                DropAll(reason);
                foreach (var g in items)
                {
                    FinishedCargo.Add(g);
                    if (g != null) Log(CargoSpit.DeckLine(Label, g.itemProperties.itemName, "door shut"));
                }
                return;
            }
            DropAll(reason);
        }

        /// <summary>After a run that carried nothing, the next run for the same items waits: 20 s, 40 s, 80 s, up to 3 min.</summary>
        private void NoteEnd(string reason, bool wasRun)
        {
            if (_backoffLanding != SlimeLaunch.LandingId) { _emptyStreak = 0; _backoffKeys.Clear(); _backoffUntil = 0f; _backoffLanding = SlimeLaunch.LandingId; }
            if (reason == "delivered") { _emptyStreak = 0; _backoffKeys.Clear(); _backoffUntil = 0f; return; }
            if (!wasRun || reason != "nothing to carry" || _runKeys.Count == 0) return;
            _emptyStreak++;
            float wait = RunBackoff.Seconds(_emptyStreak);
            _backoffUntil = Time.time + wait;
            _backoffKeys.Clear();
            foreach (var k in _runKeys) _backoffKeys.Add(k);
            ModLog.Debug(Label + " Slime: " + RunBackoff.BackoffLine(wait, _emptyStreak, _backoffKeys.Count));
        }

        /// <summary>The run cannot get out of the ship. It ends with the reason instead of running out its time.</summary>
        public void CannotLeave(string why) => End("cannot leave the ship: " + why);

        /// <summary>Ends the run. What is carried is dropped first.</summary>
        public void End(string reason, string? fullLine = null)
        {
            if (_phase == Phase.Spitting)
                foreach (var c in _spitter.TakeRemaining()) if (c.Item != null) _carried.Add(c.Item);
            if (_carried.Count > 0 || _pushing) PutDownCargo(reason);
            ReleaseClaims();
            _holdWatch?.Clear();
            _pile.Clear();
            _cart = null;
            Live.Remove(Me);
            DropshipOpenPatch.Claim.Release(_goo.GetInstanceID(), false);
            _tallied = false;
            if (_phase != Phase.Idle)
            {
                Log(fullLine ?? $"run ended ({reason}), from the {_phase} phase.");
                if (reason == "delivered") JobCourage.Tally.Finish(Label);
                else JobCourage.Tally.Abandon(Label, reason);
            }
            bool wasRun = _phase != Phase.Idle;
            _phase = Phase.Idle;
            GoalPoint = null;
            NoteEnd(reason, wasRun);
            // A Porter that delivered and sees more dropship items goes straight out again.
            bool more = reason == "delivered" && (Forager ? _forageNoted > 0 : DropshipOpenPatch.Delivered.Any(d => d != null));
            _nextScan = more ? Time.time : Time.time + ScanSeconds;
            if (_goo.IsTooBig) _goo.PorterClearGaveUp();
            _goo.PorterRunEnded();
        }
    }
}
