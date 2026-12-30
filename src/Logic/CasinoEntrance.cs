using System;
using System.Globalization;

namespace GoodForBusiness.Logic
{
    public enum EntranceSpot { Landing = 0, FootOfSteps = 1 }

    /// <summary>What the too-big Casino Slime does with its chip bag.</summary>
    public enum ChipPlan { None = 0, Wait = 1, SpitAtEntrance = 2, SpitBeside = 3 }

    /// <summary>
    /// Where a too-big Casino Slime stops in front of the casino, when it counts as arrived, and when it makes its chip bag. No Unity types.
    /// The landing is the ground in front of the columns. A body that cannot stand there, or that cannot get up the steps, stops at
    /// a set spot at the foot of the steps instead.
    /// </summary>
    public static class CasinoEntrance
    {
        public const float ReachMeters = 2.5f;
        public const float HeightTolerance = 0.8f;
        /// <summary>Ground this far under the landing is the foot of the steps.</summary>
        public const float StepDropMeters = 0.9f;
        public const float SearchMeters = 14f;
        public const float SearchStep = 0.5f;
        /// <summary>A visit that has not started after this long: the chip bag is made beside the slime, as before.</summary>
        public const float ChipFallbackSeconds = 180f;

        /// <summary>The landing when the body fits there and the climb did not fail; else the foot of the steps.</summary>
        public static EntranceSpot Choose(bool bodyFitsLanding, bool climbFailed) =>
            bodyFitsLanding && !climbFailed ? EntranceSpot.Landing : EntranceSpot.FootOfSteps;

        /// <summary>The slime has stopped at its spot: close in the plane and at the height of the spot (below the steps is not the landing).</summary>
        public static bool Arrived(float flatMeters, float heightDiff) =>
            flatMeters <= ReachMeters && Math.Abs(heightDiff) <= HeightTolerance;

        /// <summary>
        /// The foot of the steps: walking from the landing toward the slime, the first ground that lies <see cref="StepDropMeters"/> or more under
        /// the landing, then one body radius and a little more further out. False when no such ground lies in the search distance.
        /// </summary>
        public static bool FindFoot((float x, float y, float z) landing, (float x, float z) toward, float bodyRadius,
            Func<(float x, float z), float?> groundY, out (float x, float y, float z) spot)
        {
            spot = default;
            float dx = toward.x - landing.x, dz = toward.z - landing.z;
            float len = (float)Math.Sqrt(dx * dx + dz * dz);
            if (len < 0.01f) return false;
            dx /= len; dz /= len;
            for (float t = SearchStep; t <= SearchMeters; t += SearchStep)
            {
                var p = (landing.x + dx * t, landing.z + dz * t);
                var y = groundY(p);
                if (!y.HasValue || y.Value > landing.y - StepDropMeters) continue;
                float back = t + bodyRadius + 0.5f;
                var q = (landing.x + dx * back, landing.z + dz * back);
                var qy = groundY(q);
                if (qy.HasValue && Math.Abs(qy.Value - y.Value) <= 0.5f) spot = (q.Item1, qy.Value, q.Item2);
                else spot = (p.Item1, y.Value, p.Item2);
                return true;
            }
            return false;
        }

        /// <summary>The entrance step is there to be jumped: close to the door and 0.8 to 2.5 m below it. The jump starts at once, with no stall first.</summary>
        public const float StepJumpFlatMeters = 3.5f;
        public static bool JumpAtStep(float flatToDoor, float doorAboveSlime) =>
            flatToDoor <= StepJumpFlatMeters && doorAboveSlime >= HeightTolerance && doorAboveSlime <= 2.5f;

        /// <summary>A Casino Slime that is off the ship and has the entrance as its goal never gets the "out of the door" launch: it jumps to the entrance.</summary>
        public static bool UnderHullLaunchAllowed(bool entranceIsGoal) => !entranceIsGoal;

        /// <summary>The chip bag of a too-big Casino Slime: made at the entrance once it has stopped there; made beside it when no visit starts.</summary>
        public static ChipPlan DecideChip(bool pending, bool arrived, bool visitActive, float secondsSinceLanding)
        {
            if (!pending) return ChipPlan.None;
            if (arrived) return ChipPlan.SpitAtEntrance;
            if (!visitActive && secondsSinceLanding >= ChipFallbackSeconds) return ChipPlan.SpitBeside;
            return ChipPlan.Wait;
        }

        /// <summary>Why the bag is not made yet. For the log.</summary>
        public static string ChipWhyNot(bool visitActive, bool arrived, float secondsSinceLanding) =>
            arrived ? "" : visitActive ? "the slime has not stopped at the entrance yet"
            : string.Format(CultureInfo.InvariantCulture, "no visit has started ({0:0} s since landing, fallback at {1:0} s)", secondsSinceLanding, ChipFallbackSeconds);

        public static string WaitingLine(bool tooBig, string why, EntranceSpot spot, (float x, float y, float z) at, bool shortOfSpot) =>
            string.Format(CultureInfo.InvariantCulture, "waiting at the entrance ({0}): stopped {1} at ({2:0.0}, {3:0.0}, {4:0.0}){5}",
                why, tooBig ? (spot == EntranceSpot.Landing ? "on the landing" : "at the foot of the steps") : "at the door", at.x, at.y, at.z,
                shortOfSpot ? ", short of its spot (no way on)" : "");

        /// <summary>Gap between a resting body and the edge of the door lane.</summary>
        public const float LaneGap = 0.3f;
        /// <summary>The lane strip in front of the door reaches this far out.</summary>
        public const float LaneReachMeters = 12f;

        /// <summary>
        /// A rest spot beside the door lane: <paramref name="outward"/> m out of the door, to the left (+1) or right (-1) of the lane, one body
        /// radius and a little more from the lane edge. The normal points out of the door.
        /// </summary>
        public static (float x, float z) SideRest((float x, float z) center, (float x, float z) normal, float outward, float laneHalf, float bodyR, int side)
        {
            float nx = normal.x, nz = normal.z;
            float len = (float)Math.Sqrt(nx * nx + nz * nz);
            if (len < 1e-4f) return center;
            nx /= len; nz /= len;
            float lat = (laneHalf + bodyR + LaneGap) * (side >= 0 ? 1f : -1f);
            return (center.x + nx * outward - nz * lat, center.z + nz * outward + nx * lat);
        }

        /// <summary>The body at p stays out of the door lane (the strip in front of the door, laneHalf each side).</summary>
        public static bool ClearOfLane((float x, float z) p, float r, (float x, float z) center, (float x, float z) normal, float laneHalf)
        {
            float nx = normal.x, nz = normal.z;
            float len = (float)Math.Sqrt(nx * nx + nz * nz);
            if (len < 1e-4f) return true;
            nx /= len; nz /= len;
            float dx = p.x - center.x, dz = p.z - center.z;
            float along = dx * nx + dz * nz;
            float lat = Math.Abs(-dx * nz + dz * nx);
            if (along - r > LaneReachMeters) return true;
            return lat >= laneHalf + r - 1e-4f;
        }

        /// <summary>The body at p leaves the bag spot free (radius + 0.5 m).</summary>
        public static bool ClearOfBag((float x, float z) p, float r, (float x, float z) bag)
        {
            float dx = p.x - bag.x, dz = p.z - bag.z;
            return Math.Sqrt(dx * dx + dz * dz) >= r + CasinoChipSpot.SlimeMargin - 1e-4f;
        }
    }
}
