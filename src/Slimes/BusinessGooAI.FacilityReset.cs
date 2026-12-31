using GoodForBusiness.Core;
using GoodForBusiness.Logic;
using UnityEngine;

namespace GoodForBusiness.Slimes
{
    /// <summary>
    /// A slime lives across moons. Everything it learned about one facility (ladders, climb ends, landing points, refusals, doors)
    /// is cleared when the landing changes, so the next facility starts clean.
    /// </summary>
    public partial class BusinessGooAI
    {
        private int _facilityLanding = int.MinValue;
        private float _insideSince = -1f;
        private float _tripStartAt = -1f;
        private bool _tripEntered;
        private string? _tripWhy;

        /// <summary>Host tick. Clears the per-facility state once per new landing.</summary>
        private void CheckFacilityLanding()
        {
            int landing = SlimeLaunch.LandingId;
            if (!FacilityState.Changed(_facilityLanding, landing)) return;
            _facilityLanding = landing;
            ResetFacilityState();
        }

        private void ResetFacilityState()
        {
            ClearRefused();
            _ladderTries.Reset();
            _ladderStall.Reset();
            _ladderGoal = Vector3.zero;
            _nextLadderTry = 0f;
            _routeCorners.Clear();
            _forcedTargets.Clear();
            _climbReal = true;
            _stallBackoffUntil = 0f;
            _stallBackoffAt = new Vector3(1e6f, 0f, 1e6f);
            _stallRepeats = 0;
            _indoorFailures = 0;
            _indoorRetries = 0;
            _lastIndoorMove = float.NegativeInfinity;
            if (_pt.Active) EndPlayerTrip(null, TripStop.Recall);
            _gh = new GrownHomeState();
            _startGoal = null;
            _doorFallback = false;
            _tripDoorSwap = false;
            _insideSince = -1f;
        }

        /// <summary>Logs the end of a trip once, with the reason. The tally counts it when the slime is aboard or gives up.</summary>
        private void NoteTripEnd(TripEndReason why) => _tripWhy ??= why.Text();

        /// <summary>The trip is over for a reason that is no success: counts it as abandoned, logs it once.</summary>
        private void AbandonTrip(TripEndReason why)
        {
            if (!_tallyOpen) return;
            _tallyOpen = false;
            _tripCounted = false;
            JobCourage.Tally.Abandon(Kind.ToString(), why.Text());
            LogTripEnd(why.Text());
        }

        private void LogTripEnd(string reason)
        {
            float secs = _tripStartAt >= 0f ? Time.time - _tripStartAt : 0f;
            ModLog.Debug(TripEnd.Line(Kind.ToString(), reason, secs, _tripEntered));
            _tripStartAt = -1f;
            _tripEntered = false;
            _tripWhy = null;
        }
    }
}
