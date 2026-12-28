namespace GoodForBusiness.Logic
{
    /// <summary>A slime that carries a load home has the right of way at the deck and the door. Pure rules.</summary>
    public static class RightOfWay
    {
        /// <summary>Within this many metres of the door threshold, idle slimes are no obstacle to a carrier.</summary>
        public const float LastHopsMeters = 6f;

        public static bool InLastHops(float metersToDoor) => metersToDoor <= LastHopsMeters;

        /// <summary>An idle slime that is not mid-hop yields. A busy slime, a carrier or a hopping slime does not.</summary>
        public static bool Yields(bool otherBusy, bool otherCarrying, bool otherHopping) => !otherBusy && !otherCarrying && !otherHopping;

        /// <summary>Whether a refusal by another slime or by the door keep-out still applies to this hop.</summary>
        public static bool RefusalApplies(bool carrier, float metersToDoor, bool otherYields) =>
            !(carrier && InLastHops(metersToDoor) && otherYields);
    }

    /// <summary>Where a slime on a job aims on its way home. A grown slime that will not fly in aims at the ramp foot.</summary>
    public static class HomeWalk
    {
        /// <summary>True when the walk target is the ramp foot, not the deck point. Only a slime that flies home keeps the deck point.</summary>
        public static bool AimsAtRampFoot(bool returning, bool aboard, bool willFly, bool hasRoute, bool tooBigOnMap) =>
            returning && !aboard && !willFly && hasRoute && !tooBigOnMap;

        /// <summary>The slime flies in only when launching is on, it is not too big, it is not in the facility and no job owns it.</summary>
        public static bool WillFlyHome(bool launch, bool tooBig, bool returning, bool inFacility, bool jobBusy) =>
            launch && !tooBig && returning && !inFacility && !jobBusy;
    }

    /// <summary>Reports a refusal that lasts, once, after a time. A new reason reports again.</summary>
    public sealed class RefusalWatch
    {
        public const float ReportSeconds = 5f;
        private string? _reason;
        private float _since;
        private bool _reported;

        public void Reset() { _reason = null; _reported = false; }

        /// <summary>Feed the current refusal (null or empty for none). Returns true once when the same refusal passes the limit.</summary>
        public bool Tick(float now, string? reason, out float seconds)
        {
            seconds = 0f;
            if (string.IsNullOrEmpty(reason)) { Reset(); return false; }
            if (reason != _reason) { _reason = reason; _since = now; _reported = false; return false; }
            seconds = now - _since;
            if (_reported || seconds < ReportSeconds) return false;
            _reported = true;
            return true;
        }
    }
}
