using GoodForBusiness.Core;
using GoodForBusiness.Logic;
using GoodForBusiness.Patches;
using UnityEngine;
using UnityEngine.AI;

namespace GoodForBusiness.Slimes
{
    /// <summary>A door-size Distraction Slime with no outdoor draw follows the crew into the facility and leaves when nobody is inside.</summary>
    public partial class BusinessGooAI
    {
        private float _diLastCrew;
        private float _diLeaveSince = -1f;
        private bool _diLeaving;
        private bool _diStays;
        private Vector3? _diDoorIn, _diDoorOut;

        /// <summary>True while an inside job keeps the slime in the facility, so the wander range does not apply.</summary>
        private bool InsideJobStays() => Kind == SlimeType.Distraction && _diStays;
        private float _diPauseUntil;
        private const float DiGiveUpSeconds = 90f;

        private static bool CrewInside()
        {
            var round = StartOfRound.Instance;
            if (round == null) return false;
            foreach (var p in round.allPlayerScripts)
                if (p != null && p.isPlayerControlled && !p.isPlayerDead && p.isInsideFactory) return true;
            return false;
        }

        /// <summary>Host only. Returns true when the trip took this tick (walking to a door, crossing it, or walking out).</summary>
        private bool RunDistractInside(StartOfRound round)
        {
            _diStays = false;
            if (IsTooBig || IsAway) return false;
            var cfg = GoodForBusinessPlugin.ModConfig;
            bool company = round.currentLevel != null && round.currentLevel.sceneName == SlimeWander.CompanySceneName;
            RefreshDoors(round, cfg.SlimesWander.Value && !company);
            var outDoor = TripOutDoor();
            var inDoor = TripInDoor();
            bool crew = CrewInside();
            if (crew || (InFacility && GuardingTurret)) _diLastCrew = Time.time;
            var action = DistractInsideTrip.Decide(new InsideInput
            {
                DoorSize = true,
                SlimesWander = cfg.SlimesWander.Value,
                OnCompanyMoon = company,
                ShipLanded = round.shipHasLanded,
                DoorOpen = !round.hangarDoorsClosed,
                RecallActive = ShipRecall.Active,
                DoorsFound = outDoor.HasValue && inDoor.HasValue,
                InFacility = InFacility,
                HasOutdoorDraw = _dTarget != null && !InFacility,
                CrewInside = crew,
                SecondsNoCrew = crew ? 0f : Time.time - _diLastCrew,
                DistanceToDoor = outDoor.HasValue ? Flat(transform.position, outDoor.Value) : 0f,
                CooldownActive = Time.time < _diPauseUntil,
            });
            if (action != InsideAction.GoOut) _diLeaving = false;
            switch (action)
            {
                case InsideAction.GoToDoor:
                    if (Time.time < _diPauseUntil || (GaveUpLanding && _mode != Mode.ToDoor)) return false;
                    if (_mode != Mode.ToDoor)
                    {
                        LogWhere("goes to the main entrance to follow the crew inside");
                        _mode = Mode.ToDoor;
                        _toDoorSince = Time.time;
                        _movePos = transform.position;
                        _moveAt = Time.time;
                        if (outDoor.HasValue) SetGoal3(outDoor.Value, false);
                    }
                    else if (Time.time - _toDoorSince > DiGiveUpSeconds)
                    {
                        _mode = Mode.Idle; _toDoorSince = -1f; _diPauseUntil = Time.time + 60f; _plan.Rest(1f);
                        ModLog.Debug("Distraction Slime gives up the way to the entrance for a minute.");
                        return false;
                    }
                    return true;
                case InsideAction.Enter:
                    if (TripDoorTarget() is DoorTarget gate)
                    {
                        if (!DoorMayEnter(gate.Key)) { _plan.Rest(0.4f); return true; }
                        NoteDoorEntered(gate.Key);
                    }
                    LogWhere("follows the crew into the facility");
                    NoteDoorReached();
                    _toDoorSince = -1f;
                    _diLastCrew = Time.time;
                    _diDoorIn = inDoor; _diDoorOut = outDoor;
                    EndDistraction("going inside");
                    Teleport(round.elevatorTransform.InverseTransformPoint(inDoor!.Value), true);
                    _mode = Mode.Inside;
                    return true;
                case InsideAction.Stay:
                    _diStays = InFacility;
                    if (_mode != Mode.Inside && _mode != Mode.Out) { _mode = Mode.Inside; _plan.Rest(1f); }
                    return false;
                case InsideAction.GoOut:
                    return LeaveInside(round, inDoor, outDoor, company || !cfg.SlimesWander.Value || ShipRecall.Active || round.hangarDoorsClosed || !round.shipHasLanded);
                default:
                    if (_mode == Mode.ToDoor && !InFacility) { _mode = Mode.Idle; _toDoorSince = -1f; _plan.Rest(1f); }
                    return false;
            }
        }

        private bool LeaveInside(StartOfRound round, Vector3? inDoor, Vector3? outDoor, bool noWalk)
        {
            EndGuard("leaving the facility");
            EndDistraction("leaving the facility");
            if (_diDoorIn.HasValue && _diDoorOut.HasValue) { inDoor = _diDoorIn; outDoor = _diDoorOut; }
            if (ShipRecall.Active) { TeleportToShipIfOutside("recall"); return true; }
            if (noWalk || !inDoor.HasValue || !outDoor.HasValue) { BeginIndoorHome(round, "trip ended"); return true; }
            if (!_diLeaving)
            {
                _diLeaving = true;
                _diLeaveSince = Time.time;
                LogWhere("walks out of the facility: nobody is inside");
            }
            var d = transform.position - inDoor.Value;
            if (d.magnitude <= DistractInsideTrip.EnterRadius + TargetRadius) { _diLeaving = false; _diDoorIn = _diDoorOut = null; ScavExit(round, outDoor.Value); return true; }
            if (Time.time - _diLeaveSince > DiGiveUpSeconds) { _diLeaving = false; TeleportToShipIfOutside("could not walk out"); return true; }
            SetGoal3(inDoor.Value, false);
            _mode = Mode.Inside;
            return true;
        }

        /// <summary>Host only, from PickDestination. An inside Distraction Slime with no threat waits 6 m from the nearest crew member. Returns true when it set the goal.</summary>
        private bool DistractInsideGoal()
        {
            if (Kind != SlimeType.Distraction || !InFacility || IsTooBig) return false;
            if (_diLeaving) { var door = TripInDoor(); if (door.HasValue) SetGoal3(door.Value, false); else _plan.Rest(1f); return true; }
            if (_dTarget != null) return false;
            if (_tgTurret != null) { _plan.Rest(1f); return true; }
            var players = SidePlayers(true);
            if (players.Count == 0) { _plan.Rest(1f); return true; }
            var me = Flat2(transform.position);
            ((float x, float z) pos, string name) best = players[0];
            float bd = float.PositiveInfinity;
            foreach (var p in players) { float d = DistractRoute.Dist(me, p.pos); if (d < bd) { bd = d; best = p; } }
            if (bd <= 8f) { _plan.Rest(1.5f); return true; }
            float k = 6f / Mathf.Max(0.1f, bd);
            var goal = new Vector3(best.pos.x + (me.x - best.pos.x) * k, transform.position.y, best.pos.z + (me.z - best.pos.z) * k);
            if (NavMesh.SamplePosition(goal, out var hit, 4f, NavMesh.AllAreas)) goal = hit.position;
            SetGoal3(goal, false);
            return true;
        }
    }
}
