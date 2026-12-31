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

        // The ordinary escape owns unsafe ticks. On safe ticks stage the last leg on the rear of the turret.
        internal bool ReadyForTurret(StartOfRound round, Turret turret, bool settled,
            ref Vector3? waitSpot, ref float nextSpot, out string side)
        {
            var pos = transform.position;
            var here = Flat2(pos);
            var zones = DangerScan.TurretZones();
            var target = DangerScan.TurretTargeting(this);
            bool targeted = target.HasValue && target.Value.Turret == turret;
            bool Covered(DangerZone z, (float x, float z) p) => DangerScan.Covered(z, new Vector3(p.x, pos.y, p.z), round);
            side = "outside its arc";
            foreach (var z in zones)
            {
                if (!DangerScan.IsZoneOf(z, turret)) continue;
                var others = new List<DangerZone>();
                foreach (var oz in zones) if (!DangerScan.IsZoneOf(oz, turret)) others.Add(oz);
                side = PorterTurretWait.Side(z, here);
                bool safe = DangerZones.Safe(zones, here, BodyRadius, Covered);
                bool ready = PorterTurretWait.CanApproach(settled, targeted, safe);
                if (ready && PorterTurretWait.CanWalkIn(z, here, BodyRadius, others)) return true;
                if (Time.time >= nextSpot)
                {
                    nextSpot = Time.time + 0.5f;
                    var points = new List<(float x, float z)>();
                    foreach (float radius in new[] { BodyRadius + 2f, 8f, 12f, z.Range + BodyRadius + 4f })
                        foreach (var ground in RingGround(round, radius, turret.transform.position))
                            points.Add(Flat2(ground));
                    if (PorterTurretWait.PickSpot(z, here, points, zones, BodyRadius, Covered, out var spot))
                    {
                        if (!waitSpot.HasValue || MonsterDistance(Flat2(waitSpot.Value), spot) > 1f)
                            _porter?.LogWait(PorterTurretWait.Side(z, spot), MonsterDistance(z.Pos, spot));
                        waitSpot = new Vector3(spot.x, pos.y, spot.z);
                    }
                    else waitSpot = null;
                }
                if (waitSpot.HasValue && MonsterDistance(here, Flat2(waitSpot.Value)) > 0.5f
                    && DangerZones.Safe(zones, Flat2(waitSpot.Value), BodyRadius, Covered))
                    return false;
                waitSpot = pos;
                // Keep the cone active until a safe approach opens.
                return false;
            }
            waitSpot = pos;
            return settled && !targeted;
        }

        private void EndTurretEscape(float now)
        {
            _te.Active = false;
            // The run clocks and door timers must not count the escape.
            _cooldownUntil = 0f;
            _toDoorSince = -1f;
            _moveAt = _legSince = now;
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
            var targeting = DangerScan.TurretTargeting(this);
            if (hit && Kind == SlimeType.Porter && _porter?.TrapTurret != null
                && DangerScan.TurretHitting(this, transform.position, out var h) && h.Turret == _porter.TrapTurret)
            {
                float escape = FindDangerSpot(round, "Turret", h.Origin, 0f, false, DangerScan.TurretZones(), out var spot)
                    ? MonsterDistance(Flat2(transform.position), spot) : float.PositiveInfinity;
                if (_porter.ShotAtTurret(escape)) hit = false;
                else hunted = null;
            }
            // Only the hunted turret is exempt, so a slime in fire still moves off.
            var skip = hunted;
            var zones = DangerScan.TurretZonesExcept(skip);
            if (targeting.HasValue && skip != null && targeting.Value.Turret == skip) targeting = null;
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
                // The turret whose fire the slime is in: the one that hit it, the one that aims at it, else the nearest zone that holds it.
                var from = pos;
                Turret? source = null;
                if (hit && DangerScan.TurretHitting(this, pos, out var hitter)) { from = hitter.Origin; source = hitter.Turret; }
                else if (targeting.HasValue) { from = targeting.Value.Origin; source = targeting.Value.Turret; }
                else if (DangerZones.Nearest(zones, me, body, (z, p) => DangerScan.Covered(z, new Vector3(p.x, pos.y, p.z), round), out int zi, out _))
                {
                    from = new Vector3(zones[zi].Pos.x, pos.y, zones[zi].Pos.z);
                    source = DangerScan.TurretOfZone(zones[zi]);
                }
                else if (zones.Count > 0) from = new Vector3(zones[0].Pos.x, pos.y, zones[0].Pos.z);
                string name = source != null ? "Turret #" + TurretAuraDriver.IdOf(source) : "Turret";
                MoveOffDanger(round, name, from, 0f, false, reason, DangerScan.TurretZones());
            }
            return true;
        }
    }
}
