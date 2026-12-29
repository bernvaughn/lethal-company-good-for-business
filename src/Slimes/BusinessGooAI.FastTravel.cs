using GoodForBusiness.Core;
using GoodForBusiness.Logic;
using UnityEngine;

namespace GoodForBusiness.Slimes
{
    public partial class BusinessGooAI
    {
        /// <summary>
        /// Host only. The one "get me to this point fast" call. The Rescue Slime asks it for its travel. It returns null when
        /// the slime set off, or the reason it could not.
        /// Today it walks, and it uses the launch from the ship or the deck when there is no walk out. The super jump
        /// task (Slimes super jump across long distances) takes this body over: the rescue calls only this method.
        /// </summary>
        internal string? GoFast(StartOfRound round, Vector3 point, string why)
        {
            if (!InFacility && TrySuperJump(round, point, why == "rescue" ? "to a wrapped player" : why)) return null;
            bool aboard = !IsTooBig && IsAboard(round);
            bool deck = IsTooBig && AtDeck(round);
            if (aboard && !ShipWalkMap.CanLeave(transform.position)) return LeaveByLaunchNow(round, LeaveReason.NoWalkRoute, why);
            if (deck && !NavLength(transform.position, point, out _)) return DeckLaunch(round);
            if (_plan.Mode == TravelMode.Resting) _plan.SetGoal((point.x, point.z), false);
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
            BeginLaunch(round, spot, usedFallback, false);
            _lastLeaveLaunch = Time.time;
            GoodForBusinessPlugin.Log.LogInfo("[GoodForBusiness] Rescue Slime leaves the deck by launch (too big).");
            return null;
        }
    }
}
