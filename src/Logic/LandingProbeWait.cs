using System.Globalization;

namespace GoodForBusiness.Logic
{
    /// <summary>When the landing launch waits for the ground probe, and the log line for that wait.</summary>
    public static class LandingProbeWait
    {
        /// <summary>The launch no longer waits when the budget falls to this.</summary>
        public const float MinBudgetSeconds = 3f;

        public static bool ShouldWait(bool probeBuilding, bool hasGround, float budgetSeconds, bool landed)
            => (probeBuilding || !hasGround) && budgetSeconds > MinBudgetSeconds && !landed;

        public static string Line(float waitedSeconds, float sinceDescentSeconds, bool probeDone, bool hasGround)
        {
            var c = CultureInfo.InvariantCulture;
            string end = !probeDone ? "probe still building, launched to keep the touchdown budget"
                : hasGround ? "probe done"
                : "no ground near the ramp foot";
            return string.Format(c, "Landing launch waited {0:0.0} s for the ground probe (plan at {1:0.0} s after descent start, {2})", waitedSeconds, sinceDescentSeconds, end);
        }
    }
}
