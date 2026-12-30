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
    internal sealed class CasinoRunner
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
        private float _chipSince, _chipRetryAt, _chipTallyAt;
        private const float ChipDoorPointSeconds = 60f;

        public CasinoRunner(BusinessGooAI goo) { _goo = goo; }

        public bool Active => _phase != CasinoVisitPhase.Idle;
        /// <summary>The slime stands where it is meant to be: it rests and faces the game.</summary>
        public bool Waiting => _hold;
        public Vector3 Goal => _goal;

        private static bool Debug => ModLog.DebugOn;
        private static void Log(string m) { if (Debug) ModLog.Debug("Casino Slime: " + m); }

        private static bool OnCompany(StartOfRound round)
            => round.currentLevel != null && round.currentLevel.sceneName == SlimeWander.CompanySceneName;

        /// <summary>Called every AI interval. Returns true when the visit owns this tick.</summary>
        public bool Tick(StartOfRound round, float monster, float turnBack)
        {
            try
            {
                var cfg = GoodForBusinessPlugin.ModConfig;
                int landing = SlimeLaunch.LandingId;
                if (landing != _landing)
                {
                    if (Active) Finish(false, CasinoVisitEnd.NewLanding);
                    _landing = landing;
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
                if (_phase == CasinoVisitPhase.ToCasino) _failedHops = Math.Max(_failedHops, _goo.PlanFailedHops);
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
                    Held = _goo.Captured || _goo.isEnemyDead,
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
                Finish(true, CasinoVisitEnd.Error);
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
                    Finish(true, _goo.isEnemyDead ? CasinoVisitEnd.Died : _goo.Captured ? CasinoVisitEnd.PickedUp : CasinoVisitEnd.TakeOff);
                    return false;
            }
            return false;
        }

        private void Begin(CasinoVisitPhase phase, string what)
        {
            _phase = phase;
            _failedHops = 0;
            _gamePos = null;
            _hold = false;
            _nextPick = 0f;
            _leg = Leg.Door;
            _tourPos = null;
            _tourLastPos = null;
            _dwellEnd = 0f;
            _climbFailed = _stopLogged = false;
            _footSpot = null;
            Log(what + ".");
        }

        /// <summary>Checks before a visit starts: a door and a walk to it. None means go.</summary>
        private CasinoBlock CheckWayIn(Vector3 pos)
        {
            if (_goo.IsTooBig || CasinoWatch.Inside(pos)) return CasinoBlock.None;
            var door = CasinoWatch.Door();
            if (door == null) return CasinoBlock.NoDoor;
            var round = StartOfRound.Instance;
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
            if (door == null) { Finish(true, CasinoVisitEnd.Unreachable); return false; }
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
                if (!SideClear(door, fs)) _footSpot = fs = ShiftOffLane(door, fs, pos);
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
                && CasinoEntrance.ClearOfBag((p.x, p.z), r, (door.Inside.x, door.Inside.z));
        }

        private Vector3 ShiftOffLane(CasinoDoor door, Vector3 p, Vector3 pos)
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
                fallback = new Vector3(door.Inside.x, spot.y, door.Inside.z);
                var mouth = pos + Vector3.up * (0.8f * EquipmentDrop.BodyHeight(_goo));
                var rd = StartOfRound.Instance;
                int mask = rd != null ? rd.collidersAndRoomMask : Physics.DefaultRaycastLayers;
                if (Physics.Linecast(mouth, spot + Vector3.up * 0.3f, mask, QueryTriggerInteraction.Ignore))
                    startOverride = new Vector3(door.Center.x + door.NormalX * 1.2f, spot.y + 1.5f, door.Center.z + door.NormalZ * 1.2f); // fly in through the door
            }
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
            if (CasinoChipSpot.Choose(cands, Ground, doorFloorY, slimes, out var pick, out float py, out var tally, Accept))
            {
                spot = new Vector3(pick.X, py, pick.Z); rule = pick.Rule;
            }
            else if (giveUp && CasinoChips.Surface(door.Inside.x, door.Inside.z, startY, out float iy) && iy >= doorFloorY - CasinoChipSpot.HeightTolerance)
            {
                spot = new Vector3(door.Inside.x, iy, door.Inside.z); rule = ChipSpotRule.DoorPoint;
            }
            else
            {
                if (Time.time >= _chipTallyAt) { _chipTallyAt = Time.time + 30f; Log($"no chips bag spot passes yet ({tally}); trying again."); }
                return false;
            }
            Log(CasinoChipSpot.LogLine(rule, (spot.x, spot.y, spot.z), CasinoChipSpot.NearestSlime((spot.x, spot.z), slimes)) + ".");
            return true;
        }

        // ---- Inside ----

        private bool GoInside(List<PlayerControllerB> inside, Vector3 pos)
        {
            bool in_ = CasinoWatch.Inside(pos);
            if (_phase == CasinoVisitPhase.ToCasino && in_)
            {
                _phase = CasinoVisitPhase.Inside; _failedHops = 0;
                Log($"entered the casino at ({pos.x:0.0}, {pos.y:0.0}, {pos.z:0.0}).");
            }
            if (!in_)
            {
                if (_phase == CasinoVisitPhase.Inside) { _phase = CasinoVisitPhase.ToCasino; _leg = Leg.Door; _failedHops = 0; Log($"carried or pushed out of the casino to ({pos.x:0.0}, {pos.y:0.0}, {pos.z:0.0}); going straight back in."); }
                var door = CasinoWatch.Door();
                if (door == null) { _block = CasinoBlock.NoDoor; return StopAtEntrance(pos, CasinoBlock.NoDoor); }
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
                _goo.CasinoJumpDoor = _leg == Leg.Door && !_goo.IsTooBig
                    ? new DoorTarget("casino", "casino entrance", door.Outside, door.NormalX, door.NormalZ, Mathf.Max(1f, door.Width / 2f))
                    : (DoorTarget?)null;
                _goal = _leg == Leg.Door ? door.Outside : door.Inside;
                _hold = false;
                _goo.ScavGoal(_goal, false);
                return true;
            }
            if (_phase == CasinoVisitPhase.ToCasino) _phase = CasinoVisitPhase.Inside;
            var game = WatchedGame(inside, out var player);
            bool touring = false;
            if (game.HasValue) { _tourPos = null; _dwellEnd = 0f; }
            else
            {
                // Nobody plays: walk from game to game and stay a while at each, so the visit can be seen.
                game = TourGame(pos);
                touring = game.HasValue;
            }
            if (!game.HasValue)
            {
                _hold = true;
                return true;
            }
            bool newGame = !_gamePos.HasValue || Vector3.Distance(_gamePos.Value, game.Value) > 1f;
            if (newGame && Time.time >= _nextPick)
            {
                _nextPick = Time.time + PickGapSeconds;
                if (PickSpot(game.Value, player, out var spot))
                {
                    _gamePos = game.Value;
                    _goal = spot;
                    _hold = false;
                    _nextFace = 0f;
                    Log($"watching a game at {game.Value}, spot {spot}.");
                }
                else if (touring)
                {
                    _tourPos = null; _gamePos = null; _dwellEnd = 0f; // no free spot at this game: take another
                }
                else if (_gamePos == null)
                {
                    _gamePos = game.Value; // no free spot: watch from here, and look again later
                    _goal = pos;
                    _hold = true;
                }
            }
            if (!_gamePos.HasValue) { _hold = true; return true; }
            if (Flat(pos, _goal) <= SpotReach) _hold = true;
            else { _hold = false; _goo.ScavGoal(_goal, false); }
            if (_hold && touring && _dwellEnd <= 0f)
            {
                float dwell = CasinoTour.Dwell(_rng.NextDouble());
                _dwellEnd = Time.time + dwell;
                Log($"at a game at ({game.Value.x:0.0}, {game.Value.z:0.0}) for {dwell:0} s.");
            }
            if (_hold) FaceGame();
            return true;
        }

        /// <summary>The game the tour is at. Stays while the slime waits there; after the wait, the next game inside the building.</summary>
        private Vector3? TourGame(Vector3 pos)
        {
            if (_tourPos.HasValue && (_dwellEnd <= 0f || Time.time < _dwellEnd)) return _tourPos;
            var list = new List<(float x, float z)>();
            var spots = new List<Vector3>();
            foreach (var g in CasinoWatch.Games())
                if (CasinoWatch.Inside(g.Pos)) { list.Add((g.Pos.x, g.Pos.z)); spots.Add(g.Pos); }
            if (list.Count == 0) return null;
            int last = -1;
            if (_tourLastPos.HasValue)
                for (int i = 0; i < spots.Count; i++) if (Flat(spots[i], _tourLastPos.Value) < 1f) { last = i; break; }
            int next = CasinoTour.Next(list, last, (pos.x, pos.z), _rng);
            if (next < 0) return null;
            _tourPos = _tourLastPos = spots[next];
            _dwellEnd = 0f;
            Log($"touring: next game at ({spots[next].x:0.0}, {spots[next].z:0.0}).");
            return _tourPos;
        }

        private void FaceGame()
        {
            if (Time.time < _nextFace) return;
            _nextFace = Time.time + FaceRefreshSeconds;
            var point = _gamePos;
            if (!point.HasValue)
            {
                var b = CasinoWatch.Bounds;
                if (b.HasValue) point = b.Value.center;
            }
            if (point.HasValue) _goo.Sync?.HostCasinoFace(point.Value, FaceRefreshSeconds + 5f);
        }

        /// <summary>The position of the game a player uses: a game that runs near a player inside, else the nearest game to a player.</summary>
        private Vector3? WatchedGame(List<PlayerControllerB> inside, out PlayerControllerB? who)
        {
            who = null;
            Vector3? best = null;
            float bestD = float.MaxValue;
            // A game that runs wins.
            foreach (var p in inside)
            {
                if (!CasinoWatch.NearestActive(p.transform.position, out var a, out float d) || a == null || d > 6f) continue;
                if (d < bestD) { bestD = d; best = a.Pos; who = p; }
            }
            if (best.HasValue) return best;
            foreach (var p in inside)
            {
                if (!CasinoWatch.NearestGame(p.transform.position, 3.5f, out var g, out float d)) continue;
                if (d < bestD) { bestD = d; best = g.Pos; who = p; }
            }
            // Keep the current game while the player still stands near it.
            return best;
        }

        private bool PickSpot(Vector3 game, PlayerControllerB? player, out Vector3 spot)
        {
            spot = default;
            var g2 = (game.x, game.z);
            (float x, float z)? playerXZ = player != null ? (player.transform.position.x, player.transform.position.z) : ((float, float)?)null;
            (float x, float z)? interact = null;
            var interactPos = NearestInteract(game, player != null ? player.transform.position : game);
            if (interactPos.HasValue) interact = (interactPos.Value.x, interactPos.Value.z);
            var cands = new List<(float x, float z)>();
            var ground = new Dictionary<(float, float), Vector3>();
            foreach (var c in CasinoSpot.Candidates(g2))
            {
                var gp = FloorAt(new Vector3(c.x, game.y, c.z), game.y);
                if (!gp.HasValue) continue;
                cands.Add(c);
                ground[c] = gp.Value;
            }
            var others = new List<(float x, float z, float r)>();
            float myR = EquipmentDrop.BodyRadius(_goo);
            foreach (var s in SlimeNetworkSync.All)
            {
                if (s == null || s == _goo.Sync || s.SlimeKind != SlimeType.Casino || !s.Grown.Value) continue;
                var other = s.GetComponent<BusinessGooAI>();
                var op = other != null && other.Casino != null && other.Casino.Active && other.Casino.Waiting ? other.Casino.Goal : s.transform.position;
                others.Add((op.x, op.z, EquipmentDrop.BodyRadius(other != null ? other : _goo)));
            }
            if (!CasinoSpot.Pick(g2, interact, playerXZ, cands, others, myR, new System.Random(), out var pick, out _)) return false;
            spot = ground[pick];
            return true;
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

        private void Finish(bool abort, CasinoVisitEnd why)
        {
            if (_phase == CasinoVisitPhase.Idle) return;
            Log("visit ended: " + CasinoVisit.EndText(why) + ".");
            _goo.CasinoJumpDoor = null;
            _goo.NoteLeftDoor("casino entrance");
            _phase = CasinoVisitPhase.Idle;
            _hold = false;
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
        private int _floorLogged = -1;

        /// <summary>Once per landing: how many cells of the lowered floor the probed walk data links to the door.</summary>
        private void LogLoweredFloor(StartOfRound round)
        {
            if (!Debug || _floorLogged == _landing || !ProbedGround.Active(round)) return;
            var door = CasinoWatch.Door();
            var b = CasinoWatch.Bounds;
            if (door == null || !b.HasValue) return;
            _floorLogged = _landing;
            int cells = 0, reach = 0;
            var bb = b.Value;
            for (float x = bb.min.x; x <= bb.max.x; x += 2f)
                for (float z = bb.min.z; z <= bb.max.z; z += 2f)
                {
                    if (!ProbedGround.Sample(new Vector3(x, door.Inside.y - 1f, z), 2.5f, out var g)) continue;
                    if (g.y > door.Inside.y - LoweredDrop || !CasinoWatch.Inside(g)) continue;
                    cells++;
                    if (ProbedGround.TryPath(g, door.Inside, out _)) reach++;
                }
            Log($"walk data: lowered floor {cells} cells (2 m apart), {reach} reach the door{(cells > 0 && reach == 0 ? "; a slime there hops out by the entrance" : "")}.");
        }

        // ---- Hooks from the slime ----

        public void OnDeath() { if (Active) Finish(true, CasinoVisitEnd.Died); }
        public void OnPickedUp() { if (Active) Finish(false, CasinoVisitEnd.PickedUp); }
        /// <summary>Take-off or another recall. A landing launch does not end the visit.</summary>
        public void OnRecall(string reason = "ship taking off")
        {
            if (!Active || !CasinoVisit.EndsVisit(reason)) return;
            Finish(true, CasinoVisitEnd.TakeOff);
        }

        private static float Flat(Vector3 a, Vector3 b)
        {
            float dx = a.x - b.x, dz = a.z - b.z;
            return Mathf.Sqrt(dx * dx + dz * dz);
        }
    }
}
