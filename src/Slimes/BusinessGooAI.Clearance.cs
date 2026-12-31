using GoodForBusiness.Logic;
using UnityEngine;

namespace GoodForBusiness.Slimes
{
    /// <summary>
    /// A too-big slime outside keeps its whole body clear of buildings, walls and large props, also those another mod
    /// spawned (the casino). Spots are tested live with a physics sphere (see BuildingProbe); a slime that overlaps one anyway
    /// moves out to the nearest clear spot.
    /// </summary>
    public partial class BusinessGooAI
    {
        private float _buildingCheckAt;
        private bool _noClearLogged;

        private float BuildingTestRadius => BuildingClearance.TestRadius(BodyRadius, BuildingProbe.Clearance);

        /// <summary>True when this is a too-big slime and its body at this ground point overlaps a building.</summary>
        private bool BodyBlockedAt(Vector3 ground) => IsTooBig && BuildingProbe.Blocked(ground, BuildingTestRadius, transform, out _);

        /// <summary>True when this slime's whole body fits at the ground point (sphere and column test).</summary>
        internal bool BodyFitsAt(Vector3 ground) => LandingSpotClear(ground, BodyRadius, out _);

        /// <summary>The Casino Slime's chip bag waits for the entrance (see CasinoRunner). Not saved.</summary>
        internal bool CasinoChipPending { get; set; }

        /// <summary>True for a too-big slime when an outward landing spot fails the one body-clear test (sphere and column). Landing paths only.</summary>
        private bool LandingSpotBlockedAt(Vector3 ground) => IsTooBig && !LandingSpotClear(ground, BodyRadius, out _);

        /// <summary>
        /// The one test of an outward landing spot for a too-big body: the lifted sphere of the live check, then the column test of
        /// every solid collider on any layer (Default included) with the plan margin. A spot that fails is never used.
        /// </summary>
        internal bool LandingSpotClear(Vector3 ground, float radius, out Collider? hit)
        {
            hit = null;
            if (BuildingProbe.Blocked(ground, BuildingClearance.TestRadius(radius, BuildingProbe.Clearance), transform, out hit)) return false;
            return !BuildingProbe.ColumnBlocked(ground, radius, BodyClear.PlanMargin, transform, out hit);
        }

        /// <summary>The nearest ground spot around a point where the whole body fits. Outside the hull, the door lane and water.</summary>
        private bool NearestClearSpot(Vector3 from, out Vector3 spot)
        {
            spot = default;
            var round = StartOfRound.Instance;
            if (round == null) return false;
            float r = BuildingTestRadius;
            bool found = BuildingClearance.NearestClear((from.x, from.z), r, BuildingClearance.MaxSearch(r),
                pt => ProbedGround.Sample(new Vector3(pt.x, from.y, pt.z), 3f, out var g) ? (true, g.y) : (false, 0f),
                (c, rad) => BuildingProbe.Blocked(new Vector3(c.x, c.y - HopLanding.OutsideBodyLift(rad), c.z), rad, transform, out _),
                pt =>
                {
                    var w = new Vector3(pt.x, from.y, pt.z);
                    if (GoodForBusinessAPI.IsWanderBlocked(w) || WaterSurface.TryFind(w, w.y, out _)) return false;
                    if (InDoorLane(round, w, BodyRadius)) return false;
                    if (round.elevatorTransform != null && ShipHullBox.TryGet(round, out var kmin, out var kmax))
                    {
                        var l = round.elevatorTransform.InverseTransformPoint(w);
                        if (HullKeepOut.Inside((l.x, l.z), kmin, kmax, BodyRadius)) return false;
                    }
                    return true;
                }, out var s);
            if (!found) return false;
            spot = new Vector3(s.x, s.y, s.z);
            return true;
        }

        /// <summary>Host only. A stuck Porter with cargo hops toward the door stand point. The cargo rides on its carry points.</summary>
        internal bool PorterHopToward(Vector3 goal) =>
            _hopper != null && !_hopper.IsHopping
            && _hopper.TryHopToward(goal, new HopRules { Outside = true, KeepOutOfRoom = true, BuildingClearance = IsTooBig ? Mathf.Max(0.01f, BuildingProbe.Clearance) : 0f });

        /// <summary>Host only. Every few seconds a too-big slime outside that overlaps a building moves to the nearest clear spot.</summary>
        /// <summary>A Porter with cargo near the doorway: the stuck rule owns it. A teleport of 8 to 11 m would only undo its approach.</summary>
        private bool PorterCarryingNearShip(StartOfRound round)
        {
            var run = Porter;
            if (run == null || !run.Active || run.CarriedCount == 0) return false;
            return CargoDoor.TryGet(this, round, out var door) && Flat(transform.position, door.Threshold) <= PorterStuck.SpitReachMeters;
        }

        private void BuildingClearTick(StartOfRound round)
        {
            if (!IsTooBig || Time.time < _buildingCheckAt) return;
            if (InFacility || IsAway || Captured || isEnemyDead || IsFloating || InChain || JobBusy || PorterCarryingNearShip(round)) return;
            if (!round.shipHasLanded || round.inShipPhase || round.shipIsLeaving || round.elevatorTransform == null) return;
            if (SlimeLaunch.IsLaunching(_sync) || (_hopper != null && _hopper.IsHopping) || IsAboard(round) || AtDeck(round)) return;
            _buildingCheckAt = Time.time + BuildingClearance.CheckSeconds;
            var pos = transform.position;
            if (!ProbedGround.Sample(pos, 4f, out var ground)) ground = pos;
            if (!BuildingProbe.Blocked(ground, BuildingTestRadius, transform, out var hit) || hit == null) { _noClearLogged = false; return; }
            if (!BeginSearch(out var turn))
            {
                _buildingCheckAt = 0f;
                return;
            }
            using var search = turn;
            if (!NearestClearSpot(pos, out var spot))
            {
                if (!_noClearLogged && ModLog.DebugOn)
                    ModLog.Debug($"Slime overlaps {hit.name} but no clear spot is near ({Kind}).");
                _noClearLogged = true;
                return;
            }
            _noClearLogged = false;
            float d = Flat(pos, spot);
            float hopMax = HopLength.Range(SizeConfig.StageScale(SizeStage.Value), GoodForBusinessPlugin.ModConfig.HopLengthMultiplier.Value).max;
            var how = BuildingClearance.MoveFor(d, hopMax, BodyRadius);
            if (ModLog.DebugOn)
                ModLog.DebugEvery(BuildingClearance.MovedLine(hit.name, LayerMask.LayerToName(hit.gameObject.layer), d, Porter != null ? Porter.CarriedCount : 0) + $" ({Kind}, {how.ToString().ToLowerInvariant()})");
            _stuck.Reset();
            var ship = round.elevatorTransform;
            if (how == ClearMove.Hop && _hopper != null
                && _hopper.TryHopToward(spot, new HopRules { Outside = true, KeepOutOfRoom = true, NoSqueeze = true, BuildingClearance = Mathf.Max(0.01f, BuildingProbe.Clearance) })) return;
            if (how != ClearMove.Teleport && _hopper != null)
            {
                SqueezeClientRpc(ship.InverseTransformPoint(pos), ship.InverseTransformPoint(spot), false, false);
                return;
            }
            Teleport(ship.InverseTransformPoint(spot), false);
        }
    }
}
