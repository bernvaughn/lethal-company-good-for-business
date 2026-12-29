using GoodForBusiness.Logic;
using UnityEngine;

namespace GoodForBusiness.Slimes
{
    public partial class BusinessGooAI
    {
        /// <summary>Jump beside the target, or use the normal ship exit and walking route.</summary>
        private string? GoFast(StartOfRound round, Vector3 point, string why, System.Func<System.Collections.Generic.List<(float x, float z)>>? aim = null)
        {
            if (!InFacility && TrySuperJump(round, point, why, candidates: (aim ?? (() => BesideAim(point)))())) return null;
            return WalkOrLaunch(round, point, why);
        }

        // A rescue already tried its own landing rings. Continue on foot without another jump attempt.
        private string? WalkOrLaunch(StartOfRound round, Vector3 point, string why, bool rescue = false, bool changedLeg = false)
        {
            if (rescue && Hopping) return null;
            bool aboard = !IsTooBig && IsAboard(round);
            bool deck = IsTooBig && AtDeck(round);
            if (aboard && !ShipWalkMap.CanLeave(transform.position)) return LeaveByLaunchNow(round, LeaveReason.NoWalkRoute, why);
            float meters = 0f;
            if (deck && !NavLength(transform.position, point, out meters)) return DeckLaunch(round);
            if (!rescue)
            {
                if (_plan.Mode == TravelMode.Resting) _plan.SetGoal((point.x, point.z), false);
                return null;
            }

            // On open ground a straight walk is valid even without a nav mesh (BuildRescueCandidates).
            if (!RescueRoute.StartWalk(_plan, Flat2(point), changedLeg) || _rWalkLogged) return null;
            _rWalkLogged = true;
            bool nav = deck || NavLength(transform.position, point, out meters);
            string path = nav ? $"{meters:0} m (nav)" : $"{Flat(transform.position, point):0} m (straight)";
            string refusal = string.IsNullOrEmpty(_superJumpWhy) ? "unavailable" : _superJumpWhy;
            GoodForBusinessPlugin.Log.LogInfo($"[GoodForBusiness] Rescue Slime walks: jump refused ({refusal}), route {path}.");
            return null;
        }

        /// <summary>A too-big slime on the deck with no walk off hops out by the landing launch band.</summary>
        private string? DeckLaunch(StartOfRound round)
        {
            if (!LaunchEnabled) return "on the deck with no way off and launch is off";
            if (_sync == null || round.elevatorTransform == null) return "on the deck with no launch";
            string? shipWhy = LeaveShipWhy(round);
            if (shipWhy != null) return shipWhy;
            string busy = PorterLaunchBusy();
            if (busy.Length > 0) return "launch busy: " + busy;
            var (min, max) = LaunchBandNow(true);
            if (!TryFindLaunchSpot(round, min, max, true, out var spot, out bool usedFallback)) return "no ground it can hop from";
            BeginLaunch(round, spot, usedFallback, false, spotChecked: true);
            _lastLeaveLaunch = Time.time;
            GoodForBusinessPlugin.Log.LogInfo($"[GoodForBusiness] {Kind} Slime leaves the deck by launch (too big).");
            return null;
        }
    }
}
