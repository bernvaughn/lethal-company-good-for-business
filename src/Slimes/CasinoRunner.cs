using System;
using System.Collections.Generic;
using GameNetcodeStuff;
using GoodForBusiness.Compat;
using GoodForBusiness.Core;
using GoodForBusiness.Logic;
using UnityEngine;

namespace GoodForBusiness.Slimes
{
    /// <summary>
    /// Host only. Takes a Casino Slime to the casino on the Company moon and keeps it near the game a player uses. The rules are in
    /// CasinoVisit.Decide. This class reads the game, asks the rules, and carries out the answer.
    /// </summary>
    internal sealed partial class CasinoRunner
    {
        private const float SpotReach = 1.2f;
        private const float EntranceReach = 2.5f;
        private const float FaceRefreshSeconds = 15f;
        private const float PickGapSeconds = 2f;

        private readonly BusinessGooAI _goo;
        private CasinoVisitPhase _phase = CasinoVisitPhase.Idle;
        private Vector3 _goal;
        private bool _hold;
        private bool _noMoreVisits;
        private int _landing = -1;
        private float _landedAt;
        private int _failedHops;
        private float _retryAt;
        private float _nextPick;
        private float _nextFace;
        private Vector3? _gamePos;
        private enum Leg { Door, Doorway }
        private Leg _leg = Leg.Door;
        private CasinoBlock _block = CasinoBlock.None;
        private Vector3? _tourPos;
        private Vector3? _tourLastPos;
        private float _dwellEnd;
        private readonly System.Random _rng = new System.Random();
        private const float DoorReach = 1.5f;
        private bool _climbFailed, _stopLogged;
        private Vector3? _footSpot;
        private float _footSince;
        private float _chipWhyAt;
        private float _stepJumpAt;
        private ulong? _watchedId;
        private Vector3? _lastInside;
        private bool _pushedOut;
        private bool _forceRepick;
        private float _nextBackOff;
        private readonly List<(float x, float z)> _refused = new List<(float x, float z)>();
        private readonly List<(float t, float px, float pz)> _refusedAt = new List<(float t, float px, float pz)>();
        private readonly CasinoTourRound _round = new CasinoTourRound();
        private int _tourStalls;
        private Vector3? _roomFor;
        private CasinoRoom.Shape? _room;
        private const float BackOffGapSeconds = 0.5f;
        private float _goalSince;
        private bool _sightTried;
        private static List<LevelCrossing>? _crossings;
        private readonly HashSet<int> _levelRefused = new HashSet<int>();
        private float _levelJumpAt;
        private Vector3? _crossingFoot;
        private bool _noCrossingLogged;
        private static int _floorLanding = -1;
        private static readonly List<Vector3> _bags = new List<Vector3>();
        /// <summary>The chips bag spots picked this round (host).</summary>
        internal static IReadOnlyList<Vector3> Bags => _bags;
        private static List<(float x, float z)> BagSpots(CasinoDoor door)
        {
            var l = new List<(float x, float z)>();
            foreach (var b in _bags) l.Add((b.x, b.z));
            if (l.Count == 0) l.Add((door.Inside.x, door.Inside.z));
            return l;
        }
        private readonly CasinoStallMemory _stalls = new();

        internal static void ResetFloor()
        {
            _floorLanding = -1;
            _floorLogged = -1;
            _crossings = null;
            _floorCells = null;
            _bags.Clear();
        }
        private float _chipSince, _chipRetryAt, _chipTallyAt;
        private const float ChipDoorPointSeconds = 60f;

        public CasinoRunner(BusinessGooAI goo) { _goo = goo; }

        public bool Active => _phase != CasinoVisitPhase.Idle;
        /// <summary>The slime stands where it is meant to be: it rests and faces the game.</summary>
        public bool Waiting => _hold;

        /// <summary>True when this visit watches the game at that position (within 1 m), so the slime reacts to it at any distance.</summary>
        public bool Watches(Vector3 game) => Active && ((_gamePos.HasValue && Vector3.Distance(_gamePos.Value, game) <= 1f) || (_watchGame.HasValue && Vector3.Distance(_watchGame.Value, game) <= 1f));
        private Vector3? _watchGame;
        /// <summary>
        /// The player this slime charms now, or null. True only inside the casino, with a watched player, a chosen game, a held watch spot
        /// (not touring) and the player within the charm distance of that game. The caller checks size, setting and holds.
        /// </summary>
        public PlayerControllerB? CharmedPlayer(Vector3 pos, out float playerMeters)
        {
            playerMeters = float.MaxValue;
            // The same watcher rule as the pose and the reaction (CasinoAudienceHost): sent to the game, or near it with a clear line.
            if (_phase != CasinoVisitPhase.Inside || !_hold || _goo.Sync == null || !CasinoWatch.Inside(pos)) return null;
            var session = CasinoAudienceHost.WatchedBy(_goo.Sync.NetworkObjectId);
            if (session == null || !session.Player.HasValue) return null;
            foreach (var p in CasinoWatch.PlayersInside())
            {
                if (p.actualClientId != session.Player.Value) continue;
                playerMeters = Flat(p.transform.position, session.Pos);
                return p;
            }
            return null;
        }

        public Vector3 Goal => _crossingFoot ?? _goal;
        /// <summary>Where this slime rests when no game can be watched (null when it does not rest). Other slimes keep apart from it.</summary>
        public Vector3? RestSpot => _restSpot;
        public bool Resting => Active && _restSpot.HasValue;
        private Vector3? _restSpot;
        private float _restRetryAt;
        private static List<(float x, float y, float z)>? _floorCells;

        private static bool Debug => ModLog.DebugOn;
        private static void Log(string m) { if (Debug) ModLog.Debug("Casino Slime: " + m); }

        private static bool OnCompany(StartOfRound round)
            => round.currentLevel != null && round.currentLevel.sceneName == SlimeWander.CompanySceneName;

        /// <summary>Called every AI interval. Returns true when the visit owns this tick.</summary>
        public bool Tick(StartOfRound round)
        {
            try
            {
                var cfg = GoodForBusinessPlugin.ModConfig;
                int landing = SlimeLaunch.LandingId;
                if (landing != _landing)
                {
                    if (Active) Finish(CasinoVisitEnd.NewLanding);
                    _landing = landing;
                    _stalls.Clear();
                    _crossingFoot = null;
                    _levelRefused.Clear();
                    if (_floorLanding != landing)
                    {
                        ResetFloor();
                        _floorLanding = landing;
                    }
                    _landedAt = Time.time;
                    _failedHops = 0;
                    _block = CasinoBlock.None;
                    _retryAt = 0f;
                    _noMoreVisits = false;
                }
                bool landed = round.shipHasLanded && !round.inShipPhase && !round.shipIsLeaving;
                if (!Active && round.hangarDoorsClosed) landed = false; // a visit starts only once the door is open
                bool present = landed && OnCompany(round) && CasinoWatch.Present;
                var inside = present ? CasinoWatch.PlayersInside() : new List<PlayerControllerB>();
                var pos = _goo.transform.position;
                ChipTick(landed, pos);
                if (present) LogLoweredFloor(round);
                if (_phase == CasinoVisitPhase.ToCasino && !_hold) _failedHops = Math.Max(_failedHops, _goo.PlanFailedHops);
                if (_phase == CasinoVisitPhase.ToCasino && _failedHops >= CasinoVisit.MaxFailedHops && _block == CasinoBlock.None)
                    _block = _leg == Leg.Door ? CasinoBlock.DoorUnreachable : CasinoBlock.DoorBlocked;
                var i = new CasinoVisitInput
                {
                    Phase = _phase,
                    CasinoPresent = present,
                    VisitEnabled = cfg.CasinoVisitCasino.Value,
                    TooBig = _goo.IsTooBig,
                    FailedHops = _failedHops,
                    Block = _block,
                    Recall = GoodForBusiness.Patches.ShipRecall.Active || round.shipIsLeaving || !landed,
                    Held = _goo.HeldByOther || _goo.isEnemyDead,
                };
                if (_phase == CasinoVisitPhase.Idle)
                {
                    // Out of the ship, free and not busy. A launch and the other jobs come first.
                    if (_noMoreVisits || Time.time < _retryAt || _goo.AboardNow(round) || _goo.InFacility || _goo.Hopping) return false;
                }
                return Act(CasinoVisit.Decide(i), inside, pos);
            }
            catch (Exception e)
            {
                ModLog.WarnEvery($"Casino visit problem: {e.Message}");
                Finish(CasinoVisitEnd.Error);
                return false;
            }
        }

        private bool Act(CasinoVisitAction action, List<PlayerControllerB> inside, Vector3 pos)
        {
            switch (action)
            {
                case CasinoVisitAction.GoInside:
                    if (_phase == CasinoVisitPhase.Idle)
                    {
                        var stop = CheckWayIn(pos);
                        if (stop != CasinoBlock.None) return StopAtEntrance(pos, stop);
                        Begin(CasinoVisitPhase.ToCasino, "going into the casino");
                    }
                    return GoInside(inside, pos);
                case CasinoVisitAction.GoToEntrance:
                    if (_phase != CasinoVisitPhase.AtEntrance)
                    {
                        string why = CasinoVisit.Why(_goo.IsTooBig, _block);
                        Begin(CasinoVisitPhase.AtEntrance, $"going to the entrance ({why})");
                    }
                    return Entrance(pos);
                case CasinoVisitAction.Stay:
                    return _phase == CasinoVisitPhase.AtEntrance ? Entrance(pos) : GoInside(inside, pos);
                case CasinoVisitAction.Abort:
                    Finish(_goo.isEnemyDead ? CasinoVisitEnd.Died : _goo.Captured ? CasinoVisitEnd.PickedUp : CasinoVisitEnd.TakeOff);
                    return false;
            }
            return false;
        }

        private void Begin(CasinoVisitPhase phase, string what)
        {
            _phase = phase;
            _failedHops = 0;
            _gamePos = null;
            _levelRefused.Clear(); _noCrossingLogged = false;
            _crossingFoot = null;
            _entryRetry = 0f; _restSpot = null; _restRetryAt = 0f;
            _hold = false;
            _nextPick = 0f;
            _leg = Leg.Door;
            _tourPos = null;
            _tourLastPos = null;
            _dwellEnd = 0f;
            _climbFailed = _stopLogged = false;
            _footSpot = null;
            _watchedId = null; _forceRepick = false; _pushedOut = false; ClearRefused(); _round.Reset(); _tourStalls = 0; _roomFor = null;
            Log(what + ".");
        }

        /// <summary>Checks before a visit starts: a door and a walk to it. None means go.</summary>
        private CasinoBlock CheckWayIn(Vector3 pos)
        {
            if (_goo.IsTooBig || CasinoWatch.Inside(pos)) return CasinoBlock.None;
            var door = CasinoWatch.Door();
            if (door == null) return CasinoBlock.NoDoor;
            var round = StartOfRound.Instance;
            if (_goo.CanJumpCasino(pos, door.Inside)) return CasinoBlock.None;
            if (round == null || !ProbedGround.Active(round)) return CasinoBlock.None;
            if (ProbedGround.TryPath(pos, door.Outside, out _)) return CasinoBlock.None;
            var path = new UnityEngine.AI.NavMeshPath();
            if (UnityEngine.AI.NavMesh.CalculatePath(pos, door.Outside, UnityEngine.AI.NavMesh.AllAreas, path)
                && path.status == UnityEngine.AI.NavMeshPathStatus.PathComplete) return CasinoBlock.None;
            return CasinoBlock.NoRoute;
        }

        private bool StopAtEntrance(Vector3 pos, CasinoBlock why)
        {
            _block = why;
            Begin(CasinoVisitPhase.AtEntrance, $"going to the entrance ({CasinoVisit.Why(false, why)})");
            return Entrance(pos);
        }

        // ---- The entrance ----

        private bool Entrance(Vector3 pos)
        {
            var door = CasinoWatch.Door();
            if (door == null) { Finish(CasinoVisitEnd.Unreachable); return false; }
            _phase = CasinoVisitPhase.AtEntrance;
            string why = CasinoVisit.Why(_goo.IsTooBig, _block);
            bool planFailed = _goo.PlanFailedHops >= CasinoVisit.MaxFailedHops;
            if (!_goo.IsTooBig)
            {
                _goal = SideRestSpot(door, pos, door.Outside, true) ?? door.Outside;
                _hold = Flat(pos, _goal) <= EntranceReach || planFailed;
                NoteStop(why, EntranceSpot.Landing, pos, false);
                if (_hold) FaceGame();
                else _goo.ScavGoal(_goal, false);
                return true;
            }
            // Too big: the landing in front of the columns when the body fits there and it can climb; else a set spot at the foot of the steps.
            var landing = GroundNear(door.Outside) ?? door.Outside;
            if (planFailed && !_climbFailed)
            {
                _climbFailed = true;
                _footSince = Time.time;
                Log("could not get up the steps; it stops at the foot of them.");
            }
            var side = SideRestSpot(door, pos, landing, false);
            if (side.HasValue) landing = side.Value;
            var kind = CasinoEntrance.Choose(side.HasValue && _goo.BodyFitsAt(landing), _climbFailed);
            var spot = landing;
            if (kind == EntranceSpot.FootOfSteps)
            {
                if (!_footSpot.HasValue)
                {
                    if (_footSince <= 0f) _footSince = Time.time;
                    _footSpot = CasinoEntrance.FindFoot((landing.x, landing.y, landing.z), (pos.x, pos.z), EquipmentDrop.BodyRadius(_goo),
                        p => ProbedGround.Sample(new Vector3(p.x, landing.y - 1.5f, p.z), 2.5f, out var g) ? g.y : GroundNear(new Vector3(p.x, landing.y, p.z))?.y,
                        out var f) ? new Vector3(f.x, f.y, f.z) : pos;
                    Log(_footSpot.Value == pos ? "no foot of the steps found; it stops where it is." : $"foot of the steps at ({_footSpot.Value.x:0.0}, {_footSpot.Value.y:0.0}, {_footSpot.Value.z:0.0}).");
                }
                // The foot spot never sits in the door lane or on the bag spot.
                var fs = _footSpot.Value;
                if (!SideClear(door, fs)) _footSpot = fs = ShiftOffLane(door, fs);
                spot = fs;
            }
            _goal = spot;
            bool arrived = CasinoEntrance.Arrived(Flat(pos, spot), pos.y - spot.y);
            bool shortOfSpot = !arrived && planFailed && _climbFailed && kind == EntranceSpot.FootOfSteps && Time.time - _footSince > 20f;
            _hold = arrived || shortOfSpot;
            if (_hold) { NoteStop(why, kind, pos, shortOfSpot); FaceGame(); }
            else _goo.ScavGoal(spot, false);
            return true;
        }

        private float LaneHalf(CasinoDoor door) => Mathf.Max(1f, door.Width / 2f);

        private bool SideClear(CasinoDoor door, Vector3 p)
        {
            float r = EquipmentDrop.BodyRadius(_goo);
            return CasinoEntrance.ClearOfLane((p.x, p.z), r, (door.Center.x, door.Center.z), (door.NormalX, door.NormalZ), LaneHalf(door))
                && BagSpots(door).TrueForAll(b => CasinoEntrance.ClearOfBag((p.x, p.z), r, b));
        }

        private Vector3 ShiftOffLane(CasinoDoor door, Vector3 p)
        {
            float r = EquipmentDrop.BodyRadius(_goo);
            float lx = -door.NormalZ, lz = door.NormalX;
            float side = ((p.x - door.Center.x) * lx + (p.z - door.Center.z) * lz) >= 0f ? 1f : -1f;
            float lat = (LaneHalf(door) + r + CasinoEntrance.LaneGap) * side;
            float cur = (p.x - door.Center.x) * lx + (p.z - door.Center.z) * lz;
            float shift = lat - cur;
            var q = new Vector3(p.x + lx * shift, p.y, p.z + lz * shift);
            return GroundNear(q) ?? q;
        }

        /// <summary>A rest spot beside the door lane, on the slime's side when the body fits there, else the other side. Null when neither fits.</summary>
        private Vector3? SideRestSpot(CasinoDoor door, Vector3 pos, Vector3 outsideGround, bool small)
        {
            float outward = Mathf.Max(1.5f, (door.Outside.x - door.Center.x) * door.NormalX + (door.Outside.z - door.Center.z) * door.NormalZ);
            float r = EquipmentDrop.BodyRadius(_goo);
            float lx = -door.NormalZ, lz = door.NormalX;
            int first = ((pos.x - door.Center.x) * lx + (pos.z - door.Center.z) * lz) >= 0f ? 1 : -1;
            for (int k = 0; k < 2; k++)
            {
                int sd = k == 0 ? first : -first;
                var xz = CasinoEntrance.SideRest((door.Center.x, door.Center.z), (door.NormalX, door.NormalZ), outward, LaneHalf(door), r, sd);
                var g = GroundNear(new Vector3(xz.x, outsideGround.y, xz.z));
                if (!g.HasValue || Mathf.Abs(g.Value.y - outsideGround.y) > CasinoEntrance.HeightTolerance) continue;
                if (small || _goo.BodyFitsAt(g.Value)) return g.Value;
            }
            return null;
        }

        /// <summary>"waiting at the entrance" is logged once, when the slime has really stopped.</summary>
        private void NoteStop(string why, EntranceSpot spot, Vector3 pos, bool shortOfSpot)
        {
            if (!_hold || _stopLogged) return;
            _stopLogged = true;
            Log(CasinoEntrance.WaitingLine(_goo.IsTooBig, why, spot, (pos.x, pos.y, pos.z), shortOfSpot) + ".");
        }

        // ---- The chips bag ----

        /// <summary>A too-big Casino Slime makes its chips bag once it has stopped at the entrance; the bag lands on the ground in front of the casino.</summary>
        private void ChipTick(bool landed, Vector3 pos)
        {
            if (!_goo.CasinoChipPending) return;
            if (_goo.isEnemyDead || !landed) return;
            bool arrived = _phase == CasinoVisitPhase.AtEntrance && _hold;
            float since = Time.time - _landedAt;
            var plan = CasinoEntrance.DecideChip(true, arrived, Active, since);
            if (plan == ChipPlan.Wait)
            {
                if (Time.time >= _chipWhyAt)
                {
                    _chipWhyAt = Time.time + 30f;
                    Log("no chips bag yet: " + CasinoEntrance.ChipWhyNot(Active, arrived, since) + ".");
                }
                return;
            }
            Vector3? landing = null, startOverride = null, fallback = null;
            var rule = ChipSpotRule.None;
            var door = CasinoWatch.Door();
            if (plan == ChipPlan.SpitAtEntrance && door != null)
            {
                if (_chipSince <= 0f) _chipSince = Time.time;
                if (Time.time < _chipRetryAt) return;
                _chipRetryAt = Time.time + 2f;
                if (!PickChipSpot(door, pos, Time.time - _chipSince >= ChipDoorPointSeconds, out var spot, out rule)) return;
                landing = spot;
                fallback = spot;
                var mouth = pos + Vector3.up * (0.8f * EquipmentDrop.BodyHeight(_goo));
                var rd = StartOfRound.Instance;
                int mask = rd != null ? rd.collidersAndRoomMask : Physics.DefaultRaycastLayers;
                if (Physics.Linecast(mouth, spot + Vector3.up * 0.3f, mask, QueryTriggerInteraction.Ignore))
                    startOverride = new Vector3(door.Center.x + door.NormalX * 1.2f, spot.y + 1.5f, door.Center.z + door.NormalZ * 1.2f); // fly in through the door
            }
            if (landing.HasValue) _bags.Add(landing.Value);
            if (landing.HasValue) Log($"making the chips bag at the entrance ({CasinoChipSpot.RuleName(rule)}): lands at ({landing.Value.x:0.0}, {landing.Value.y:0.0}, {landing.Value.z:0.0}).");
            else Log(plan == ChipPlan.SpitBeside ? $"no visit started in {CasinoEntrance.ChipFallbackSeconds:0} s: making the chips bag beside the slime." : "no casino door known: making the chips bag beside the slime.");
            _chipSince = 0f;
            CasinoChips.SpitFromRunner(_goo, landing, rule, startOverride, fallback);
        }

        /// <summary>Picks the chips bag spot: inside the door, else the top step; after the wait the door's inside point. Never the lower ground.</summary>
        private bool PickChipSpot(CasinoDoor door, Vector3 pos, bool giveUp, out Vector3 spot, out ChipSpotRule rule)
        {
            spot = default; rule = ChipSpotRule.None;
            var round = StartOfRound.Instance;
            int mask = round != null ? round.collidersAndRoomMaskAndDefault : Physics.DefaultRaycastLayers;
            var slimes = new List<(float x, float z, float r)>();
            foreach (var g in GooSpawner.Live)
                if (g != null && g.IsSpawned && !g.isEnemyDead) slimes.Add((g.transform.position.x, g.transform.position.z, EquipmentDrop.BodyRadius(g)));
            var taken = new List<(float x, float z, float r)>();
            foreach (var it in ItemSnapshot.Items)
            {
                if (it == null || !it.IsSpawned || it.isHeld || it.isHeldByEnemy) continue;
                var ip = it.transform.position;
                float idx = ip.x - door.Center.x, idz = ip.z - door.Center.z;
                if (idx * idx + idz * idz <= 64f) taken.Add((ip.x, ip.z, CasinoChipSpot.BagRadius));
            }
            foreach (var b in _bags) taken.Add((b.x, b.z, CasinoChipSpot.BagRadius));
            float doorFloorY = door.Inside.y;
            if (CasinoChips.Surface(door.Center.x, door.Center.z, door.Inside.y + 2.5f, out var dy) && Mathf.Abs(dy - door.Inside.y) <= 1f) doorFloorY = dy;
            float startY = doorFloorY + 2.5f;
            var cands = CasinoChipSpot.Candidates((door.Center.x, door.Center.z), (door.NormalX, door.NormalZ), door.Width, (pos.x, pos.z));
            var from = new Vector3(door.Center.x + door.NormalX * 1.0f, doorFloorY + 1f, door.Center.z + door.NormalZ * 1.0f);
            float? Ground(ChipCandidate c)
            {
                if (!CasinoChips.Surface(c.X, c.Z, startY, out float y)) return null;
                var p = new Vector3(c.X, y, c.Z);
                bool walk = UnityEngine.AI.NavMesh.SamplePosition(p, out _, 0.5f, UnityEngine.AI.NavMesh.AllAreas) || ProbedGround.Sample(p, 0.5f, out _);
                return walk ? y : (float?)null;
            }
            bool Accept(ChipCandidate c)
            {
                if (!CasinoChips.Surface(c.X, c.Z, startY, out float y)) return false;
                var p = new Vector3(c.X, y, c.Z);
                if (CasinoWatch.Inside(p) != (c.Rule == ChipSpotRule.Inside)) return false;
                if (Physics.CheckSphere(p + Vector3.up * 0.35f, 0.3f, mask, QueryTriggerInteraction.Ignore)) return false;
                return !Physics.Linecast(from, p + Vector3.up * 0.3f, mask, QueryTriggerInteraction.Ignore);
            }
            if (CasinoChipSpot.Choose(cands, Ground, doorFloorY, slimes, out var pick, out float py, out var tally, Accept, taken))
            {
                spot = new Vector3(pick.X, py, pick.Z); rule = pick.Rule;
            }
            else if (giveUp)
            {
                var slots = CasinoChipSpot.FallbackSlots((door.Inside.x, door.Inside.z), (door.NormalX, door.NormalZ), _bags.Count + taken.Count + 12);
                float? SlotGround((float x, float z) s) => CasinoChips.Surface(s.x, s.z, startY, out float sy) ? sy : (float?)null;
                int at = CasinoChipSpot.ChooseFallback(slots, SlotGround, doorFloorY, taken, _bags.Count, out float fy);
                spot = new Vector3(slots[at].x, SlotGround(slots[at]) ?? fy, slots[at].z); rule = ChipSpotRule.DoorPoint;
                Log($"chips bag fallback slot {at} after {tally}.");
            }
            else
            {
                if (Time.time >= _chipTallyAt) { _chipTallyAt = Time.time + 30f; Log($"no chips bag spot passes yet ({tally}); trying again."); }
                return false;
            }
            Log(CasinoChipSpot.LogLine(rule, (spot.x, spot.y, spot.z), CasinoChipSpot.NearestSlime((spot.x, spot.z), slimes), CasinoChipSpot.NearestItem((spot.x, spot.z), taken)) + ".");
            return true;
        }

        // ---- Inside ----

        private bool GoInside(List<PlayerControllerB> inside, Vector3 pos)
        {
            if (SlimeLaunch.IsLaunching(_goo.Sync)) return true;
            bool in_ = CasinoWatch.Inside(pos);
            if (_phase == CasinoVisitPhase.ToCasino && in_)
            {
                _phase = CasinoVisitPhase.Inside; _failedHops = 0;
                Log($"entered the casino at ({pos.x:0.0}, {pos.y:0.0}, {pos.z:0.0}).");
            }
            if (in_) { _lastInside = pos; _pushedOut = false; }
            if (!in_)
            {
                if (_phase == CasinoVisitPhase.Inside)
                {
                    _phase = CasinoVisitPhase.ToCasino; _leg = Leg.Door; _failedHops = 0;
                    Log($"not inside any more at ({pos.x:0.0}, {pos.y:0.0}, {pos.z:0.0}): {CasinoWatch.WhyNotInside(pos)}.");
                    if (_lastInside.HasValue && CasinoFloor.HopBack(Vector3.Distance(pos, _lastInside.Value)))
                    {
                        _pushedOut = true;
                        Log($"pushed out {Vector3.Distance(pos, _lastInside.Value):0.0} m from the floor at ({pos.x:0.0}, {pos.y:0.0}, {pos.z:0.0}); hopping back in.");
                    }
                    else Log($"carried or pushed out of the casino to ({pos.x:0.0}, {pos.y:0.0}, {pos.z:0.0}); going straight back in.");
                }
                if (_pushedOut && _lastInside.HasValue && _failedHops < CasinoVisit.MaxFailedHops)
                {
                    // Close to the floor: hop back to where it stood. No super jump.
                    _goo.CasinoJumpDoor = null;
                    _goal = _lastInside.Value;
                    _hold = false;
                    _goo.ScavGoal(_goal, false);
                    return true;
                }
                var door = CasinoWatch.Door();
                if (door == null) { _block = CasinoBlock.NoDoor; return StopAtEntrance(pos, CasinoBlock.NoDoor); }
                if (!_pushedOut && _goo.CanJumpCasino(pos, door.Inside))
                {
                    if (_goo.Hopping) return true;
                    EnterByJump(door, pos);
                    return true;
                }
                // The entrance step is always there: jump it at once, with no stall first.
                if (_phase == CasinoVisitPhase.ToCasino && _leg == Leg.Door && Time.time >= _stepJumpAt && !_goo.Hopping
                    && CasinoEntrance.JumpAtStep(Flat(pos, door.Outside), door.Outside.y - pos.y))
                {
                    _stepJumpAt = Time.time + 3f;
                    if (_goo.CasinoStepJump(StartOfRound.Instance, pos, door.Inside)) { Log("jumping the entrance step at once."); return true; }
                }
                if (_leg == Leg.Door && Flat(pos, door.Outside) <= DoorReach)
                {
                    // One slime at a time through the doorway.
                    if (!BusinessGooAI.DoorTurns.MayEnter("casino", Time.time)) { _hold = true; _goo.CasinoJumpDoor = null; return true; }
                    BusinessGooAI.DoorTurns.NoteEnter("casino", Time.time);
                    _leg = Leg.Doorway; _failedHops = 0; Log("at the door, going through.");
                }
                _goo.CasinoJumpDoor = _leg == Leg.Door && !_goo.IsTooBig && !_pushedOut
                    ? new DoorTarget("casino", "casino entrance", door.Outside, door.NormalX, door.NormalZ, Mathf.Max(1f, door.Width / 2f))
                    : (DoorTarget?)null;
                _goal = _leg == Leg.Door ? door.Outside : door.Inside;
                _hold = false;
                _goo.ScavGoal(_goal, false);
                return true;
            }
            if (_phase == CasinoVisitPhase.ToCasino) _phase = CasinoVisitPhase.Inside;
            var game = ChooseGame(inside, out var player);
            bool touring = false;
            _watchGame = game; // a chosen game counts as watched at once, also while the spot search fails
            if (game.HasValue) { _tourPos = null; _dwellEnd = 0f; _round.PlayerStarted(); }
            else if (_goo.Sync != null && CasinoAudienceHost.PausedFor(_goo.Sync.NetworkObjectId) is CasinoSession paused)
            {
                // A round runs in sight: stand still and face it until the result, so the watching pose shows.
                _hold = true;
                _goalSince = Time.time;
                _watchGame = paused.Pos;
                FaceGame(paused.Pos);
                return true;
            }
            else
            {
                // Nobody plays: walk from game to game and stay a while at each, so the visit can be seen.
                game = TourGame(pos);
                touring = game.HasValue;
            }
            if (!game.HasValue)
            {
                // No game to watch: rest 3 m inside the door, off the door lane and the chips bag spot, never in the doorway.
                _gamePos = null;
                RestStep(pos);
                FaceGame();
                return true;
            }
            ExpireRefused(pos);
            bool reacting = _goo.Sync != null && Time.time < _goo.Sync.CasinoReactUntil;
            if (player != null && _gamePos.HasValue && Time.time >= _nextBackOff)
            {
                var pp = player.transform.position;
                var gp = (game.Value.x, game.Value.z);
                float myRb = EquipmentDrop.BodyRadius(_goo);
                bool atSpot = Flat(pos, _goal) <= SpotReach;
                if ((atSpot && CasinoSpot.NeedsBackOff((pos.x, pos.z), myRb, (pp.x, pp.z), gp)) || CasinoSpot.NeedsBackOff((_goal.x, _goal.z), myRb, (pp.x, pp.z), gp))
                {
                    _nextBackOff = Time.time + BackOffGapSeconds;
                    _forceRepick = true;
                    _nextPick = 0f;
                    Log($"backing off: player {Flat(pos, pp):0.0} m away.");
                }
            }
            bool newGame = _forceRepick || !_gamePos.HasValue || Vector3.Distance(_gamePos.Value, game.Value) > 1f;
            if (newGame && reacting && !_forceRepick && _gamePos.HasValue) newGame = false; // finish the dance or flinch on the spot
            if (newGame && Time.time >= _nextPick)
            {
                _nextPick = Time.time + PickGapSeconds;
                bool forced = _forceRepick;
                _forceRepick = false;
                bool atOnce = _assignedKey != null && !forced && CasinoAudience.WatchesAtOnce(Flat(pos, game.Value));
                if (atOnce)
                {
                    // Already beside the game: it watches from here, with no walk and no spot search.
                    _gamePos = game.Value;
                    _restSpot = null;
                    _goal = pos;
                    _goalSince = Time.time;
                    _hold = true;
                    _nextFace = 0f;
                    Log($"already at the game at ({game.Value.x:0.0}, {game.Value.z:0.0}), {Flat(pos, game.Value):0.0} m: watching from here.");
                }
                else if (PickSpot(game.Value, player, touring, out var spot, out string line))
                {
                    _gamePos = game.Value;
                    _restSpot = null;
                    _goal = spot;
                    _goalSince = Time.time;
                    _sightTried = false;
                    _hold = false;
                    _nextFace = 0f;
                    Log(line);
                }
                else if (_searchCut)
                {
                    // The 4 ms turn ended before any point was checked. That is no verdict on the game: look again at the next interval.
                    _nextPick = 0f;
                    if (Time.time - _cutLogAt >= 5f) { _cutLogAt = Time.time; Log($"search cut by the 4 ms turn at the game at ({game.Value.x:0.0}, {game.Value.z:0.0}); retrying."); }
                }
                else if (touring)
                {
                    Log(line);
                    FailTourGame(TourEnd.NoFreeSpot); // no free spot at this game: take another
                }
                else if (_assignedKey != null && _goo.Sync != null)
                {
                    // Sent to this game, but no spot: the slot goes to the next nearest slime.
                    Log(line + "; giving the slot to the next slime.");
                    CasinoAudienceHost.Refuse(_goo.Sync.NetworkObjectId, _assignedKey);
                    _gamePos = null; _assignedKey = null; _hold = true;
                }
                else if (_gamePos == null || forced)
                {
                    _gamePos = game.Value; // no free spot: watch from here (not from the doorway), and look again later
                    _goal = pos;
                    _hold = true;
                    Log(line + "; watching from here.");
                    var restDoor = CasinoWatch.Door();
                    if (restDoor != null && !RestOk(pos) && PickRestSpot(restDoor, pos) is Vector3 away) { _goal = away; _hold = false; }
                }
            }
            if (!_gamePos.HasValue) { _hold = true; return true; }
            if (touring && !_hold && _dwellEnd <= 0f && Time.time - _goalSince >= CasinoTour.ReachSeconds)
            {
                FailTourGame(TourEnd.NotReached);
                return true;
            }
            bool onLevel = !CasinoLevel.NeedsChange(pos.y, _goal.y);
            if ((Flat(pos, _goal) <= SpotReach && onLevel) || (reacting && !_forceRepick)) _hold = true;
            else
            {
                _hold = false;
                if (player != null && !touring && !_sightTried && Time.time - _goalSince >= CasinoSight.FallbackSeconds && SightFallback(pos, game.Value, player, ref _goal))
                    _goalSince = Time.time;
                if (!LevelStep(pos)) _goo.ScavGoal(_goal, false);
            }
            if (_hold && touring && _dwellEnd <= 0f)
            {
                _round.Reached();
                float dwell = CasinoTour.Dwell(_rng.NextDouble());
                _dwellEnd = Time.time + dwell;
                Log($"at a game at ({game.Value.x:0.0}, {game.Value.z:0.0}) for {dwell:0} s.");
            }
            if (_hold) FaceGame();
            return true;
        }

        private static List<LevelCrossing> ReadCrossings(Vector3 pos)
        {
            if (_crossings != null) return _crossings;
            var cells = ReadFloorCells(pos);
            if (cells.Count == 0) return new List<LevelCrossing>();
            var watch = System.Diagnostics.Stopwatch.StartNew();
            var all = CasinoLevel.Crossings(cells);
            _crossings = new List<LevelCrossing>();
            var lineMask = StartOfRound.Instance != null ? StartOfRound.Instance.collidersAndRoomMaskAndDefault : Physics.DefaultRaycastLayers;
            foreach (var c in all)
            {
                // The railing between the two cells blocks the crossing: look along it, 0.5 m above the higher floor.
                float y = Mathf.Max(c.Low.y, c.High.y) + 0.5f;
                if (Physics.Linecast(new Vector3(c.Low.x, y, c.Low.z), new Vector3(c.High.x, y, c.High.z), lineMask, QueryTriggerInteraction.Ignore)) continue;
                _crossings.Add(c);
            }
            Log($"floor read: {cells.Count} cells, {_crossings.Count} of {all.Count} level crossings clear of the railing ({watch.Elapsed.TotalMilliseconds:0.0} ms).");
            return _crossings;
        }

        /// <summary>
        /// The goal is on another level. Walk to the foot of the best crossing, then jump to its top. True when this handled the tick.
        /// False when no crossing exists: the slime walks as before, and the 15 s sight fallback applies.
        /// </summary>
        private bool LevelStep(Vector3 pos)
        {
            _crossingFoot = null;
            if (!CasinoLevel.NeedsChange(pos.y, _goal.y)) return false;
            var crossings = ReadCrossings(pos);
            int pick = CasinoLevel.Choose(crossings, (pos.x, pos.y, pos.z), (_goal.x, _goal.y, _goal.z), _levelRefused,
                _stalls, EquipmentDrop.BodyRadius(_goo));
            if (pick < 0)
            {
                if (!_noCrossingLogged) { _noCrossingLogged = true; Log($"no level crossing to the goal level ({crossings.Count} crossings, {_levelRefused.Count} refused)."); }
                return false;
            }
            bool up = _goal.y > pos.y;
            var c = crossings[pick];
            var foot = up ? c.Low : c.High;
            var top = up ? c.High : c.Low;
            var footV = new Vector3(foot.x, foot.y, foot.z);
            if (Flat(pos, footV) > CasinoLevel.JumpFromMeters)
            {
                _crossingFoot = footV;
                _goo.ScavGoal(footV, false);
                return true;
            }
            // Stay at the foot between attempts. The previous walk goal can still point across the railing.
            _hold = true;
            if (_goo.Hopping || Time.time < _levelJumpAt) return true;
            _goo.ScavHalt();
            _levelJumpAt = Time.time + 1.5f;
            var topV = new Vector3(top.x, top.y, top.z);
            if (_goo.CasinoLevelJump(StartOfRound.Instance, pos, footV, topV, out string why))
                Log(CasinoLevel.UsedLine((pos.x, pos.y, pos.z), top, Mathf.Abs(c.Rise), pick, crossings.Count));
            else
            {
                _levelRefused.Add(pick);
                Log($"level crossing {pick + 1} of {crossings.Count} refused ({why}).");
            }
            return true;
        }

        /// <summary>
        /// The game cannot be reached in 15 s: watch from the nearest point on the slime's own level with a line of sight to it.
        /// The railing above or below counts when the sight line passes over it. Sets the goal and returns true when it found one.
        /// </summary>
        private bool SightFallback(Vector3 pos, Vector3 game, PlayerControllerB player, ref Vector3 goal)
        {
            _sightTried = true;
            var watch = System.Diagnostics.Stopwatch.StartNew();
            float myR = EquipmentDrop.BodyRadius(_goo);
            float gameR = GameRadius(game);
            var others = OtherSlimes();
            var mask = StartOfRound.Instance != null ? StartOfRound.Instance.collidersAndRoomMaskAndDefault : Physics.DefaultRaycastLayers;
            float meters = GoodForBusinessPlugin.ModConfig.CasinoWatchMeters.Value;
            var cands = new List<SightCand>();
            var ground = new List<Vector3>();
            var pp = player.transform.position;
            var playerXZ = (pp.x, pp.z);
            void Try(float x, float z)
            {
                if (DriveDeadline.Expired || StalledRoute(x, z)) return;
                float dg = Mathf.Sqrt((x - game.x) * (x - game.x) + (z - game.z) * (z - game.z));
                if (dg - gameR - myR < CasinoSpot.MinFromGameEdge) return;
                if (CasinoSpot.InCone(playerXZ, (game.x, game.z), (x, z))) return;
                foreach (var o in others) if (Mathf.Sqrt((o.x - x) * (o.x - x) + (o.z - z) * (o.z - z)) < o.r + myR + LaunchSpots.ApartExtra) return;
                var gp = FloorAt(new Vector3(x, pos.y, z), pos.y);
                if (!gp.HasValue || !CasinoFloor.Accept(pos.y, gp.Value.y, CasinoWatch.Inside(gp.Value)) || !CasinoBodyFits(gp.Value, out _)) return;
                var from = gp.Value + Vector3.up * (0.5f + myR);
                var to = new Vector3(game.x, game.y + 1f, game.z);
                var dir = to - from;
                float len = dir.magnitude;
                bool sight = len < 0.1f || !Physics.Linecast(from, from + dir / len * Mathf.Max(0.1f, len - gameR - 0.2f), mask, QueryTriggerInteraction.Ignore);
                cands.Add(new SightCand(x, z, dg, sight));
                ground.Add(gp.Value);
            }
            for (float r = 2f; r <= Mathf.Max(3f, meters); r += 1.5f)
                for (int i = 0; i < 16; i++)
                {
                    float a = i * 22.5f * Mathf.Deg2Rad;
                    Try(game.x + Mathf.Sin(a) * r, game.z + Mathf.Cos(a) * r);
                }
            // Along the line from the slime to the game.
            float lineLen = Flat(pos, game);
            for (float d = 1.5f; d < lineLen; d += 1.5f)
                Try(pos.x + (game.x - pos.x) / lineLen * d, pos.z + (game.z - pos.z) / lineLen * d);
            int pick = CasinoSight.Choose(cands, meters);
            if (pick < 0) { Log($"no sight spot after {CasinoSight.FallbackSeconds:0} s ({cands.Count} points on this level); keeps walking."); return false; }
            goal = ground[pick];
            Log($"watching {player.playerUsername} from a sight spot ({goal.x:0.0}, {goal.y:0.0}, {goal.z:0.0}) after {CasinoSight.FallbackSeconds:0} s: {cands[pick].FromGame:0.0} m from the game, sight yes ({watch.Elapsed.TotalMilliseconds:0.0} ms).");
            return true;
        }

        /// <summary>Called by the slime when its walk to the spot stalls inside the casino: refuse the goal and pick another spot.</summary>
        internal bool OnStalled(Vector3 pos)
        {
            var toward = _crossingFoot ?? _goal;
            _stalls.Note((pos.x, pos.z), (toward.x, toward.z));
            _crossingFoot = null;
            _restSpot = null;
            _refused.Add((_goal.x, _goal.z));
            _refusedAt.Add((Time.time, pos.x, pos.z));
            _forceRepick = true;
            _nextPick = 0f;
            Log($"stalled at ({pos.x:0.0}, {pos.z:0.0}); picking another spot.");
            if (_tourPos.HasValue && ++_tourStalls >= 2) FailTourGame(TourEnd.Stalled);
            return true;
        }

        private bool StalledRoute(float x, float z)
        {
            var from = _goo.transform.position;
            return _stalls.RoutesThrough((from.x, from.z), (x, z), EquipmentDrop.BodyRadius(_goo));
        }

        private void ClearRefused() { _refused.Clear(); _refusedAt.Clear(); }

        /// <summary>Drop the refusals that ran out: older than 30 s, or the slime has moved on.</summary>
        private void ExpireRefused(Vector3 pos)
        {
            for (int i = _refusedAt.Count - 1; i >= 0; i--)
            {
                var r = _refusedAt[i];
                float moved = Mathf.Sqrt((pos.x - r.px) * (pos.x - r.px) + (pos.z - r.pz) * (pos.z - r.pz));
                if (!CasinoSpot.RefusalLive(Time.time - r.t, moved)) { _refused.RemoveAt(i); _refusedAt.RemoveAt(i); }
            }
        }

        /// <summary>The tour game cannot be used: keep it out of this round and choose again.</summary>
        private void FailTourGame(TourEnd why)
        {
            if (_tourPos.HasValue) _round.Fail((_tourPos.Value.x, _tourPos.Value.z), why);
            _tourPos = null; _gamePos = null; _dwellEnd = 0f; _tourStalls = 0; _forceRepick = false;
            _hold = true;
        }

        /// <summary>The game the tour is at. Stays while the slime waits there; after the wait, the next game inside the building.</summary>
        private readonly HashSet<string> _tourSkipped = new HashSet<string>();

        private Vector3? TourGame(Vector3 pos)
        {
            if (_tourPos.HasValue && (_dwellEnd <= 0f || Time.time < _dwellEnd)) return _tourPos;
            if (_tourPos.HasValue) _round.DwellOver();
            var list = new List<(float x, float z)>();
            var spots = new List<Vector3>();
            foreach (var g in CasinoWatch.Games())
            {
                if (g.Watch || CasinoWatch.Inside(g.Pos)) { list.Add((g.Pos.x, g.Pos.z)); spots.Add(g.Pos); }
                else if (_tourSkipped.Add(g.Name)) Log($"touring: {g.Name} at ({g.Pos.x:0.0}, {g.Pos.y:0.0}, {g.Pos.z:0.0}) is not inside the casino: {CasinoWatch.WhyNotInside(g.Pos)}.");
            }
            if (list.Count == 0) return null;
            var claimed = new HashSet<(float x, float z)>();
            foreach (var slime in GooSpawner.Live)
            {
                if (slime == null || slime == _goo || slime.isEnemyDead || slime.Casino == null || !slime.Casino.Active) continue;
                var game = slime.Casino._tourPos ?? slime.Casino._gamePos;
                if (game.HasValue) claimed.Add((game.Value.x, game.Value.z));
            }
            int last = -1;
            if (_tourLastPos.HasValue)
                for (int i = 0; i < spots.Count; i++) if (Flat(spots[i], _tourLastPos.Value) < 1f) { last = i; break; }
            int next = _round.Choose(list, last, (pos.x, pos.z), Time.time, _rng, out string? line, claimed);
            if (line != null) Log(line);
            if (_round.TakeRetry()) ClearRefused();
            if (next < 0) { _tourPos = null; return null; }
            _tourPos = _tourLastPos = spots[next];
            _dwellEnd = 0f; _tourStalls = 0;
            return _tourPos;
        }

        private void FaceGame(Vector3? at = null)
        {
            if (Time.time < _nextFace) return;
            _nextFace = Time.time + FaceRefreshSeconds;
            var point = at ?? _gamePos;
            if (!point.HasValue)
            {
                var b = CasinoWatch.Bounds;
                if (b.HasValue) point = b.Value.center;
            }
            if (point.HasValue) _goo.Sync?.HostCasinoFace(point.Value, FaceRefreshSeconds + 5f);
        }

        /// <summary>
        /// The game this slime was sent to (CasinoAudienceHost), with the player who plays it. Null when no session wants this slime: it tours.
        /// The slime stays sent to the game between rounds until the session ends (20 s with no round).
        /// </summary>
        private Vector3? ChooseGame(List<PlayerControllerB> inside, out PlayerControllerB? who)
        {
            who = null;
            var session = _goo.Sync != null ? CasinoAudienceHost.AssignedTo(_goo.Sync.NetworkObjectId) : null;
            if (session == null)
            {
                if (_watchedId.HasValue || _assignedKey != null) { Log("no player plays near a game; touring."); _gamePos = null; }
                _watchedId = null; _assignedKey = null;
                return null;
            }
            if (session.Player.HasValue)
                foreach (var p in inside) if (p.actualClientId == session.Player.Value) { who = p; break; }
            if (_assignedKey != session.Key || _watchedId != session.Player)
            {
                _assignedKey = session.Key;
                _watchedId = session.Player;
                _gamePos = null; // a new game: pick a spot at once
                ClearRefused();
            }
            return session.Pos;
        }
        private string? _assignedKey;
        private float _cutLogAt;
        private bool _searchCut, _fallbackCut;

        private static float GameRadius(Vector3 game)
        {
            if (!CasinoWatch.NearestGame(game, 1f, out var g, out _) || g.Root == null) return 0.5f;
            Bounds? b = null;
            foreach (var r in g.Root.GetComponentsInChildren<Renderer>(false))
            {
                if (r == null || !r.enabled) continue;
                if (b.HasValue) { var x = b.Value; x.Encapsulate(r.bounds); b = x; } else b = r.bounds;
            }
            if (!b.HasValue) return 0.5f;
            return Mathf.Clamp(Mathf.Max(b.Value.extents.x, b.Value.extents.z), 0.5f, 2f);
        }

        internal static bool Occupied(BusinessGooAI self, Vector3 land, float radius)
        {
            foreach (var g in GooSpawner.Live)
                if (g != null && g != self && g.IsSpawned && !g.isEnemyDead &&
                    Flat(g.transform.position, land) < radius + EquipmentDrop.BodyRadius(g)) return true;
            return false;
        }

        private List<(float x, float z, float r)> OtherSlimes()
        {
            var others = new List<(float x, float z, float r)>();
            foreach (var s in SlimeNetworkSync.All)
            {
                if (s == null || s == _goo.Sync || s.SlimeKind != SlimeType.Casino || !s.Grown.Value) continue;
                var other = s.GetComponent<BusinessGooAI>();
                float radius = EquipmentDrop.BodyRadius(other != null ? other : _goo);
                others.Add((s.transform.position.x, s.transform.position.z, radius));
                if (other == null || other.Casino == null || !other.Casino.Active || other.Casino._phase != CasinoVisitPhase.Inside) continue;
                var op = other.Casino.RestSpot ?? other.Casino.Goal;
                others.Add((op.x, op.z, radius));
            }
            return others;
        }

        private bool PickSpot(Vector3 game, PlayerControllerB? player, bool touring, out Vector3 spot, out string line)
        {
            spot = default;
            line = "";
            _searchCut = false;
            var watch = System.Diagnostics.Stopwatch.StartNew();
            float myR = EquipmentDrop.BodyRadius(_goo);
            float gameR = GameRadius(game);
            var others = OtherSlimes();
            foreach (var r in _refused) others.Add((r.x, r.z, myR));
            string who = player != null ? player.playerUsername : "nobody";
            if (touring || player == null) return PickTourSpot(game, gameR, others, myR, out spot, out line);

            var pp = player.transform.position;
            var playerXZ = (pp.x, pp.z);
            var gameXZ = (game.x, game.z, gameR);
            // A game in a room too small for the body is watched from the hall in front of its doorway.
            var room = ReadRoom(game);
            if (room != null && room.HasOpening && CasinoRoom.TooSmall(room.RoomRadius, room.OpeningWidth, myR))
            {
                int taken = others.Count + 1;
                var doorSpots = CasinoRoom.DoorSpots(room.Threshold, room.Out, room.OpeningWidth, myR, Math.Max(3, taken));
                foreach (var ds in doorSpots)
                {
                    bool free = true;
                    foreach (var o in others) if (Mathf.Sqrt((o.x - ds.x) * (o.x - ds.x) + (o.z - ds.z) * (o.z - ds.z)) < o.r + myR + LaunchSpots.ApartExtra) { free = false; break; }
                    if (!free || StalledRoute(ds.x, ds.z)) continue;
                    var gp = FloorAt(new Vector3(ds.x, pp.y, ds.z), pp.y);
                    if (!gp.HasValue || !CasinoWatch.Inside(gp.Value) || !CasinoBodyFits(gp.Value, out _)) continue;
                    spot = gp.Value;
                    line = $"small room: watching from the doorway at ({spot.x:0.0}, {spot.y:0.0}, {spot.z:0.0}), {Mathf.Sqrt((ds.x - room.Threshold.x) * (ds.x - room.Threshold.x) + (ds.z - room.Threshold.z) * (ds.z - room.Threshold.z)):0.0} m back, opening {room.OpeningWidth:0.0} m (search {watch.Elapsed.TotalMilliseconds:0.0} ms)";
                    return true;
                }
                // No doorway spot is free: fall through to the player ring.
            }

            var cands = new List<CasinoSpot.Cand>();
            var ground = new Dictionary<(float, float), Vector3>();
            float watchDist = GoodForBusinessPlugin.ModConfig.CasinoWatchDistance.Value;
            int probed = 0;
            var why = new SpotRefusals();
            var mask = StartOfRound.Instance != null ? StartOfRound.Instance.collidersAndRoomMaskAndDefault : Physics.DefaultRaycastLayers;
            foreach (var c in CasinoSpot.CandidatesAroundPlayer(playerXZ))
            {
                // Cheap rules first, so the physics checks run only for points that can win.
                if (CasinoSpot.InCone(playerXZ, (game.x, game.z), c)) { why.Cone++; continue; }
                if (Mathf.Sqrt((c.x - game.x) * (c.x - game.x) + (c.z - game.z) * (c.z - game.z)) - gameR - myR < CasinoSpot.MinFromGameEdge) { why.NearGame++; continue; }
                if (DriveDeadline.Expired) break; // spread nothing over frames: stop and use what we have
                probed++;
                if (StalledRoute(c.x, c.z)) { why.Stalled++; continue; }
                if (!CheckGround(_goo, c.x, c.z, pp.y, why, out var gpv)) continue;
                var gp = (Vector3?)gpv;
                var from = gp.Value + Vector3.up * 0.5f;
                var to = new Vector3(game.x, gp.Value.y + 0.5f, game.z);
                var dir = to - from;
                float len = dir.magnitude;
                bool sight = len < 0.1f || !Physics.Linecast(from, from + dir / len * Mathf.Max(0.1f, len - gameR - 0.2f), mask, QueryTriggerInteraction.Ignore);
                cands.Add(new CasinoSpot.Cand(c.x, c.z, sight));
                ground[(c.x, c.z)] = gp.Value;
            }
            var res = CasinoSpot.PickNearPlayer(playerXZ, gameXZ, cands, others, myR, watchDist, new System.Random());
            double ms = watch.Elapsed.TotalMilliseconds;
            if (!res.Found)
            {
                if (FallbackSpot(game, gameR, playerXZ, pp, others, myR, out var fb, out string fbLine))
                {
                    spot = fb;
                    line = $"no ring spot for {who} at ({game.x:0.0}, {game.z:0.0}) ({res.RefusalText()}, {cands.Count} of {probed} points on the floor; refused: {why.Text()}{BlockerSuffix(why)}); {fbLine} (search {watch.Elapsed.TotalMilliseconds:0.0} ms)";
                    return true;
                }
                _searchCut = CasinoSpot.CutBeforeAnyPoint(probed, DriveDeadline.Expired) && _fallbackCut;
                line = $"no watch spot for {who} at ({game.x:0.0}, {game.z:0.0}): {res.RefusalText()}, {cands.Count} of {probed} points on the floor; refused: {why.Text()}{BlockerSuffix(why)}; {fbLine} (search {ms:0.0} ms)";
                return false;
            }
            spot = ground[res.Spot];
            var dp = Mathf.Sqrt((spot.x - pp.x) * (spot.x - pp.x) + (spot.z - pp.z) * (spot.z - pp.z));
            var dg = Mathf.Sqrt((spot.x - game.x) * (spot.x - game.x) + (spot.z - game.z) * (spot.z - game.z));
            string refused = res.RefusalText();
            line = $"watching {who} at a game at ({game.x:0.0}, {game.z:0.0}): spot ({spot.x:0.0}, {spot.z:0.0}), {dp:0.0} m from the player, {dg:0.0} m from the game"
                + (res.Fallback ? $" (fallback, ring full: {refused})" : res.Behind ? ", behind" : ", beside")
                + (!res.Fallback && refused != "none" ? $"; refused: {refused}" : "") + $" (search {ms:0.0} ms, {probed} points)";
            return true;
        }

        private static string BlockerSuffix(SpotRefusals why) { string t = why.BlockerText(); return t.Length == 0 ? "" : "; blockers: " + t; }

        /// <summary>The floor under a game: the nearest floor cell within 2.5 m that is closest in height, else the game's own height.</summary>
        private float FloorYOf(Vector3 game, Vector3 pos)
        {
            var cells = ReadFloorCells(pos);
            float best = game.y, bestDy = float.MaxValue;
            foreach (var c in cells)
            {
                float dx = c.x - game.x, dz = c.z - game.z;
                if (dx * dx + dz * dz > 6.25f) continue;
                float dy = Mathf.Abs(c.y - game.y);
                if (dy < bestDy) { bestDy = dy; best = c.y; }
            }
            return best;
        }

        private bool PickTourSpot(Vector3 game, float gameR, List<(float x, float z, float r)> others, float myR, out Vector3 spot, out string line)
        {
            spot = default;
            var g2 = (game.x, game.z);
            (float x, float z)? interact = null;
            var interactPos = NearestInteract(game, game);
            if (interactPos.HasValue) interact = (interactPos.Value.x, interactPos.Value.z);
            var cands = new List<(float x, float z)>();
            var ground = new Dictionary<(float, float), Vector3>();
            var why = new SpotRefusals();
            float floorY = FloorYOf(game, _lastInside ?? game);
            float lo = CasinoSpot.MinEdgeDistance(gameR, myR);
            foreach (var c in CasinoSpot.WatchRings(g2, gameR, myR))
            {
                if (DriveDeadline.Expired) break;
                if (Mathf.Sqrt((c.x - game.x) * (c.x - game.x) + (c.z - game.z) * (c.z - game.z)) - gameR - myR < CasinoSpot.MinFromGameEdge) { why.NearGame++; continue; }
                why.Checked++;
                if (StalledRoute(c.x, c.z)) { why.Stalled++; continue; }
                if (!CheckGround(_goo, c.x, c.z, floorY, why, out var gp)) continue;
                cands.Add((c.x, c.z));
                ground[(c.x, c.z)] = gp;
            }
            string tail = $"{cands.Count} of {why.Checked} points on the floor; {CasinoSpot.RingText(gameR, myR)}; refused: {why.Text()}{BlockerSuffix(why)}; {others.Count} other bodies";
            if (CasinoSpot.Pick(g2, interact, null, cands, others, myR, lo, lo + CasinoSpot.RingSpanMeters, new System.Random(), out var pick, out _))
            {
                spot = ground[pick];
                line = $"touring: watching a game at ({game.x:0.0}, {game.z:0.0}), spot ({spot.x:0.0}, {spot.z:0.0}), {Mathf.Sqrt((spot.x - game.x) * (spot.x - game.x) + (spot.z - game.z) * (spot.z - game.z)):0.0} m from the game";
                return true;
            }
            if (FallbackSpot(game, gameR, g2, game, others, myR, out var fb, out string fbLine, floorY))
            {
                spot = fb;
                line = $"touring: no ring spot at the game at ({game.x:0.0}, {game.z:0.0}) ({tail}); {fbLine}";
                return true;
            }
            _searchCut = CasinoSpot.CutBeforeAnyPoint(why.Checked, DriveDeadline.Expired) && _fallbackCut;
            line = $"no free spot at the game at ({game.x:0.0}, {game.z:0.0}): {tail}; {fbLine}";
            return false;
        }

        /// <summary>
        /// The last resort for a watch spot: the nearest floor cell of the casino at or beyond the minimum distance from the centre (the game, or
        /// the player) with room for the body and a clear line to the game or the player. Budget 40 cells or 8 ms.
        /// </summary>
        private bool FallbackSpot(Vector3 game, float gameR, (float x, float z) center, Vector3 centerPos, List<(float x, float z, float r)> others, float myR,
            out Vector3 spot, out string line, float? floorY = null)
        {
            spot = default;
            _fallbackCut = false;
            var watch = System.Diagnostics.Stopwatch.StartNew();
            var cells = ReadFloorCells(centerPos);
            bool forPlayer = Mathf.Abs(center.x - game.x) > 0.01f || Mathf.Abs(center.z - game.z) > 0.01f;
            float level = floorY ?? centerPos.y;
            var order = CasinoSpot.Fallback(cells, center, forPlayer ? 0f : gameR, myR, others, 400);
            var mask = StartOfRound.Instance != null ? StartOfRound.Instance.collidersAndRoomMaskAndDefault : Physics.DefaultRaycastLayers;
            int checkedCells = 0, noRoom = 0, noSight = 0, otherLevel = 0, stalled = 0;
            foreach (var c in order)
            {
                if (checkedCells >= 40 || DriveDeadline.Expired) break;
                if (!CasinoFloor.Accept(level, c.y, true)) { otherLevel++; continue; }
                var g = new Vector3(c.x, c.y, c.z);
                if (forPlayer && CasinoSpot.NeedsBackOff((c.x, c.z), myR, center, (game.x, game.z))) continue;
                if (StalledRoute(c.x, c.z)) { stalled++; continue; }
                checkedCells++;
                if (!CasinoBodyFits(g, out _)) { noRoom++; continue; }
                var from = g + Vector3.up * 1.2f;
                bool seesGame = !Physics.Linecast(from, new Vector3(game.x, game.y + 1f, game.z), mask, QueryTriggerInteraction.Ignore);
                bool seesPlayer = forPlayer && !Physics.Linecast(from, centerPos + Vector3.up * 1.2f, mask, QueryTriggerInteraction.Ignore);
                if (!seesGame && !seesPlayer) { noSight++; continue; }
                spot = g;
                line = $"fallback: floor cell ({g.x:0.0}, {g.z:0.0}), {Flat(g, centerPos):0.0} m from the {(forPlayer ? "player" : "game")}, sight to the {(seesGame ? "game" : "player")} ({checkedCells} cells checked)";
                return true;
            }
            _fallbackCut = CasinoSpot.CutBeforeAnyPoint(checkedCells, DriveDeadline.Expired);
            line = $"fallback: none of {cells.Count} floor cells ({order.Count} in reach, {checkedCells} checked: {noRoom} no room, {noSight} no sight, {otherLevel} other level, {stalled} stalled route)";
            return false;
        }

        // ---- Resting ----

        /// <summary>True when a body at pos may rest: 3 m inside, off the lane, off the bag spot.</summary>
        private bool RestOk(Vector3 pos)
        {
            var door = CasinoWatch.Door();
            if (door == null) return true;
            return CasinoRest.Qualifies((pos.x, pos.z), EquipmentDrop.BodyRadius(_goo), (door.Center.x, door.Center.z), (door.NormalX, door.NormalZ), LaneHalf(door),
                BagSpots(door), null!);
        }

        /// <summary>No game to watch: walk to a rest spot and wait there. Never rests in the doorway.</summary>
        private void RestStep(Vector3 pos)
        {
            var door = CasinoWatch.Door();
            if (door == null) { _goal = pos; _hold = true; return; }
            if (!_restSpot.HasValue && Time.time >= _restRetryAt)
            {
                _restRetryAt = Time.time + 10f;
                _restSpot = PickRestSpot(door, pos);
            }
            if (!_restSpot.HasValue)
            {
                _goal = pos; _hold = true; // no spot passes: stay, and look again in 10 s
                return;
            }
            _goal = _restSpot.Value;
            bool onLevel = !CasinoLevel.NeedsChange(pos.y, _goal.y);
            if (Flat(pos, _goal) <= SpotReach && onLevel) { _hold = true; return; }
            _hold = false;
            if (!LevelStep(pos)) _goo.ScavGoal(_goal, false);
        }

        private Vector3? PickRestSpot(CasinoDoor door, Vector3 pos)
        {
            float myR = EquipmentDrop.BodyRadius(_goo);
            var cells = ReadFloorCells(pos);
            var others = OtherSlimes();
            foreach (var r in _refused) others.Add((r.x, r.z, myR));
            var order = CasinoRest.Order(cells, (door.Center.x, door.Center.z), (door.NormalX, door.NormalZ), LaneHalf(door), BagSpots(door), myR, others, (pos.x, pos.z));
            var watch = System.Diagnostics.Stopwatch.StartNew();
            int checkedCells = 0;
            foreach (int pass in new[] { 0, 1 })
                foreach (var c in order)
                {
                    bool same = CasinoFloor.Accept(pos.y, c.y, true);
                    if ((pass == 0) != same) continue;
                    if (StalledRoute(c.x, c.z)) continue;
                    if (++checkedCells > 40 || DriveDeadline.Expired) break;
                    var g = new Vector3(c.x, c.y, c.z);
                    if (!CasinoWatch.Inside(g) || !CasinoBodyFits(g, out _)) continue;
                    Log(CasinoRest.Line((g.x, g.z), (door.Center.x, door.Center.z), (door.NormalX, door.NormalZ), LaneHalf(door)) + $" ({order.Count} cells qualify, {watch.Elapsed.TotalMilliseconds:0.0} ms).");
                    return g;
                }
            Log($"no rest spot: {cells.Count} floor cells, {order.Count} qualify, {checkedCells} checked; staying at ({pos.x:0.0}, {pos.z:0.0}).");
            return null;
        }

        // ---- Floor and body ----

        private static readonly RaycastHit[] RayBuffer = new RaycastHit[24];

        /// <summary>The casino body test: the real door-size radius, no extra clearance, narrow props ignored. Other slimes count by position.</summary>
        private bool CasinoBodyFits(Vector3 ground, out Collider? blocker)
            => !BuildingProbe.CasinoBlocked(ground, EquipmentDrop.BodyRadius(_goo), _goo.transform, out blocker);

        /// <summary>One watch-spot point: the floor ray (all hits, top down) and the body test. Counts the reason in why when it refuses.</summary>
        internal static bool CheckGround(BusinessGooAI slime, float x, float z, float floorY, SpotRefusals why, out Vector3 ground)
        {
            ground = default;
            var round = StartOfRound.Instance;
            int mask = round != null ? round.collidersAndRoomMaskAndDefault : Physics.DefaultRaycastLayers;
            int n = Physics.RaycastNonAlloc(new Vector3(x, floorY + 2.5f, z), Vector3.down, RayBuffer, 6f, mask, QueryTriggerInteraction.Ignore);
            var hits = new List<(float dist, float y, float ny, string name)>();
            for (int i = 0; i < n; i++)
            {
                var h = RayBuffer[i];
                if (h.collider == null || h.collider.transform.IsChildOf(slime.transform) || h.collider.GetComponentInParent<BusinessGooAI>() != null) continue;
                hits.Add((h.distance, h.point.y, h.normal.y, h.collider.name));
            }
            hits.Sort((a, b) => a.dist.CompareTo(b.dist));
            var list = new List<(float y, float normalY, string name)>(hits.Count);
            foreach (var h in hits) list.Add((h.y, h.ny, h.name));
            var pick = CasinoFloorPick.Pick(list, floorY);
            switch (pick.Kind)
            {
                case CasinoFloorKind.NoFloor: why.NoFloor++; return false;
                case CasinoFloorKind.OnProp: why.OnProp++; why.Blocker(pick.Name); return false;
                case CasinoFloorKind.OtherLevel: why.WrongLevel++; return false;
            }
            ground = new Vector3(x, pick.Y, z);
            if (!CasinoWatch.Inside(ground)) { why.WrongLevel++; return false; }
            if (BuildingProbe.CasinoBlocked(ground, EquipmentDrop.BodyRadius(slime), slime.transform, out var blocker)) { why.NoRoom++; why.Blocker(blocker != null ? blocker.name : ""); return false; }
            return true;
        }

        /// <summary>
        /// The floor cells of the casino, read once per landing on a 0.75 m grid. The heights that hold at least 10 % of the flat top hits are the
        /// floor levels (carpet, lowered pit, entrance landing); a cell is floor when its top hit lies on one. Table tops and railings are not.
        /// </summary>
        private static List<(float x, float y, float z)> ReadFloorCells(Vector3 pos)
        {
            if (_floorCells != null) return _floorCells;
            var watch = System.Diagnostics.Stopwatch.StartNew();
            var flat = new List<(float x, float y, float z)>();
            var fp = CasinoWatch.Footprint;
            if (fp.HasValue)
            {
                var f = fp.Value;
                var round = StartOfRound.Instance;
                int mask = round != null ? round.collidersAndRoomMaskAndDefault : Physics.DefaultRaycastLayers;
                var door = CasinoWatch.Door();
                float top = (door != null ? door.Inside.y : pos.y) + 2.5f;
                for (float x = f.MinX + 0.4f; x <= f.MaxX; x += 0.75f)
                    for (float z = f.MinZ + 0.4f; z <= f.MaxZ; z += 0.75f)
                    {
                        if (!Physics.Raycast(new Vector3(x, top, z), Vector3.down, out var hit, 8f, mask, QueryTriggerInteraction.Ignore) || hit.normal.y < CasinoFloorPick.FlatNormalY) continue;
                        if (hit.collider != null && hit.collider.GetComponentInParent<BusinessGooAI>() != null) continue;
                        if (!CasinoWatch.InFootprint(hit.point, 0f)) continue;
                        flat.Add((hit.point.x, hit.point.y, hit.point.z));
                    }
            }
            var ys = new List<float>(flat.Count);
            foreach (var c in flat) ys.Add(c.y);
            var levels = CasinoFloorCells.Levels(ys);
            if (!fp.HasValue || levels.Count == 0) return new List<(float, float, float)>();
            _floorCells = new List<(float x, float y, float z)>();
            foreach (var c in flat) if (CasinoFloorCells.OnLevel(levels, c.y)) _floorCells.Add(c);
            Log($"floor cells: {_floorCells.Count} of {flat.Count} flat hits on {levels.Count} level(s) ({string.Join(", ", levels.ConvertAll(l => l.ToString("0.00")))}) ({watch.Elapsed.TotalMilliseconds:0.0} ms).");
            return _floorCells;
        }

        /// <summary>The room round a game, read once per game from horizontal rays at 1 m height.</summary>
        private CasinoRoom.Shape? ReadRoom(Vector3 game)
        {
            if (_roomFor.HasValue && Vector3.Distance(_roomFor.Value, game) < 1f) return _room;
            _roomFor = game;
            var mask = StartOfRound.Instance != null ? StartOfRound.Instance.collidersAndRoomMaskAndDefault : Physics.DefaultRaycastLayers;
            var hits = new List<(float angle, float dist)>();
            var origin = game + Vector3.up * 1f;
            for (int i = 0; i < 36; i++)
            {
                float a = i * 10f;
                var dir = new Vector3(Mathf.Sin(a * Mathf.Deg2Rad), 0f, Mathf.Cos(a * Mathf.Deg2Rad));
                hits.Add((a, Physics.Raycast(origin, dir, out var hit, 12f, mask, QueryTriggerInteraction.Ignore) ? hit.distance : float.PositiveInfinity));
            }
            _room = CasinoRoom.Read((game.x, game.z), hits);
            return _room;
        }

        private static Vector3? NearestInteract(Vector3 game, Vector3 from)
        {
            if (!CasinoWatch.NearestGame(game, 1f, out var g, out _) || g.Root == null) return null;
            Vector3? best = null;
            float bestD = float.MaxValue;
            foreach (var t in g.Root.GetComponentsInChildren<InteractTrigger>(true))
            {
                if (t == null) continue;
                float d = Vector3.Distance(from, t.transform.position);
                if (d < bestD) { bestD = d; best = t.transform.position; }
            }
            return best;
        }

        // ---- Ground ----

        private static Vector3? FloorAt(Vector3 p, float expectedY)
        {
            var round = StartOfRound.Instance;
            int mask = round != null ? round.collidersAndRoomMaskAndDefault : Physics.DefaultRaycastLayers;
            var origin = new Vector3(p.x, expectedY + 2.5f, p.z);
            if (Physics.Raycast(origin, Vector3.down, out var hit, 6f, mask, QueryTriggerInteraction.Ignore) && Mathf.Abs(hit.point.y - expectedY) <= 0.8f)
                return hit.point;
            return null;
        }

        private static Vector3? GroundNear(Vector3 p)
        {
            if (ProbedGround.Sample(p, 3f, out var h)) return h;
            var round = StartOfRound.Instance;
            int mask = round != null ? round.collidersAndRoomMaskAndDefault : Physics.DefaultRaycastLayers;
            if (Physics.Raycast(p + Vector3.up * 6f, Vector3.down, out var hit, 20f, mask, QueryTriggerInteraction.Ignore)) return hit.point;
            return null;
        }

        // ---- End ----

        private void Finish(CasinoVisitEnd why)
        {
            if (_phase == CasinoVisitPhase.Idle) return;
            Log("visit ended: " + CasinoVisit.EndText(why) + ".");
            _goo.CasinoJumpDoor = null;
            _goo.NoteLeftDoor("casino entrance");
            _phase = CasinoVisitPhase.Idle;
            _hold = false;
            _restSpot = null;
            _gamePos = null;
            _tourPos = null;
            _block = CasinoBlock.None;
            float retry = CasinoVisit.RetryAfter(why);
            if (retry < 0f) { _noMoreVisits = true; _retryAt = Time.time + 1e6f; }
            else _retryAt = Time.time + retry;
            var round = StartOfRound.Instance;
            if (round == null) return;
            if (SlimeLaunch.IsLaunching(_goo.Sync)) return; // a flight owns the slime
            if (why == CasinoVisitEnd.TakeOff) _goo.ScavHeadHome(round);
            else _goo.ScavHalt();
        }

        private const float LoweredDrop = 0.5f;
        private static int _floorLogged = -1;

        /// <summary>Once per landing: how many cells of the lowered floor the probed walk data links to the door.</summary>
        private void LogLoweredFloor(StartOfRound round)
        {
            if (!Debug || _floorLogged == _landing || Time.time < _landedAt + 5f || !ProbedGround.Active(round)) return;
            var door = CasinoWatch.Door();
            var b = CasinoWatch.Bounds;
            if (door == null || !b.HasValue) return;
            _floorLogged = _landing;
            int cells = 0, reach = 0, paths = 0;
            var sw = System.Diagnostics.Stopwatch.StartNew();
            var bb = b.Value;
            for (float x = bb.min.x; x <= bb.max.x; x += 2f)
                for (float z = bb.min.z; z <= bb.max.z; z += 2f)
                {
                    if (!ProbedGround.Sample(new Vector3(x, door.Inside.y - 1f, z), 2.5f, out var g)) continue;
                    if (g.y > door.Inside.y - LoweredDrop || !CasinoWatch.Inside(g)) continue;
                    cells++;
                    if (paths >= 40) continue;
                    paths++;
                    if (ProbedGround.TryPath(g, door.Inside, out _)) reach++;
                }
            Log($"walk data: lowered floor {cells} cells (2 m apart), {reach} reach the door{(cells > 0 && reach == 0 ? "; a slime there hops out by the entrance" : "")} ({paths} paths tried{(paths >= 40 ? ", capped" : "")}, {sw.Elapsed.TotalMilliseconds:0.0} ms).");
        }

        // ---- Hooks from the slime ----

        public void OnDeath() { if (Active) Finish(CasinoVisitEnd.Died); }
        public void OnPickedUp() { if (Active) Finish(CasinoVisitEnd.PickedUp); }
        /// <summary>Take-off or another recall. A landing launch does not end the visit.</summary>
        public void OnRecall(string reason = "ship taking off")
        {
            if (!Active || !CasinoVisit.EndsVisit(reason)) return;
            Finish(CasinoVisitEnd.TakeOff);
        }

        private static float Flat(Vector3 a, Vector3 b)
        {
            float dx = a.x - b.x, dz = a.z - b.z;
            return Mathf.Sqrt(dx * dx + dz * dz);
        }
    }
}
