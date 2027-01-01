using GoodForBusiness.Logic;
using GoodForBusiness.Patches;
using UnityEngine;

namespace GoodForBusiness.Slimes
{
    public partial class BusinessGooAI
    {
        // A too-big slime rests beside the hull while the ship is landed, never on the deck in front of the exit door.
        private Vector3? _restSpotLocal;
        private int _restLanding = -1;
        private bool _noRestLogged;
        private TooBigRest.DoorWatch _doorWatch;
        private float _nextRestCheck;
        private int _restFails;
        private int _restFailLanding;

        private static bool RestOnGround(StartOfRound round) =>
            TooBigRest.OnGround(round.shipHasLanded, round.shipIsLeaving, round.inShipPhase, ShipRecall.Active, ShipRecall.SecondsLeft);

        /// <summary>Home of a too-big slime: the rest spot while the ship is on the ground, else the deck.</summary>
        private Vector3 TooBigHome(StartOfRound round)
        {
            if (RestOnGround(round) && TooBigRestSpot(round, out var spot)) return spot;
            return DeckWorld(round);
        }

        private bool AtRest(StartOfRound round) =>
            RestOnGround(round) && _restSpotLocal.HasValue && round.elevatorTransform != null
            && Flat(transform.position, round.elevatorTransform.TransformPoint(_restSpotLocal.Value)) <= 2f;

        private bool DoorClearLocal(StartOfRound round, Vector3 world, float r)
        {
            var ship = round.elevatorTransform;
            if (ship == null || !ShipHullBox.TryGet(round, out var hmin, out var hmax) || ShipExit.Get(round) == null) return true;
            var lf = ship.InverseTransformPoint(RampFoot(round));
            var dir = LaneDir(lf, hmin, hmax);
            var th = ShipExit.Get(round)!.Threshold;
            var lp = ship.InverseTransformPoint(world);
            return TooBigRest.ClearOfDoor((lp.x, lp.z), (th.x, th.z), (lf.x, lf.z), (dir.x, dir.y), r);
        }

        /// <summary>Host (and clients, from the cache). The ground rest spot beside the hull for this too-big slime. Cached per landing.</summary>
        private bool TooBigRestSpot(StartOfRound round, out Vector3 world)
        {
            world = default;
            var ship = round.elevatorTransform;
            if (ship == null || !round.shipHasLanded) return false;
            int id = SlimeLaunch.LandingId;
            float r = BodyRadius;
            if (_restLanding == id && _restSpotLocal.HasValue)
            {
                world = ship.TransformPoint(_restSpotLocal.Value);
                if (!BodyBlockedAt(world) || Time.time < _nextRestCheck) return true;
            }
            if (!IsServer) return false;
            if (_restLanding == id && !_restSpotLocal.HasValue && Time.time < _nextRestCheck) return false;
            _nextRestCheck = Time.time + 2f;
            var tally = new TooBigRest.RejectTally();
            if (_restFailLanding != id) { _restFailLanding = id; _restFails = 0; }
            float widen = Mathf.Min(RestWiden.MaxMeters, _restFails * RestWiden.StepMeters);
            if (!TryPickLaunchedSpot(round, true, out var spot, tally, p => DoorClearLocal(round, p, r), widen))
            {
                if (DriveDeadline.Expired) { _nextRestCheck = 0f; return false; }
                _restFails++;
                if (_restLanding != id) _noRestLogged = false;
                _restLanding = id;
                _restSpotLocal = null;
                if (!_noRestLogged && ModLog.DebugOn)
                    ModLog.Debug($"Too-big slime has no rest spot ({Kind}): {tally.Describe()}. It stays where it is.");
                _noRestLogged = true;
                return false;
            }
            _restLanding = id;
            _noRestLogged = false;
            _restSpotLocal = ship.InverseTransformPoint(spot);
            if (ModLog.DebugOn)
                ModLog.Debug($"Too-big slime rest spot ({Kind}): ship-local ({_restSpotLocal.Value.x:0.0}, {_restSpotLocal.Value.z:0.0}), {ShipHullBox.Distance(round, spot):0.0} m from the hull, body {r:0.0} m.");
            world = spot;
            return true;
        }

        /// <summary>The position test of ClearDoorTooBig: a too-big slime in the exit door, its lane or the deck spot. The nap gate uses it too.</summary>
        private bool TooBigDoorMustClear(StartOfRound round)
        {
            if (!IsTooBig || !RestOnGround(round) || round.elevatorTransform == null) return false;
            float r = BodyRadius;
            return ShipClearance.DoorZone(transform.position, r) || InDoorLane(round, transform.position, r)
                || !DoorClearLocal(round, transform.position, r) || AtDeck(round);
        }

        /// <summary>Host only. A too-big slime in the exit door, on the stairs or in the lane for more than 1 s goes to its rest spot.</summary>
        internal void ClearDoorTooBig(StartOfRound round)
        {
            if (!IsServer || !IsTooBig || isEnemyDead || Captured || IsAway || InFacility || _hopper == null) return;
            if (Time.time < _nextDoorCheck) return;
            _nextDoorCheck = Time.time + 0.5f;
            if (!RestOnGround(round) || round.elevatorTransform == null) { _doorWatch.Reset(); return; }
            if (_launchedLanding != SlimeLaunch.LandingId && LaunchEnabled) { _doorWatch.Reset(); return; }
            if (_hopper.IsHopping || ShipChainHost.Holds(this) || Time.time < _squeezeUntil || Time.time < _showUntil || CarryingHome || _wasFloating)
            { _doorWatch.Reset(); return; }
            float r = BodyRadius;
            bool inDoor = TooBigDoorMustClear(round);
            bool rescuing = Kind == Core.SlimeType.Rescue && (_rTarget >= 0 || Time.time < _rHoldUntil);
            if (!_doorWatch.Update(inDoor, Time.time, rescuing)) return;
            if (!TooBigRestSpot(round, out var rest)) return;
            if (MoveTo(rest, "cleared an opening", $", exit door, body {r:0.0} m"))
            {
                _doorWatch.Reset();
                _plan.Rest(1f);
                _mode = LaunchEnabled ? Mode.Out : Mode.Idle;
            }
        }

        private float _nextDoorCheck;
    }
}
