using System.Collections.Generic;
using GoodForBusiness.Logic;
using UnityEngine;
using UnityEngine.AI;

namespace GoodForBusiness.Slimes
{
    public partial class BusinessGooAI
    {
        private readonly StandoffWatch _standoff = new StandoffWatch();
        /// <summary>The slime the next hop passes through (set by a standoff, used by one hop search, then cleared).</summary>
        private ulong _passThroughId;
        private (float x, float z) _narrowSpot;
        private int _narrowCount;

        /// <summary>True while this slime is hidden inside a shaft crossing. Other slimes' hops ignore it.</summary>
        internal bool InShaftCross => _shaft.Phase != ShaftPhase.None;

        private bool BusyForRight => JobBusy || (Porter != null && Porter.Active);

        /// <summary>
        /// Host only, indoors. A refusal by other slimes: the slime with the right of way passes through, the other backs off.
        /// True when the tick is used up (the slime rests).
        /// </summary>
        private bool StandoffRefused(StartOfRound round, HopRefusal why)
        {
            if (why != HopRefusal.OtherSlime || _hopper == null)
            {
                if (why != HopRefusal.OtherSlime) _standoff.Reset();
                return false;
            }
            ulong id = _hopper.LastSlimeBlocker;
            if (id == 0UL) return false;
            bool otherBusy = false;
            foreach (var h in SlimeHopper.All)
            {
                var ai = h != null ? h.GetComponent<BusinessGooAI>() : null;
                if (ai != null && ai.NetworkObjectId == id) { otherBusy = ai.BusyForRight; break; }
            }
            var step = _standoff.Note(Time.time, id, SlimeStandoff.HasRightOfWay(NetworkObjectId, id, BusyForRight, otherBusy));
            if (_standoff.FailedTryDue(Time.time)) IndoorStalled(round);
            switch (step)
            {
                case StandoffStep.PassThrough:
                    _passThroughId = id;
                    ModLog.DebugRepeat("standoff|" + NetworkObjectId, $"Slime passes through slime #{id} for one hop ({Kind}, standoff).");
                    _plan.Rest(0.05f);
                    return true;
                case StandoffStep.Wait:
                    LogBlocked(round, why);
                    _plan.Rest(_standoff.WaitSeconds);
                    return true;
                default:
                    return false;
            }
        }

        /// <summary>
        /// Host only, indoors. After a PathBlocked or BodyBlocked refusal with a measured opening: count it, and after two at one
        /// spot slip past the opening with a scripted squeeze hop. It never changes the configured squeeze rule.
        /// </summary>
        private bool TrySlip(StartOfRound round, Vector3 pos, Vector3 hopGoal, float maxHop, HopRefusal why)
        {
            if (!InFacility || IsTooBig || _hopper == null || _hopper.IsHopping || why == HopRefusal.None) return false;
            if (why != HopRefusal.PathBlocked && why != HopRefusal.BodyBlocked) { _narrowCount = 0; return false; }
            float opening = Mathf.Max(_lastNarrow, _hopper.LastNarrowOpening);
            if (opening <= 0f) return false;
            var here = (pos.x, pos.z);
            float dx = here.Item1 - _narrowSpot.x, dz = here.Item2 - _narrowSpot.z;
            if (_narrowCount == 0 || dx * dx + dz * dz > 1.5f * 1.5f) { _narrowSpot = here; _narrowCount = 0; }
            _narrowCount++;
            var dir = hopGoal - pos;
            dir.y = 0f;
            if (dir.sqrMagnitude < 0.01f) return false;
            float r = _hopper.Radius;
            // Past the opening: the next point, and a body length beyond it, but never farther than one hop.
            var aim = pos + dir.normalized * Mathf.Min(maxHop, dir.magnitude + 2f * r + 0.5f);
            bool onMesh = NavMesh.SamplePosition(aim, out var hit, 1f, NavMesh.AllAreas) && Mathf.Abs(hit.position.y - pos.y) <= 1.5f;
            var path = new NavMeshPath();
            bool complete = onMesh && NavMesh.CalculatePath(pos, hit.position, NavMesh.AllAreas, path) && path.status == NavMeshPathStatus.PathComplete;
            float meters = onMesh ? Flat(pos, hit.position) : 0f;
            float pathLen = 0f;
            if (complete)
                for (int i = 1; i < path.corners.Length; i++) pathLen += Vector3.Distance(path.corners[i - 1], path.corners[i]);
            complete = complete && pathLen <= meters * 1.6f + 0.5f; // a detour means the opening is not the way
            bool pathClear = false, openingFree = false;
            if (complete)
            {
                var discs = SlimeHopper.CollectDiscs(transform, pos.y, h => h.InShaft);
                pathClear = Squeeze.SegmentClear(here, (hit.position.x, hit.position.z), r * Squeeze.BoxShare, discs) && !PlayerWithin(hit.position, ShaftRoute.PlayerClearMeters);
                var mid = (pos + hit.position) * 0.5f;
                openingFree = pathClear && OpeningClaims.Shared.TryClaim(GetInstanceID(), mid.x, mid.z, Time.time, DoorSqueeze.TotalSeconds + 0.2f);
            }
            if (!Squeeze.SlipAllowed(true, why, opening, _narrowCount, complete, meters, maxHop, pathClear, openingFree)) return false;
            var ship = round.elevatorTransform;
            if (ship == null) return false;
            _narrowCount = 0;
            _standoff.Reset();
            _ladderStall.Reset();
            _stuck.NoteHop();
            _plan.HopStarted();
            ModLog.Debug($"Slime slips through ({Kind}): opening {opening:0.00} m, needs {Squeeze.NeededOpening(r, GoodForBusinessPlugin.ModConfig.SqueezeMinOpening.Value):0.00} m, body {2f * r:0.00} m.");
            ShaftHopClientRpc(ship.InverseTransformPoint(pos), ship.InverseTransformPoint(hit.position));
            return true;
        }
    }
}
