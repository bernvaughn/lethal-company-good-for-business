using System;
using System.Collections.Generic;

namespace GoodForBusiness.Logic
{
    /// <summary>Where one slime hangs: the hull side its strand is hinged on (0 -x, 1 +x, 2 -z, 3 +z) and its depth along the strand.</summary>
    public readonly struct StrandSlot
    {
        public readonly int Side;
        public readonly float Depth;
        public StrandSlot(int side, float depth) { Side = side; Depth = depth; }
    }

    /// <summary>
    /// Pure maths of the strands of the chain. Up to three strands hang from hinges at the middle of hull sides away from the door.
    /// Near the ground a strand lies flat, outward from its hinge (row, fold 0). It swings down about the hinge to hang straight
    /// down (fold 1), with the sway and trail of <see cref="ShipChain.LinkPose"/>. A turn about a hull edge never enters the hull.
    /// </summary>
    public static class ChainStrands
    {
        public const float FoldSeconds = 3f;
        /// <summary>At landing the strands swing up when the ground is this much nearer than the drop clearance, in metres.</summary>
        public const float SwingUpMargin = 12f;
        /// <summary>Seconds with no ground reading before the strands swing down anyway.</summary>
        public const float FallbackSwingSeconds = 10f;
        /// <summary>Time from the lever in which every slime must arrive at its place.</summary>
        public const float JoinBudgetSeconds = 8f;
        public const float MaxJoinSpeedFactor = 3f;
        public const float MinJoinSeconds = 1f;
        /// <summary>The widest row, from the hull edge, must fit in this many metres.</summary>
        public const float MaxRowReach = 40f;

        public static int StrandCount(int n) => n <= 4 ? 1 : n <= 8 ? 2 : 3;

        public static (float nx, float nz) Normal(int side) => side == 0 ? (-1f, 0f) : side == 1 ? (1f, 0f) : side == 2 ? (0f, -1f) : (0f, 1f);

        public static (float x, float z) Hinge(int side, (float x, float z) min, (float x, float z) max)
        {
            float mx = (min.x + max.x) / 2f, mz = (min.z + max.z) / 2f;
            return side == 0 ? (min.x, mz) : side == 1 ? (max.x, mz) : side == 2 ? (mx, min.z) : (mx, max.z);
        }

        /// <summary>The <paramref name="k"/> hull sides farthest from the door, farthest first.</summary>
        public static int[] Sides(int k, (float x, float z) min, (float x, float z) max, (float x, float z) door)
        {
            var all = new List<int> { 0, 1, 2, 3 };
            float D(int s) { var h = Hinge(s, min, max); return (h.x - door.x) * (h.x - door.x) + (h.z - door.z) * (h.z - door.z); }
            all.Sort((a, b) => { int c = D(b).CompareTo(D(a)); return c != 0 ? c : a.CompareTo(b); });
            return all.GetRange(0, Math.Max(1, Math.Min(4, k))).ToArray();
        }

        /// <summary>Fills the strands. Bigger slimes first. A slime takes the nearest hinge among the strands that are not clearly longer than the shortest.</summary>
        public sealed class Layout
        {
            private readonly (float x, float z) _min, _max;
            private readonly int[] _sides;
            private readonly List<float>[] _radii;
            private readonly float[] _length;

            public Layout(int expectedCount, (float x, float z) min, (float x, float z) max, (float x, float z) door)
            {
                _min = min; _max = max;
                _sides = Sides(StrandCount(expectedCount), min, max, door);
                _radii = new List<float>[_sides.Length];
                _length = new float[_sides.Length];
                for (int i = 0; i < _sides.Length; i++) _radii[i] = new List<float>();
            }

            public int Strands => _sides.Length;

            public StrandSlot[] AddBatch(IReadOnlyList<float> radii, IReadOnlyList<(float x, float z)>? from)
            {
                var order = new List<int>();
                for (int i = 0; i < radii.Count; i++) order.Add(i);
                order.Sort((a, b) => { int c = radii[b].CompareTo(radii[a]); return c != 0 ? c : a.CompareTo(b); });
                var slots = new StrandSlot[radii.Count];
                foreach (int i in order) slots[i] = Add(radii[i], from != null ? from[i] : ((float x, float z)?)null);
                return slots;
            }

            public StrandSlot Add(float radius, (float x, float z)? from)
            {
                float min = float.MaxValue;
                foreach (float l in _length) min = Math.Min(min, l);
                float slack = 2f * radius + ShipChain.Gap;
                int pick = -1;
                float best = float.MaxValue;
                for (int s = 0; s < _sides.Length; s++)
                {
                    if (_length[s] > min + slack) continue;
                    float d = _length[s];
                    if (from.HasValue)
                    {
                        var h = Hinge(_sides[s], _min, _max);
                        d = (h.x - from.Value.x) * (h.x - from.Value.x) + (h.z - from.Value.z) * (h.z - from.Value.z);
                    }
                    if (d < best) { best = d; pick = s; }
                }
                _radii[pick].Add(radius);
                var depths = ShipChain.Depths(_radii[pick]);
                float depth = depths[depths.Length - 1];
                _length[pick] = depth + radius;
                return new StrandSlot(_sides[pick], depth);
            }
        }

        /// <summary>The swing of a strand, 0 (row) to 1 (hanging). Direction 0 is a row, +1 swings down, -1 swings up.</summary>
        public static float Fold(float now, float start, float direction)
        {
            if (direction == 0f) return 0f;
            float x = Math.Max(0f, Math.Min(1f, (now - start) / FoldSeconds));
            float s = x * x * (3f - 2f * x);
            return direction > 0f ? s : 1f - s;
        }

        /// <summary>
        /// The centre of a link in ship-local space. The hanging pose is turned about the hinge by (1 - fold) x 90 degrees, so the
        /// link is never nearer to the hull than its depth. At fold 0 it is lifted by its radius, so the row rests at ground level.
        /// </summary>
        public static (float x, float y, float z) Pose(int side, float depth, float radius, float fold, float t, (float x, float z) trail, float speed,
            (float x, float z) min, (float x, float z) max, float hingeY)
        {
            var h = Hinge(side, min, max);
            var n = Normal(side);
            var l = ShipChain.LinkPose(depth, t, trail, speed);
            float vn = l.x * n.nx + l.z * n.nz;
            float vt = -l.x * n.nz + l.z * n.nx;
            float down = -l.y;
            float b = (1f - fold) * (float)(Math.PI / 2.0);
            float cb = (float)Math.Cos(b), sb = (float)Math.Sin(b);
            float cn = vn * cb + down * sb;
            float cd = down * cb - vn * sb;
            float inv = 1f - fold;
            float lift = radius * inv * inv * inv * inv;
            return (h.x + cn * n.nx - vt * n.nz, hingeY - cd + lift, h.z + cn * n.nz + vt * n.nx);
        }

        /// <summary>How far down the lowest point of the link reaches under the hull bottom at this fold.</summary>
        public static float Reach(float depth, float radius, float fold)
            => ShipChain.PivotGap + depth * (float)Math.Cos((1f - fold) * Math.PI / 2.0) + radius;

        /// <summary>How far out from the hull edge the row reaches at fold 0.</summary>
        public static float RowReach(float depth, float radius) => depth + radius;

        /// <summary>Strands swing down once the ground is farther than the longest hanging reach plus the clearance (or after a wait with no ground).</summary>
        public static bool ShouldSwingDown(float groundDistance, float longestReach, float clearance, float secondsSinceLever)
            => groundDistance >= 0f ? groundDistance - longestReach > clearance : secondsSinceLever > FallbackSwingSeconds;

        /// <summary>At landing the strands swing up when the ground comes within the clearance and the margin of the longest reach.</summary>
        public static bool ShouldSwingUp(float groundDistance, float longestReach, float clearance)
            => groundDistance >= 0f && groundDistance - longestReach <= clearance + SwingUpMargin;

        /// <summary>
        /// A late slime flies faster: the speed is raised from <paramref name="flySpeed"/> up to 3 times that so it arrives in
        /// <paramref name="timeLeft"/>. <c>Arrives</c> is false only when even the fastest flight is too slow (then it is teleported).
        /// </summary>
        public static (float Seconds, bool Arrives) JoinFlight(float distance, float flySpeed, float timeLeft)
        {
            float fast = flySpeed * MaxJoinSpeedFactor;
            float speed = Math.Max(flySpeed, Math.Min(fast, distance / Math.Max(0.01f, timeLeft)));
            float seconds = Math.Max(MinJoinSeconds, distance / Math.Max(0.1f, speed));
            return (seconds, timeLeft > 0f && seconds <= timeLeft + 0.001f);
        }

        /// <summary>
        /// The start point of a drift that is moved to its orbit by the watchdog. A point inside the hull box grown by the radius
        /// is moved straight down to below the hull; any other point stays.
        /// </summary>
        public static (float x, float y, float z) SafeStart((float x, float y, float z) p, float radius, (float x, float z) min, (float x, float z) max, float bottom, float top)
        {
            bool inside = p.x > min.x - radius && p.x < max.x + radius && p.z > min.z - radius && p.z < max.z + radius
                && p.y > bottom - radius && p.y < top + radius;
            return inside ? (p.x, bottom - radius - 0.5f - ShipChain.PivotGap, p.z) : p;
        }
    }
}
