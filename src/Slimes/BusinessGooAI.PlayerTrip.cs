using System.Collections.Generic;
using GameNetcodeStuff;
using GoodForBusiness.Core;
using GoodForBusiness.Logic;
using GoodForBusiness.Patches;
using UnityEngine;

namespace GoodForBusiness.Slimes
{
    /// <summary>
    /// Host only. The shared "go into the facility for a player" trip. A door-size slime outside goes to the entrance nearest the player
    /// by inside route, by super jump (in stages when far), goes in, walks to the player and goes home by the same door.
    /// A too-big slime waits beside that entrance. The decisions are in <see cref="PlayerInsideTrip"/>; <see cref="PlayerTripHost"/> picks who goes.
    /// The Medic is the first user. A second purpose (the Rescue Slime and a Snare Flea) passes its own "needs help" rule.
    /// </summary>
    public partial class BusinessGooAI
    {
        private sealed class PlayerTripState
        {
            public bool Active;
            /// <summary>A too-big slime: it waits at the door and never goes in.</summary>
            public bool Wait;
            public PlayerControllerB? Player;
            public int Door = -1;
            public Vector3 DoorIn, DoorOut;
            public float Since;
            public float EnteredAt = -1f;
            public float AtPlayerSince = -1f;
            public float NextJump, NextDoorPick;
            public bool Entered, ForcedJump, AtDoorLogged;
            public string How = "on foot";
            public Vector3 GoalFor;
            public readonly HashSet<int> Tried = new HashSet<int>();
            public readonly ProgressWatch Watch = new ProgressWatch();
        }

        private PlayerTripState _pt = new PlayerTripState();

        /// <summary>Who waits at a door. One too-big slime per player, and it does not block the door-size slime that goes in.</summary>
        internal static readonly ClaimBook<PlayerControllerB> WaitClaims = new ClaimBook<PlayerControllerB>();

        private float _ptNextWaitPick;

        internal bool PlayerTripActive => _pt.Active;

        private const float DoorArriveReach = 2.5f;
        private const float WaitBesideMeters = 10f;

        /// <summary>Every entrance with the slime's outside leg and the route inside to the player.</summary>
        internal static List<PlayerTripDoor> TripDoorOptions(Vector3 from, IReadOnlyDictionary<int, float?> insideRoutes)
        {
            var list = new List<PlayerTripDoor>();
            foreach (var e in _entrances)
            {
                float? walk = NavLength(from, e.outside, out float len) ? len : (float?)null;
                list.Add(new PlayerTripDoor
                {
                    Id = e.id, OutsideWalk = walk, OutsideStraight = Flat(from, e.outside),
                    InsideRoute = insideRoutes.TryGetValue(e.id, out var r) ? r : null,
                });
            }
            return list;
        }

        /// <summary>The route length inside from each entrance to the player. Null for an entrance with no nav path.</summary>
        internal static Dictionary<int, float?> TripInsideRoutes(StartOfRound round, Vector3 player)
        {
            RefreshDoors(round, true);
            var d = new Dictionary<int, float?>();
            foreach (var e in _entrances) d[e.id] = RouteLength(e.inside, player, out float len) ? len : (float?)null;
            return d;
        }

        /// <summary>True when this Medic can take a trip into the facility now.</summary>
        internal bool PlayerTripReady => IsServer && Kind == SlimeType.Medic && !IsTooBig && !_pt.Active && _medicPlayer == null && !InFacility && !_gh.Active;

        /// <summary>Host only. How this slime sees the trip to one player: the door it would take and the outside leg to it.</summary>
        internal TripCandidate TripCandidateFor(PlayerControllerB player, IReadOnlyDictionary<int, float?> insideRoutes, bool gaveUp, float range)
        {
            var doors = TripDoorOptions(transform.position, insideRoutes);
            int id = MedicCanBite(player) ? PlayerInsideTrip.PickDoor(doors, range, JumpReach) : -1;
            float leg = 0f;
            foreach (var d in doors) if (d.Id == id) leg = d.OutsideWalk ?? d.OutsideStraight;
            return new TripCandidate { DoorSize = !IsTooBig, Free = true, Alive = !isEnemyDead, GaveUp = gaveUp, Door = id, Leg = leg };
        }

        /// <summary>Host only. Starts the trip to a player inside by this entrance. The caller holds the claim on the player.</summary>
        internal bool BeginPlayerTrip(StartOfRound round, PlayerControllerB player, int doorId, float outsideMeters, float insideMeters, bool wait)
        {
            RefreshDoors(round, true);
            if (!TryEntrance(doorId, out var e)) return false;
            WakeNap(WakeReason.Job);
            _pt = new PlayerTripState
            {
                Active = true, Wait = wait, Player = player, Door = doorId, DoorIn = e.inside, DoorOut = e.outside, Since = Time.time,
            };
            _pt.Watch.Seed(Time.time, Flat(transform.position, e.outside));
            _mode = Mode.ToDoor;
            _toDoorSince = Time.time;
            _movePos = transform.position;
            _moveAt = Time.time;
            SetGoal3(e.outside, false);
            if (wait) ModLog.Debug(PlayerInsideTrip.WaitsAtDoorLine(Kind.ToString(), player.playerUsername, DoorLanding.Label(doorId)));
            else
                ModLog.Debug(PlayerInsideTrip.SetsOffLine(Kind.ToString(), player.playerUsername, player.health,
                    Flat(transform.position, player.transform.position), DoorLanding.Label(doorId), outsideMeters, insideMeters));
            return true;
        }

        /// <summary>Host only. Ends the trip with a reason. A slime inside goes home by the door it came in by.</summary>
        private void EndPlayerTrip(StartOfRound? round, TripStop stop)
        {
            var t = _pt;
            if (!t.Active) return;
            int me = GetInstanceID();
            string who = t.Player != null ? t.Player.playerUsername : "the player";
            ModLog.Debug(PlayerInsideTrip.StopLine(Kind.ToString(), who, stop));
            if (t.Player != null)
            {
                MedicClaims.Release(me, t.Player);
                WaitClaims.Release(me, t.Player);
                if (stop == TripStop.NoRoute || stop == TripStop.NoDoor || stop == TripStop.TripTime) PlayerTripHost.NoteGaveUp(me, t.Player);
            }
            _pt = new PlayerTripState();
            if (t.Wait || !InFacility)
            {
                if (_mode == Mode.ToDoor || _mode == Mode.Out || _mode == Mode.Inside) { _mode = IsTooBig ? Mode.Idle : Mode.Returning; }
                _toDoorSince = -1f;
                _plan.Rest(1f);
                return;
            }
            if (round != null) BeginIndoorHome(round, "medic trip ended", t.Door);
        }

        /// <summary>Host only. The Medic healed a player on this trip with the E bite.</summary>
        internal void NotePlayerTripBite(PlayerControllerB player, int before, int after)
        {
            if (!_pt.Active || _pt.Player != player) return;
            ModLog.Debug(PlayerInsideTrip.HealedLine(player.playerUsername, after - before, before, after));
        }

        /// <summary>Called from the goal picker while a trip runs.</summary>
        private void PlayerTripGoal()
        {
            var t = _pt;
            if (t.Player == null) { _plan.Rest(1f); return; }
            if (_mode == Mode.ToDoor && !InFacility) { SetGoal3(t.DoorOut, false); return; }
            if (_mode == Mode.Inside && InFacility && !t.Wait)
            {
                var p = t.Player.transform.position;
                if (Flat(transform.position, p) <= RescueRoute.ArriveRadius + TargetRadius) _plan.Rest(RestSeconds());
                else { SetGoal3(p, false); t.GoalFor = p; }
                return;
            }
            _plan.Rest(RestSeconds());
        }

        /// <summary>Host only. Called from the Medic call every AI interval while a trip runs. Returns true while the trip owns the tick.</summary>
        private bool RunPlayerTrip(StartOfRound round, bool jobsOff)
        {
            var t = _pt;
            var cfg = GoodForBusinessPlugin.ModConfig;
            var p = t.Player;
            bool recall = jobsOff || ShipRecall.Active || isEnemyDead || IsAway || HeldByOther;
            if (!t.Wait && _gh.Active)
            {
                // The refused-hop fallback already sent the slime home: the retries are used up.
                EndPlayerTrip(null, TripStop.NoRoute);
                return false;
            }
            if (p == null) { EndPlayerTrip(round, TripStop.PlayerDead); return false; }
            bool setting = cfg.GoesToHurtPlayers.Value && cfg.ComesInsideForHurtPlayers.Value;
            bool alive = p.isPlayerControlled && !p.isPlayerDead;
            int level = cfg.HurtPlayerHealth.Value;
            bool needs = p.health < level;
            if (t.Wait) return RunDoorWait(round, p, setting, recall, alive, needs);

            if (t.Entered && !InFacility)
            {
                if (Time.time - t.EnteredAt < 2f) return true; // the teleport reaches this peer
                EndPlayerTrip(null, TripStop.NoRoute);
                return false;
            }
            bool inside = InFacility;
            var pos = transform.position;
            bool atDoor = !inside && Flat(pos, t.DoorOut) <= BodyReach + DoorArriveReach;
            bool beside = inside && Flat(pos, p.transform.position) <= RescueRoute.ArriveRadius + TargetRadius && Mathf.Abs(pos.y - p.transform.position.y) < 3f;
            if (beside && t.AtPlayerSince < 0f) { t.AtPlayerSince = Time.time; ModLog.Debug(PlayerInsideTrip.AtPlayerLine(Kind.ToString(), p.playerUsername)); }
            if (!beside) t.AtPlayerSince = -1f;
            if (!inside) t.Watch.Note(Time.time, Flat(pos, t.DoorOut));
            bool noDoor = false;
            if (!inside && !atDoor && t.Watch.NoProgressSeconds(Time.time) >= ScavengerTrip.DoorNoProgressSeconds) noDoor = !HandleDoorStall(round, p);
            var (step, stop) = PlayerInsideTrip.Decide(new TripInput
            {
                SettingOn = setting, Recall = recall, PlayerAlive = alive, PlayerInside = p.isInsideFactory, NeedsHelp = needs,
                TooSmall = !MedicCanBite(p), SlimeInside = inside, AtDoor = atDoor, AtPlayer = beside,
                SecondsAtPlayer = t.AtPlayerSince < 0f ? 0f : Time.time - t.AtPlayerSince, StaySeconds = cfg.StayBesideSeconds.Value,
                TripSeconds = Time.time - t.Since, TripLimitSeconds = inside ? IndoorRetry.TripSeconds : 0f,
                NoDoorLeft = noDoor, NoRouteInside = false,
            });
            switch (step)
            {
                case TripStep.Stop:
                    bool done = stop == TripStop.PlayerFine || stop == TripStop.JobDone;
                    if (inside && done && TryNextPlayer(round)) return true;
                    EndPlayerTrip(round, stop);
                    return false;
                case TripStep.ToDoor:
                    if (_mode != Mode.ToDoor) { _mode = Mode.ToDoor; _toDoorSince = Time.time; SetGoal3(t.DoorOut, false); }
                    if (Time.time >= t.NextJump && Flat(pos, t.DoorOut) > cfg.SuperJumpMinMeters.Value && Time.time >= _superJumpReadyAt)
                    {
                        t.NextJump = Time.time + 2f;
                        if (TryDoorJump(round, ScavDoorTarget(t.Door, t.DoorOut), false)) t.How = "by jump";
                    }
                    return true;
                case TripStep.Enter:
                    {
                        var gate = ScavDoorTarget(t.Door, t.DoorOut);
                        if (!DoorMayEnter(gate.Key)) { _plan.Rest(0.4f); return true; }
                        NoteDoorEntered(gate.Key);
                        ModLog.Debug(PlayerInsideTrip.AtDoorLine(Kind.ToString(), DoorLanding.Label(t.Door), t.How));
                        _indoorRetries = 0;
                        t.Entered = true;
                        t.EnteredAt = Time.time;
                        ScavEnter(round, t.DoorIn);
                        ModLog.Debug(PlayerInsideTrip.InsideLine(Kind.ToString(), p.playerUsername, RouteLength(t.DoorIn, p.transform.position, out float r) ? r : Flat(t.DoorIn, p.transform.position)));
                        return true;
                    }
                case TripStep.ToPlayer:
                    if (_mode != Mode.Inside) { _mode = Mode.Inside; _plan.Rest(0.3f); }
                    if (!GoalIs3() || Flat(t.GoalFor, p.transform.position) > 5f) { SetGoal3(p.transform.position, false); t.GoalFor = p.transform.position; }
                    return true;
                default:
                    _mode = Mode.Inside;
                    if (_plan.Mode != TravelMode.Resting) _plan.Rest(1f);
                    _sync?.HostCasinoFace(p.transform.position, 3f);
                    return true;
            }
        }

        /// <summary>No progress to the door: one forced jump, then the next entrance. False when no entrance is left.</summary>
        private bool HandleDoorStall(StartOfRound round, PlayerControllerB p)
        {
            var t = _pt;
            if (!t.ForcedJump)
            {
                t.ForcedJump = true;
                if (TryDoorJump(round, ScavDoorTarget(t.Door, t.DoorOut), true))
                {
                    t.How = "by jump";
                    t.Watch.Seed(Time.time, Flat(transform.position, t.DoorOut));
                    return true;
                }
            }
            t.Tried.Add(t.Door);
            var inRoutes = TripInsideRoutes(round, p.transform.position);
            int next = PlayerInsideTrip.PickDoor(TripDoorOptions(transform.position, inRoutes), GoodForBusinessPlugin.ModConfig.HurtPlayerRangeMeters.Value, JumpReach, t.Tried);
            if (next < 0 || !TryEntrance(next, out var e)) return false;
            ModLog.Debug($"{Kind} Slime has no progress to the {DoorLanding.Label(t.Door)}, trying the {DoorLanding.Label(next)}.");
            t.Door = next; t.DoorIn = e.inside; t.DoorOut = e.outside;
            t.ForcedJump = false;
            t.How = "on foot";
            t.Watch.Seed(Time.time, Flat(transform.position, e.outside));
            SetGoal3(e.outside, false);
            return true;
        }

        /// <summary>After a heal: another hurt player inside gets the same slime, with no door leg. False when none needs it.</summary>
        private bool TryNextPlayer(StartOfRound round)
        {
            var cfg = GoodForBusinessPlugin.ModConfig;
            int level = cfg.HurtPlayerHealth.Value, me = GetInstanceID();
            var list = new List<TripPlayer>();
            var idx = new List<PlayerControllerB>();
            foreach (var q in round.allPlayerScripts)
            {
                if (q == null || q == _pt.Player || !q.isPlayerControlled || q.isPlayerDead || !q.isInsideFactory || q.health >= level || !MedicCanBite(q)) continue;
                list.Add(new TripPlayer { Health = q.health, Claimed = MedicClaims.HolderOf(q) != 0, Straight = Flat(transform.position, q.transform.position) });
                idx.Add(q);
            }
            int pick = PlayerInsideTrip.PickPlayer(list, level);
            if (pick < 0 || !MedicClaims.TryClaim(me, idx[pick])) return false;
            var old = _pt.Player;
            if (old != null) MedicClaims.Release(me, old);
            _pt.Player = idx[pick];
            _pt.AtPlayerSince = -1f;
            _pt.Since = Time.time;
            _pt.GoalFor = Vector3.zero;
            _indoorRetries = 0;
            ModLog.Debug($"{Kind} Slime goes on to {idx[pick].playerUsername} inside ({idx[pick].health} health, {list[pick].Straight:0} m).");
            return true;
        }

        // ---- the too-big slime: it waits at the entrance nearest the player ----

        /// <summary>Host only. A too-big Medic with no outdoor target looks for a hurt player inside and goes to wait at the entrance nearest them.</summary>
        private bool TryStartDoorWait(StartOfRound round)
        {
            var cfg = GoodForBusinessPlugin.ModConfig;
            if (!IsTooBig || !cfg.ComesInsideForHurtPlayers.Value || Time.time < _ptNextWaitPick) return false;
            _ptNextWaitPick = Time.time + 3f;
            int level = cfg.HurtPlayerHealth.Value, me = GetInstanceID();
            var list = new List<TripPlayer>();
            var idx = new List<PlayerControllerB>();
            foreach (var q in round.allPlayerScripts)
            {
                if (q == null || !q.isPlayerControlled || q.isPlayerDead || !q.isInsideFactory || q.health >= level || !MedicCanBite(q)) continue;
                list.Add(new TripPlayer { Health = q.health, Claimed = WaitClaims.HolderOf(q) is int h && h != 0 && h != me, Straight = Flat(transform.position, q.transform.position) });
                idx.Add(q);
            }
            int pick = PlayerInsideTrip.PickPlayer(list, level);
            if (pick < 0) return false;
            var player = idx[pick];
            RefreshDoors(round, true);
            var inRoutes = TripInsideRoutes(round, player.transform.position);
            var doors = TripDoorOptions(transform.position, inRoutes);
            int door = PlayerInsideTrip.PickDoor(doors, cfg.HurtPlayerRangeMetersTooBig.Value, JumpReach);
            if (door < 0 || !WaitClaims.TryClaim(me, player)) return false;
            float leg = 0f, inn = 0f;
            foreach (var d in doors) if (d.Id == door) { leg = d.OutsideWalk ?? d.OutsideStraight; inn = d.InsideRoute ?? 0f; }
            if (!BeginPlayerTrip(round, player, door, leg, inn, true)) { WaitClaims.Release(me, player); return false; }
            return true;
        }

        private bool RunDoorWait(StartOfRound round, PlayerControllerB p, bool setting, bool recall, bool alive, bool needs)
        {
            var t = _pt;
            var pos = transform.position;
            // The entrance nearest the player can change as the player moves. Look again now and then.
            if (Time.time >= t.NextDoorPick)
            {
                t.NextDoorPick = Time.time + 5f;
                var cfg = GoodForBusinessPlugin.ModConfig;
                var doors = TripDoorOptions(pos, TripInsideRoutes(round, p.transform.position));
                int d = PlayerInsideTrip.PickDoor(doors, cfg.HurtPlayerRangeMetersTooBig.Value, JumpReach);
                if (d >= 0 && d != t.Door && TryEntrance(d, out var e))
                {
                    t.Door = d; t.DoorIn = e.inside; t.DoorOut = e.outside; t.AtDoorLogged = false;
                    ModLog.Debug(PlayerInsideTrip.WaitsAtDoorLine(Kind.ToString(), p.playerUsername, DoorLanding.Label(d)));
                }
                else if (d < 0) t.Door = -1;
            }
            bool have = t.Door >= 0 && TryEntrance(t.Door, out _);
            bool at = have && Flat(pos, t.DoorOut) <= BodyReach + WaitBesideMeters;
            var (step, stop) = PlayerInsideTrip.DoorWait(new TooBigWaitInput
            {
                SettingOn = setting, Recall = recall, PlayerAlive = alive, PlayerInside = p.isInsideFactory, NeedsHelp = needs, DoorInReach = have, AtDoor = at,
            });
            if (step == WaitStep.Stop) { EndPlayerTrip(round, stop); return false; }
            if (step == WaitStep.Go)
            {
                if (_mode != Mode.ToDoor) { _mode = Mode.ToDoor; SetGoal3(t.DoorOut, false); }
                if (Time.time >= t.NextJump && Time.time >= _superJumpReadyAt)
                {
                    t.NextJump = Time.time + 2f;
                    TryDoorJump(round, ScavDoorTarget(t.Door, t.DoorOut), _stuck.StuckSeconds(Time.time) >= SuperJumpRules.StuckSeconds);
                }
                return true;
            }
            if (!t.AtDoorLogged) { t.AtDoorLogged = true; ModLog.Debug(PlayerInsideTrip.AtDoorLine(Kind.ToString(), DoorLanding.Label(t.Door), "waiting")); }
            _mode = Mode.Out;
            if (_plan.Mode != TravelMode.Resting) _plan.Rest(1f);
            _sync?.HostCasinoFace(t.DoorOut, 3f);
            return true;
        }
    }
}
