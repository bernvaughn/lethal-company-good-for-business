using GoodForBusiness.Logic;
using UnityEngine;

namespace GoodForBusiness.Slimes
{
    /// <summary>
    /// No slime rests in a doorway or a narrow opening of the ship. A slime that ends a move inside one leaves it within a
    /// second. With no free spot it holds the pass-size pose, so a player is never shut in or out.
    /// </summary>
    public partial class BusinessGooAI
    {
        private const float OpeningCheckSeconds = 0.5f;
        private float _nextOpeningCheck;
        private int _keepRoomBuild = -1;
        private bool _noOpeningSpotLogged;

        private void SetOpeningHold(float width)
        {
            if (_hopper == null || Mathf.Approximately(_hopper.OpeningHoldWidth.Value, width)) return;
            _hopper.OpeningHoldWidth.Value = width;
        }

        /// <summary>The position test of ClearOpening. The nap gate uses it too.</summary>
        private bool OpeningMustClear(StartOfRound round, out float width)
        {
            width = 0f;
            return Movable(round) && ShipWalkMap.Ready && !ShipClearance.DoorZone(transform.position, BodyRadius)
                && ShipWalkMap.OverlapsOpening(transform.position, BodyRadius, out width);
        }

        /// <summary>Host only. A slime resting where its body overlaps an opening moves to the nearest free spot where the whole body fits.</summary>
        internal void ClearOpening(StartOfRound round)
        {
            if (!IsServer || _hopper == null) return;
            if (_hopper.IsHopping || !Movable(round) || !ShipWalkMap.Ready) { SetOpeningHold(0f); return; }
            if (Time.time < _nextOpeningCheck) return;
            _nextOpeningCheck = Time.time + OpeningCheckSeconds;
            if (Time.time < _squeezeUntil) return;
            var pos = transform.position;
            float r = BodyRadius;
            if (ShipClearance.DoorZone(pos, r)) return; // the ship's exit door has its own rule (ClearDoorway)
            if (!ShipWalkMap.OverlapsOpening(pos, r, out float width)) { SetOpeningHold(0f); _noOpeningSpotLogged = false; return; }
            if (CrowdResting(round)) { SetOpeningHold(width); return; }
            if (!BeginSearch(out var turn))
            {
                _nextOpeningCheck = 0f;
                SetOpeningHold(width);
                return;
            }
            using var search = turn;
            var heading = _hopper.HopDirection;
            if (heading.sqrMagnitude < 0.01f && _goal3.HasValue) heading = _goal3.Value - pos;
            heading.y = 0f;
            string suffix = $", opening {width:0.00} m, body {2f * r:0.00} m";
            float probe = TargetProbe;
            float tr = TargetRadius;
            var discs = SlimeHopper.CollectDiscs(transform);
            if (ShipWalkMap.OpeningExit(pos, tr, heading,
                    p => HopTargets.IsClear((p.x, p.z), tr, discs) && ShipClearance.IsBodyClear(p, p.y, tr, probe, transform, out _)
                        && !ShipDoorGate.Blocks(round, pos, p, DoorCross.Nudge, false),
                    out var spot)
                && MoveTo(spot, "cleared an opening", suffix))
            {
                _crowd.Success();
                SetOpeningHold(0f);
                return;
            }
            bool crowd = EligibleForCrowdRest(round);
            if (RescueNear(pos, "cleared an opening", true, crowd: crowd))
            {
                _crowd.Success();
                SetOpeningHold(0f);
                return;
            }
            if (crowd) CrowdFail();
            if (!_noOpeningSpotLogged && ModLog.DebugOn)
                ModLog.Debug($"Slime in an opening has no free spot ({Kind}){suffix}. It holds pass size.");
            _noOpeningSpotLogged = true;
            SetOpeningHold(width);
        }

        /// <summary>The home point, kept in the room the body reaches without squeezing (rule 4). A slime wider than an inner door keeps to its room.</summary>
        private Vector3 KeepRoomHome(StartOfRound round, Vector3 home)
        {
            if (!ShipWalkMap.Ready || InFacility || IsAway || !IsAboard(round)) return home;
            if (!ShipWalkMap.KeepRoomSpot(transform.position, home, BodyRadius, out var spot, out float door)) return home;
            if (_keepRoomBuild != ShipWalkMap.BuildId)
            {
                _keepRoomBuild = ShipWalkMap.BuildId;
                if (ModLog.DebugOn)
                    ModLog.Debug($"Slime keeps to its room: inner door {door:0.00} m, body {2f * BodyRadius:0.00} m.");
            }
            return spot;
        }
    }
}
