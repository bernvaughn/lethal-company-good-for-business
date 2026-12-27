using System;
using System.Collections.Generic;

namespace GoodForBusiness.Logic
{
    /// <summary>
    /// Pure maths of the chain of too-big slimes that hangs under the ship at take-off and landing. The chain is one arc
    /// that hangs from a pivot under the hull. Each link has its own depth along the arc, so a screen needs no data from the
    /// other links. The arc sways with the server clock and leans away from the ship's motion.
    /// </summary>
    public static class ShipChain
    {
        /// <summary>Clear space between two neighbouring links, in metres.</summary>
        public const float Gap = 0.5f;
        /// <summary>The pivot hangs this far under the hull bottom, in metres.</summary>
        public const float PivotGap = 0.3f;
        /// <summary>The chain bends along this length, then runs straight.</summary>
        public const float BendLength = 20f;
        /// <summary>Largest lean from straight down, in radians (about 26 degrees).</summary>
        public const float MaxLean = 0.45f;
        public const float SwayRadians = 0.12f;
        public const float TrailRadiansPerMeterSecond = 0.04f;
        /// <summary>Seconds between two links letting go in orbit.</summary>
        public const float ReleaseIntervalSeconds = 1.2f;
        /// <summary>Least seconds between two drops near the ground.</summary>
        public const float DropIntervalSeconds = 0.6f;
        /// <summary>The lowest link drops when it would come this close to the ground.</summary>
        public const float DropClearance = 3f;
        /// <summary>Extra seconds one join needs after the one before it, so the order of arrival holds.</summary>
        public const float ArrivalSpacingSeconds = 0.5f;

        private const float Stretch = 1.03f;
        private const float FirstFactor = 0.9f;

        /// <summary>Depth along the arc of each link's centre, from the pivot. The order of the radii is the chain order.</summary>
        public static float[] Depths(IReadOnlyList<float> radii)
        {
            var s = new float[radii.Count];
            for (int k = 0; k < radii.Count; k++)
            {
                if (k == 0) s[k] = radii[0] / FirstFactor + Gap;
                else s[k] = s[k - 1] + (radii[k - 1] + radii[k] + Gap) * Stretch;
            }
            return s;
        }

        /// <summary>The depths of the existing links, then of the slimes that were too late. The first depths do not change.</summary>
        public static float[] AppendStragglers(IReadOnlyList<float> existing, IReadOnlyList<float> stragglers)
        {
            var all = new List<float>(existing);
            all.AddRange(stragglers);
            return Depths(all);
        }

        /// <summary>How far down the lowest point of the last link hangs under the hull bottom.</summary>
        public static float Reach(float bottomDepth, float bottomRadius) => PivotGap + bottomDepth + bottomRadius;

        /// <summary>The lean of the chain (radians along ship-local x and z). Sway plus the trail, capped at <see cref="MaxLean"/>.</summary>
        public static (float x, float z) Lean(float t, (float x, float z) trailVelocity, float speed)
        {
            float amp = SwayRadians * (1f + Math.Min(3f, speed / 3f));
            float x = amp * (float)Math.Sin(2.0 * Math.PI * t / 6.0) - trailVelocity.x * TrailRadiansPerMeterSecond;
            float z = amp * (float)Math.Sin(2.0 * Math.PI * t / 7.3 + 1.3) - trailVelocity.z * TrailRadiansPerMeterSecond;
            float m = (float)Math.Sqrt(x * x + z * z);
            if (m > MaxLean) { x *= MaxLean / m; z *= MaxLean / m; }
            return (x, z);
        }

        /// <summary>The centre of a link at depth <paramref name="s"/>, as an offset from the pivot (y is negative: below it).</summary>
        public static (float x, float y, float z) LinkPose(float s, float t, (float x, float z) trailVelocity, float speed)
        {
            var l = Lean(t, trailVelocity, speed);
            float theta = (float)Math.Sqrt(l.x * l.x + l.z * l.z);
            if (theta < 1e-4f) return (0f, -s, 0f);
            float u = Math.Min(s, BendLength);
            float rad = BendLength / theta;
            float phi = theta * u / BendLength;
            float horiz = rad * (1f - (float)Math.Cos(phi));
            float drop = rad * (float)Math.Sin(phi);
            if (s > BendLength)
            {
                horiz += (s - BendLength) * (float)Math.Sin(theta);
                drop += (s - BendLength) * (float)Math.Cos(theta);
            }
            return (l.x / theta * horiz, -drop, l.z / theta * horiz);
        }

        /// <summary>
        /// How long a join flight takes, in seconds. It is at least the time to fly the distance and at least the time the link
        /// before it still needs plus a spacing, so the links arrive in the order they started. Clamped to 2..8 s.
        /// </summary>
        public static float JoinDuration(float distance, float flySpeed, float previousArrivesIn)
        {
            float d = Math.Max(distance / Math.Max(0.1f, flySpeed), previousArrivesIn + ArrivalSpacingSeconds);
            return Math.Max(2f, Math.Min(8f, d));
        }

        /// <summary>
        /// True when the lowest link must drop (landing) or must not join yet (take-off): its lowest point is within
        /// <paramref name="clearance"/> of the ground. <paramref name="groundDistance"/> is below zero when there is no ground.
        /// </summary>
        public static bool ShouldDrop(float reach, float groundDistance, float clearance)
            => groundDistance >= 0f && groundDistance - reach <= clearance;

        /// <summary>True when the lowest link already touches the ground, so the drop interval does not apply.</summary>
        public static bool Breached(float reach, float groundDistance) => groundDistance >= 0f && groundDistance - reach <= 0f;

        /// <summary>The server time the link at <paramref name="indexFromBottom"/> (0 = the lowest) lets go.</summary>
        public static float ReleaseTime(int indexFromBottom, float start) => start + indexFromBottom * ReleaseIntervalSeconds;
    }
}
