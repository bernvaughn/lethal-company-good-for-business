using System.Collections.Generic;
using GoodForBusiness.Core;
using GoodForBusiness.Logic;
using GoodForBusiness.Patches;
using UnityEngine;

namespace GoodForBusiness.Slimes
{
    /// <summary>
    /// Host only. A slime leaves an active turret's zone: when the turret targets it, when it stands in the zone,
    /// and on the first turret hit. A slime on a job keeps the job and its load, like the job flee. The rules are in <see cref="TurretCone"/>.
    /// </summary>
    public partial class BusinessGooAI
    {
        private struct TurretEscapeState
        {
            public bool Active;
            public float Since, SafeSince, NextMove;
        }

        private TurretEscapeState _te;
        private float _turretHitAt = -99f;
        private const float TurretSafeSeconds = 1f;
        private const float TurretEscapeMaxSeconds = 20f;

        private bool TurretEscapeAllowed(StartOfRound round)
        {
            if (!IsServer || isEnemyDead || Captured || IsAway || IsFloating || InFacility || IsAboard(round) || ShipRecall.Active) return false;
            if (_holdHost || _dTarget != null || _gh.Active) return false;
            if (_hopper != null && _hopper.IsHopping) return false;
            return true;
        }

        /// <summary>The turret a too-big Porter goes to eat now, or null. That turret does not send it away.</summary>
        private Turret? HuntedTurret() => Kind == SlimeType.Porter && IsTooBig ? _porter?.HuntTurret : null;

        private void EndTurretEscape(float now)
        {
            _te.Active = false;
            // The run clocks and door timers must not count the escape.
            _cooldownUntil = 0f;
            _toDoorSince = -1f;
            _moveAt = _legSince = _pLegSince = now;
            _movePos = transform.position;
            _plan.Rest(0.1f);
        }

        /// <summary>Returns true while the escape owns the tick. <paramref name="hit"/> is set when a turret just hit the slime.</summary>
        private bool TickTurretEscape(StartOfRound? round, bool hit = false)
        {
            if (round == null) return false;
            float now = Time.time;
            if (!TurretEscapeAllowed(round)) { _te.Active = false; return false; }
            var hunted = HuntedTurret();
            var risk = hunted != null ? null : Kind == SlimeType.Scavenger ? Scav?.RiskTurret : (Kind == SlimeType.Porter || Kind == SlimeType.Forager) ? _porter?.RiskTurret : null;
            var skip = hunted ?? risk;
            var zones = DangerScan.TurretZonesExcept(skip);
            var targeting = DangerScan.TurretTargeting(this);
            if (targeting.HasValue && PorterTrapHunt.Exempt(true, skip != null, targeting.Value.Turret == skip)) targeting = null;
            if (hit && hunted != null && DangerScan.TurretHitting(this, transform.position, out var h) && PorterTrapHunt.Exempt(true, true, h.Turret == skip)) hit = false;
            if (zones.Count == 0 && !targeting.HasValue && !hit)
            {
                if (_te.Active) EndTurretEscape(now);
                return false;
            }
            var pos = transform.position;
            var me = Flat2(pos);
            var body = BodyRadius;
            bool inZone = !DangerZones.Safe(zones, me, body, (z, p) => DangerScan.Covered(z, new Vector3(p.x, pos.y, p.z), round));
            bool aimed = false;
            if (targeting.HasValue)
            {
                var t = targeting.Value;
                var fire = Quaternion.Euler(0f, -t.RotationRange / 3f, 0f) * t.AimForward;
                bool covered = Physics.Linecast(t.Aim, pos + Vector3.up * 0.5f, round.collidersAndRoomMaskAndDefault, QueryTriggerInteraction.Ignore);
                aimed = TurretCone.Targeted((t.Origin.x, t.Origin.z), t.Facing, (fire.x, fire.z), t.RotationRange, me, body, covered);
            }
            bool unsafeNow = hit || inZone || aimed;
            if (!_te.Active)
            {
                if (!unsafeNow) return false;
                _te.Active = true;
                _te.Since = now;
                _te.SafeSince = -1f;
                _te.NextMove = 0f;
                if (_hold.Active) ClearTripHold(false);
            }
            else if (unsafeNow) _te.SafeSince = -1f;
            else if (_te.SafeSince < 0f) _te.SafeSince = now;
            if ((_te.SafeSince >= 0f && now - _te.SafeSince >= TurretSafeSeconds) || now - _te.Since > TurretEscapeMaxSeconds)
            {
                EndTurretEscape(now);
                return false;
            }
            if (!unsafeNow) return true; // safe: let the slime reach its spot
            if (now >= _te.NextMove || hit)
            {
                _te.NextMove = now + 0.75f;
                string reason = hit ? "hit" : aimed ? "targeted" : "in its fire";
                var from = targeting.HasValue ? targeting.Value.Origin : zones.Count > 0 ? new Vector3(zones[0].Pos.x, pos.y, zones[0].Pos.z) : pos;
                MoveOffDanger(round, "Turret", from, 0f, false, reason, zones);
            }
            return true;
        }
    }
}
