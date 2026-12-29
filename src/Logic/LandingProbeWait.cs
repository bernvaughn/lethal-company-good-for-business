using System;

namespace GoodForBusiness.Logic
{
    public static class LandingProbeWait
    {
        // The budget already excludes the touchdown margin. Leave one frame and time to plan.
        public static float Reserve(int count) =>
            LaunchPath.MaxSeconds + Math.Max(0, count - 1) * DescentLaunch.MinGap + 0.1f;

        public static bool ShouldWait(bool navMeshAtFoot, bool probeBuilding, bool hasGround, float budgetSeconds, int count, bool landed) =>
            !navMeshAtFoot && !landed && (probeBuilding || !hasGround) && budgetSeconds > Reserve(count);

        public static bool Late(float planSeconds) => planSeconds > 3f;

        public static string Line(float planSeconds, float waited, string reason, float? startDelay,
            int jobs, int frames, double workMs, double longestMs, string columns)
        {
            string start = startDelay.HasValue ? FormattableString.Invariant($"{startDelay:0.00} s") : "idle";
            return FormattableString.Invariant($"Landing launch: plan at {planSeconds:0.00} s after descent start, waited {waited:0.00} s ({reason}), probe start {start}, {jobs} jobs, {frames} frames, work {workMs:0} ms, longest slice {longestMs:0.0} ms, column write {columns}");
        }
    }
}
