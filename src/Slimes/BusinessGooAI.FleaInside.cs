using GameNetcodeStuff;
using GoodForBusiness.Core;
using GoodForBusiness.Logic;
using UnityEngine;

namespace GoodForBusiness.Slimes
{
    /// <summary>
    /// Host only. The door half of a Rescue Slime that goes into the facility for a Snare Flea on a player. <see cref="FleaComeHost"/> decides
    /// who goes and ends the trip. Outside: to the door (super jump in stages, or on foot), in, then <see cref="FleaTarget"/> and
    /// <see cref="FleaComeTick"/> walk to the player.
    /// </summary>
    public partial class BusinessGooAI
    {
        private enum FleaTripPhase { None, ToDoor, Inside }

        private FleaTripPhase _fiPhase;
        private int _fiId;
        private Vector3 _fiOut, _fiIn;
        private PlayerControllerB? _fiPlayer;
        private float _fiMoveAt;
        private Vector3 _fiMovePos;

        internal bool FleaTripActive => _fiPhase != FleaTripPhase.None;
        internal bool FleaTripOutside => _fiPhase == FleaTripPhase.ToDoor;
        internal bool FleaTripArrivedInside => _fiPhase == FleaTripPhase.Inside;

        /// <summary>Another job of this slime owns it now.</summary>
        internal bool FleaTripBusyElsewhere => _rActive || _gh.Active || _rTarget >= 0;

        internal void BeginFleaTrip(PlayerControllerB player, int entranceId, Vector3 inside, Vector3 outside)
        {
            _fiPhase = FleaTripPhase.ToDoor;
            _fiId = entranceId;
            _fiIn = inside;
            _fiOut = outside;
            _fiPlayer = player;
            _fiMovePos = transform.position;
            _fiMoveAt = Time.time;
            _mode = Mode.ToDoor;
            _toDoorSince = Time.time;
            SetGoal3(outside, false);
        }

        internal void EndFleaTrip()
        {
            var phase = _fiPhase;
            _fiPhase = FleaTripPhase.None;
            _fiPlayer = null;
            FleaTarget = null;
            _fleaArrived = false;
            _toDoorSince = -1f;
            if (phase == FleaTripPhase.None || isEnemyDead) return;
            var round = StartOfRound.Instance;
            if (phase == FleaTripPhase.Inside && InFacility && round != null) { BeginIndoorHome(round, "Snare Flea trip ended"); return; }
            if (_mode == Mode.ToDoor) _mode = InFacility ? Mode.Inside : Mode.Idle;
            _plan.Rest(1f);
        }

        /// <summary>True while the slime goes to the door. Handles the door steps; returns true when it owns the tick.</summary>
        private bool FleaInsideTick()
        {
            if (_fiPhase != FleaTripPhase.ToDoor || _fiPlayer == null) return false;
            var round = StartOfRound.Instance;
            if (round == null || round.elevatorTransform == null) return false;
            var pos = transform.position;
            if (Hopping || Flat(pos, _fiMovePos) > 1f) { _fiMovePos = pos; _fiMoveAt = Time.time; }

            if (Flat(pos, _fiOut) <= TargetRadius + 2.5f && !Hopping)
            {
                var gate = ScavDoorTarget(_fiId, _fiOut);
                if (!DoorMayEnter(gate.Key)) { _plan.Rest(0.4f); return true; }
                string player = _fiPlayer.playerUsername ?? "?";
                ModLog.Debug(FleaInsideTrip.AtDoorLine(player, gate.Label));
                NoteDoorEntered(gate.Key);
                ScavEnter(round, _fiIn);
                _fiPhase = FleaTripPhase.Inside;
                FleaTarget = _fiPlayer;
                float left = NavLength(_fiIn, _fiPlayer.transform.position, out float len) ? len : Flat(_fiIn, _fiPlayer.transform.position);
                ModLog.Debug(FleaInsideTrip.InsideLine(player, left));
                return true;
            }

            _mode = Mode.ToDoor;
            if (Hopping) return true;
            bool stuck = Time.time - _fiMoveAt > 8f;
            if (stuck)
            {
                _fiMoveAt = Time.time;
                if (TryDoorJump(round, ScavDoorTarget(_fiId, _fiOut), true, urgent: true)) return true;
                ModLog.Debug("Rescue Slime cannot reach the " + DoorLanding.Label(_fiId) + " on foot or by jump for the Snare Flea, jumping to it unseen.");
                ScavTeleportOutside(round, _fiOut);
                return true;
            }
            if (TryDoorJump(round, ScavDoorTarget(_fiId, _fiOut), false, urgent: true)) return true;
            if (IsAboard(round)) { WalkOrLaunch(round, _fiOut, "to the entrance for a Snare Flea"); _mode = Mode.ToDoor; }
            if (_plan.Mode == TravelMode.Resting || _goal3 == null || Flat(_goal3.Value, _fiOut) > 1.5f) SetGoal3(_fiOut, false);
            return true;
        }
    }
}
