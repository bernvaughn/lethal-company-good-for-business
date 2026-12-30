using GoodForBusiness.Core;
using GoodForBusiness.Logic;
using GoodForBusiness.Patches;
using UnityEngine;

namespace GoodForBusiness.Slimes
{
    /// <summary>The Lantern Slime walks through the main entrance and waits inside.</summary>
    public partial class BusinessGooAI
    {
        /// <summary>The kinds that walk into the facility by the main entrance and wait there: Lantern.</summary>
        internal static bool UsesLanternTrip(SlimeType kind) => kind == SlimeType.Lantern;

        /// <summary>Host only. Returns true when the Lantern rules took over this tick. Used by the Lantern kind.</summary>
        private bool RunLantern(StartOfRound round, float monster, float turnBack, bool inShip)
        {
            var cfg = GoodForBusinessPlugin.ModConfig;
            bool company = round.currentLevel.sceneName == SlimeWander.CompanySceneName;
            bool goesInside = cfg.LanternGoesInside.Value;
            RefreshDoors(round, goesInside && cfg.SlimesWander.Value && !company);
            var outDoor = TripOutDoor();
            var inDoor = TripInDoor();
            float toDoor = 0f;
            if (outDoor.HasValue)
            {
                var d = transform.position - outDoor.Value;
                d.y = 0f;
                toDoor = d.magnitude;
            }
            var action = LanternTrip.Decide(new LanternInput
            {
                IsLantern = true,
                GoesInside = goesInside,
                SlimesWander = cfg.SlimesWander.Value,
                OnCompanyMoon = company,
                ShipLanded = round.shipHasLanded,
                DoorOpen = !round.hangarDoorsClosed,
                RecallActive = ShipRecall.Active,
                PlayerNearby = PlayerNearby(LanternTrip.WatchDistance),
                InFacility = InFacility,
                DoorsFound = outDoor.HasValue && inDoor.HasValue,
                CooldownActive = Time.time < _cooldownUntil,
                DistanceToDoor = toDoor,
                AboardWithRoute = inShip && ShipWalkMap.CanLeave(transform.position),
                NoProgressSeconds = Time.time - _moveAt,
                SecondsGoingToDoor = _toDoorSince >= 0f ? Time.time - _toDoorSince : 0f,
                NearestMonsterDistance = monster,
                Aboard = IsAboard(round),
                GaveUp = _holdGaveUp,
                TurnBackDistance = turnBack,
            });
            switch (action)
            {
                case LanternAction.None:
                    if (_mode == Mode.ToDoor) { _mode = Mode.Idle; _toDoorSince = -1f; _plan.Rest(1f); }
                    return false;
                case LanternAction.GoToDoor:
                    if (GaveUpLanding && _mode != Mode.ToDoor) return false;
                    if (_mode != Mode.ToDoor)
                    {
                        LogWhere("going to the main entrance");
                        _mode = Mode.ToDoor;
                        _toDoorSince = Time.time;
                        _movePos = transform.position;
                        _moveAt = Time.time;
                        if (outDoor.HasValue) SetGoal3(outDoor.Value, false);
                    }
                    return true;
                case LanternAction.TeleportToDoor:
                    if (outDoor.HasValue && TryDoorJump(round, TripDoorTarget()!.Value, true))
                    {
                        _doorFallback = true;
                        _toDoorSince = Time.time;
                        _mode = Mode.ToDoor;
                        return true;
                    }
                    // Cannot walk out of the ship, and nobody is near to see it. Jump to the outside door.
                    LogWhere(IsAboard(round) ? "cannot leave the ship, jumping to the main entrance" : "cannot reach the entrance on foot, jumping to it");
                    _doorFallback = true;
                    _toDoorSince = Time.time;
                    Teleport(round.elevatorTransform.InverseTransformPoint(outDoor!.Value), false);
                    _mode = Mode.ToDoor;
                    return true;
                case LanternAction.Enter:
                    if (TripDoorTarget() is DoorTarget gate)
                    {
                        if (!DoorMayEnter(gate.Key)) { _plan.Rest(0.4f); return true; }
                        NoteDoorEntered(gate.Key);
                    }
                    LogWhere("entering the facility");
                    NoteDoorReached();
                    _toDoorSince = -1f;
                    Teleport(round.elevatorTransform.InverseTransformPoint(inDoor!.Value), true);
                    Celebrate(DanceReason.LanternInside);
                    return true;
                case LanternAction.Wander:
                    if (_mode != Mode.Inside) { _mode = Mode.Inside; _plan.Rest(1f); }
                    return true;
                case LanternAction.HoldBack:
                    return HoldTrip(round, outDoor);
                case LanternAction.FleeInside:
                    Flee(NearestMonster(turnBack + 1f) is EnemyAI m ? m.transform.position : transform.position);
                    return true;
                case LanternAction.TeleportHome:
                    if (InFacility && !ShipRecall.Active) BeginIndoorHome(round, "trip ended");
                    else TeleportToShipIfOutside();
                    return true;
            }
            return false;
        }
    }
}
