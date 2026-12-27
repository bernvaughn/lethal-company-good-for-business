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
        private const float PlayerGoingMeters = 35f;
        private const float SpotReach = 1.2f;
        private const float EntranceReach = 2.5f;
        private const float RetrySeconds = 30f;
        private const float FaceRefreshSeconds = 15f;
        private const float PickGapSeconds = 2f;

        private readonly BusinessGooAI _goo;
        private CasinoVisitPhase _phase = CasinoVisitPhase.Idle;
        private Vector3 _goal;
        private bool _hold;
        private int _landing = -1;
        private float _landedAt;
        private float _aloneDelay = 45f;
        private bool _visited;
        private bool _sawPlayer;
        private float _emptySince = -1f;
        private int _failedHops;
        private float _retryAt;
        private float _nextPick;
        private float _nextFace;
        private Vector3? _gamePos;
        private bool _loggedEntrance;

        public CasinoRunner(BusinessGooAI goo) { _goo = goo; }

        public bool Active => _phase != CasinoVisitPhase.Idle;
        /// <summary>The slime stands where it is meant to be: it rests and faces the game.</summary>
        public bool Waiting => _hold;
        public Vector3 Goal => _goal;

        private static bool Debug => GoodForBusinessPlugin.ModConfig.DebugLogging.Value;
        private static void Log(string m) { if (Debug) GoodForBusinessPlugin.Log.LogInfo("[GoodForBusiness] Casino Slime: " + m); }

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
                    if (Active) Finish(false, "new landing");
                    _landing = landing;
                    _landedAt = Time.time;
                    _aloneDelay = CasinoVisit.AloneDelay(UnityEngine.Random.value);
                    _visited = false;
                    _failedHops = 0;
                    _retryAt = 0f;
                }
                bool landed = round.shipHasLanded && !round.inShipPhase && !round.shipIsLeaving;
                if (!Active && round.hangarDoorsClosed) landed = false; // a visit starts only once the door is open
                bool present = landed && OnCompany(round) && CasinoWatch.Present;
                var inside = present ? CasinoWatch.PlayersInside() : new List<PlayerControllerB>();
                bool going = present && CasinoWatch.PlayerGoing(PlayerGoingMeters);
                var pos = _goo.transform.position;
                if (_phase == CasinoVisitPhase.ToCasino) _failedHops = Math.Max(_failedHops, _goo.PlanFailedHops);
                if (Active && inside.Count > 0) _sawPlayer = true;
                if (Active && inside.Count == 0) { if (_emptySince < 0f) _emptySince = Time.time; }
                else _emptySince = -1f;
                var i = new CasinoVisitInput
                {
                    Phase = _phase,
                    CasinoPresent = present,
                    VisitEnabled = cfg.CasinoVisitCasino.Value,
                    TooBig = _goo.IsTooBig,
                    PlayersInside = inside.Count,
                    PlayerGoing = going,
                    SecondsSinceLanding = Time.time - _landedAt,
                    AloneDelaySeconds = _aloneDelay,
                    VisitedThisLanding = _visited,
                    SawPlayerInside = _sawPlayer,
                    EmptySeconds = _emptySince < 0f ? 0f : Time.time - _emptySince,
                    FailedHops = _failedHops,
                    Recall = GoodForBusiness.Patches.ShipRecall.Active || round.shipIsLeaving || !landed,
                    Fleeing = _goo.Captured || _goo.isEnemyDead,
                    MonsterNear = monster < turnBack,
                };
                if (_phase == CasinoVisitPhase.Idle)
                {
                    // Out of the ship, free and not busy. A launch and the other jobs come first.
                    if (Time.time < _retryAt || _goo.AboardNow(round) || _goo.InFacility || _goo.Errand != null || _goo.Hopping) return false;
                }
                return Act(round, CasinoVisit.Decide(i), inside, pos);
            }
            catch (Exception e)
            {
                GoodForBusinessPlugin.Log.LogWarning($"[GoodForBusiness] Casino visit problem: {e.Message}");
                Finish(true, "error");
                return false;
            }
        }

        private bool Act(StartOfRound round, CasinoVisitAction action, List<PlayerControllerB> inside, Vector3 pos)
        {
            switch (action)
            {
                case CasinoVisitAction.GoInside:
                    if (_phase == CasinoVisitPhase.Idle) Begin(CasinoVisitPhase.ToCasino, "going into the casino");
                    return GoInside(round, inside, pos);
                case CasinoVisitAction.GoToEntrance:
                    if (_phase != CasinoVisitPhase.AtEntrance)
                    {
                        string why = _goo.IsTooBig ? "too big to fit" : "no way in";
                        Begin(CasinoVisitPhase.AtEntrance, $"waiting at the entrance ({why})");
                    }
                    return Entrance(round, pos);
                case CasinoVisitAction.Stay:
                    return _phase == CasinoVisitPhase.AtEntrance ? Entrance(round, pos) : GoInside(round, inside, pos);
                case CasinoVisitAction.Leave:
                    Finish(false, "the last player left");
                    return false;
                case CasinoVisitAction.Abort:
                    Finish(true, "turned back");
                    return false;
            }
            return false;
        }

        private void Begin(CasinoVisitPhase phase, string what)
        {
            _phase = phase;
            _visited = true;
            _sawPlayer = false;
            _emptySince = -1f;
            _failedHops = 0;
            _gamePos = null;
            _hold = false;
            _nextPick = 0f;
            Log(what + ".");
        }

        // ---- The entrance ----

        private bool Entrance(StartOfRound round, Vector3 pos)
        {
            var ship = round.elevatorTransform != null ? round.elevatorTransform.position : pos;
            var e = CasinoWatch.EntrancePoint(ship);
            if (!e.HasValue) { Finish(true, "no entrance"); return false; }
            _goal = GroundNear(e.Value) ?? e.Value;
            _phase = CasinoVisitPhase.AtEntrance;
            if (!_loggedEntrance) { _loggedEntrance = true; Log($"entrance point {_goal}."); }
            _hold = Flat(pos, _goal) <= EntranceReach || _goo.PlanFailedHops >= CasinoVisit.MaxFailedHops;
            if (_hold) FaceGame(round);
            else _goo.ScavGoal(_goal, false);
            return true;
        }

        // ---- Inside ----

        private bool GoInside(StartOfRound round, List<PlayerControllerB> inside, Vector3 pos)
        {
            bool in_ = CasinoWatch.Inside(pos);
            if (_phase == CasinoVisitPhase.ToCasino && in_) { _phase = CasinoVisitPhase.Inside; _failedHops = 0; Log("inside the casino."); }
            var bounds = CasinoWatch.Bounds;
            if (!bounds.HasValue) { Finish(true, "casino bounds lost"); return false; }
            if (!in_)
            {
                // The way in: toward a spot at a game, or the middle of the building.
                var target = WatchedGame(inside, pos, out _) ?? bounds.Value.center;
                var ground = GroundNear(new Vector3(target.x, bounds.Value.min.y + 0.3f, target.z)) ?? new Vector3(target.x, bounds.Value.min.y, target.z);
                _goal = ground;
                _hold = false;
                _goo.ScavGoal(_goal, false);
                return true;
            }
            if (_phase == CasinoVisitPhase.ToCasino) _phase = CasinoVisitPhase.Inside;
            var game = WatchedGame(inside, pos, out var player);
            if (!game.HasValue)
            {
                // Nobody plays: stand still and face the nearest player, or the middle of the casino.
                _hold = true;
                return true;
            }
            bool newGame = !_gamePos.HasValue || Vector3.Distance(_gamePos.Value, game.Value) > 1f;
            if (newGame && Time.time >= _nextPick)
            {
                _nextPick = Time.time + PickGapSeconds;
                if (PickSpot(round, game.Value, player, pos, out var spot))
                {
                    _gamePos = game.Value;
                    _goal = spot;
                    _hold = false;
                    _nextFace = 0f;
                    Log($"watching a game at {game.Value}, spot {spot}.");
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
            if (_hold) FaceGame(round);
            return true;
        }

        private void FaceGame(StartOfRound round)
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
        private Vector3? WatchedGame(List<PlayerControllerB> inside, Vector3 myPos, out PlayerControllerB? who)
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

        private bool PickSpot(StartOfRound round, Vector3 game, PlayerControllerB? player, Vector3 myPos, out Vector3 spot)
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

        private void Finish(bool abort, string why)
        {
            if (_phase == CasinoVisitPhase.Idle) return;
            Log("visit ended: " + why + ".");
            _phase = CasinoVisitPhase.Idle;
            _hold = false;
            _gamePos = null;
            _emptySince = -1f;
            _retryAt = Time.time + (abort ? RetrySeconds : 5f);
            var round = StartOfRound.Instance;
            if (round == null) return;
            if (abort) _goo.ScavHeadHome(round);
            else _goo.ScavHalt();
        }

        // ---- Hooks from the slime ----

        public void OnFlee() { if (Active) Finish(true, "fled"); }
        public void OnDeath() { if (Active) Finish(true, "slime died"); }
        public void OnRecall(StartOfRound round, string reason = "ship taking off") { if (Active) Finish(true, reason); }

        private static float Flat(Vector3 a, Vector3 b)
        {
            float dx = a.x - b.x, dz = a.z - b.z;
            return Mathf.Sqrt(dx * dx + dz * dz);
        }
    }
}
