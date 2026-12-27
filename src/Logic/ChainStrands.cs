using System;
using System.Collections.Generic;

namespace GoodForBusiness.Logic
{
    /// <summary>A strand hinge: a point on a ring around the hull (ship-local x, z) and the hull side it faces (0 -x, 1 +x, 2 -z, 3 +z).</summary>
    public readonly struct StrandHinge
    {
        public readonly float X, Z;
        public readonly int Side, Ring;
        public StrandHinge(float x, float z, int side, int ring) { X = x; Z = z; Side = side; Ring = ring; }
    }

    /// <summary>Where one slime hangs: its strand (index and hinge point, side = outward normal) and its depth along the strand.</summary>
    public readonly struct StrandSlot
    {
        public readonly int Strand, Side, Ring;
        public readonly float HingeX, HingeZ, Depth;
        public StrandSlot(int strand, StrandHinge h, float depth) { Strand = strand; Side = h.Side; Ring = h.Ring; HingeX = h.X; HingeZ = h.Z; Depth = depth; }
    }

    /// <summary>
    /// Pure maths of the strands of the chain. Each strand holds at most <c>ChainMaxPerStrand</c> slimes and no centre hangs deeper
    /// than <c>ChainMaxDepthMeters</c>; the number of strands grows as needed. Hinges sit on rings around the hull, away from the
    /// door and from each other. Near the ground a strand lies flat, outward from its hinge (row, fold 0). It swings down about the
    /// hinge to hang straight down (fold 1), with the sway and trail of <see cref="ShipChain.LinkPose"/>.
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
        /// <summary>Clear space kept between two strands and between a strand and the door lane, in metres.</summary>
        public const float Margin = 1f;
        /// <summary>Half the width of the lane in front of the ship door, in metres.</summary>
        public const float DoorHalfLane = 3f;

        public static (float nx, float nz) Normal(int side) => side == 0 ? (-1f, 0f) : side == 1 ? (1f, 0f) : side == 2 ? (0f, -1f) : (0f, 1f);

        /// <summary>The middle of a hull side (ring 0).</summary>
        public static (float x, float z) SideMiddle(int side, (float x, float z) min, (float x, float z) max)
        {
            float mx = (min.x + max.x) / 2f, mz = (min.z + max.z) / 2f;
            return side == 0 ? (min.x, mz) : side == 1 ? (max.x, mz) : side == 2 ? (mx, min.z) : (mx, max.z);
        }

        /// <summary>Slimes in the strands and the strand count: the least strands that keep every strand to <paramref name="maxPer"/> slimes and every centre within <paramref name="maxDepth"/>.</summary>
        public static int StrandsFor(IReadOnlyList<float> radii, int maxPer, float maxDepth, out float rowReach)
        {
            var sorted = new List<float>(radii);
            sorted.Sort((a, b) => b.CompareTo(a));
            int n = sorted.Count;
            maxPer = Math.Max(1, maxPer);
            int k = Math.Max(1, (n + maxPer - 1) / maxPer);
            while (true)
            {
                float deepest = 0f;
                rowReach = 0f;
                for (int s = 0; s < k; s++)
                {
                    var r = new List<float>();
                    for (int j = s; j < n; j += k) r.Add(sorted[j]);
                    if (r.Count == 0) continue;
                    var d = ShipChain.Depths(r);
                    // A strand with one slime that is deeper than the cap alone cannot be made shorter.
                    if (r.Count > 1) deepest = Math.Max(deepest, d[d.Length - 1]);
                    rowReach = Math.Max(rowReach, RowReach(d[d.Length - 1], r[r.Count - 1]));
                }
                if (deepest <= maxDepth || k >= n) return k;
                k++;
            }
        }

        /// <summary>The widest sideways swing of a link at <paramref name="depth"/>, in metres.</summary>
        public static float SwayReach(float depth) => Math.Abs(ShipChain.LinkPose(depth, 0f, (-1000f, 0f), 0f).x);

        /// <summary>Hands out hinges ring by ring. Ring 0 lies on the hull edge, ring m is m x (row reach + margin) farther out.</summary>
        public sealed class HingePicker
        {
            private readonly (float x, float z) _min, _max, _door;
            private readonly float _rWide, _ringStep, _corner;
            private readonly int _doorSide;
            private readonly List<StrandHinge> _chosen = new List<StrandHinge>();
            private int _ring;

            public HingePicker((float x, float z) min, (float x, float z) max, (float x, float z) door, float rWide, float rowReach, float maxDepth)
            {
                _min = min; _max = max; _door = door;
                _rWide = rWide;
                _ringStep = rowReach + Margin;
                _corner = 2f * (rWide + SwayReach(maxDepth)) + Margin;
                float best = float.MaxValue;
                for (int s = 0; s < 4; s++)
                {
                    var m = SideMiddle(s, min, max);
                    var n = Normal(s);
                    float d = Math.Abs((door.x - m.x) * n.nx + (door.z - m.z) * n.nz);
                    if (d < best - 1e-4f) { best = d; _doorSide = s; }
                }
            }

            public int Rings => _chosen.Count == 0 ? 0 : _ring + 1;

            private float Pitch => 2f * _rWide + Margin;

            private List<StrandHinge> Candidates(int ring)
            {
                var list = new List<StrandHinge>();
                float o = ring * _ringStep, inset = _rWide + Margin / 2f;
                float midX = (_min.x + _max.x) / 2f, midZ = (_min.z + _max.z) / 2f;
                for (int side = 0; side < 4; side++)
                {
                    bool xSide = side < 2;
                    float half = xSide ? (_max.z - _min.z) / 2f + o : (_max.x - _min.x) / 2f;
                    float usable = half - inset;
                    if (usable < 0f) continue;
                    int steps = (int)Math.Floor(usable / Pitch + 1e-4f);
                    for (int j = -steps; j <= steps; j++)
                    {
                        float t = j * Pitch;
                        float x = xSide ? (side == 0 ? _min.x - o : _max.x + o) : midX + t;
                        float z = xSide ? midZ + t : (side == 2 ? _min.z - o : _max.z + o);
                        if (InDoorLane(side, x, z)) continue;
                        list.Add(new StrandHinge(x, z, side, ring));
                    }
                }
                return list;
            }

            private bool InDoorLane(int side, float x, float z)
            {
                if (side != _doorSide) return false;
                float tangent = side < 2 ? Math.Abs(z - _door.z) : Math.Abs(x - _door.x);
                return tangent < DoorHalfLane + _rWide + Margin / 2f;
            }

            private bool Conflicts(StrandHinge a, StrandHinge b)
            {
                if (a.Ring != b.Ring) return false;
                if (a.Ring == 0 && (a.Side < 2) != (b.Side < 2))
                {
                    var h = a.Side < 2 ? a : b; var v = a.Side < 2 ? b : a;
                    float cornerX = h.Side == 0 ? _min.x : _max.x, cornerZ = v.Side == 2 ? _min.z : _max.z;
                    return Math.Abs(h.Z - cornerZ) + Math.Abs(v.X - cornerX) < _corner;
                }
                if (a.Side == b.Side)
                {
                    float d = a.Side < 2 ? Math.Abs(a.Z - b.Z) : Math.Abs(a.X - b.X);
                    return d < Pitch - 1e-3f;
                }
                return false;
            }

            private static float Dist(StrandHinge a, StrandHinge b) => (a.X - b.X) * (a.X - b.X) + (a.Z - b.Z) * (a.Z - b.Z);

            /// <summary>The next hinge: the first of a ring is the middle of the side farthest from the door, the next ones are spread round the ring.</summary>
            public StrandHinge Next()
            {
                for (int guard = 0; guard < 64; guard++, _ring++)
                {
                    var free = new List<StrandHinge>();
                    foreach (var c in Candidates(_ring))
                    {
                        bool ok = true;
                        foreach (var h in _chosen) if (Conflicts(c, h) || Same(c, h)) { ok = false; break; }
                        if (ok) free.Add(c);
                    }
                    if (free.Count == 0) continue;
                    var pick = free[0];
                    float best = -1f;
                    bool any = false;
                    foreach (var h in _chosen) if (h.Ring == _ring) { any = true; break; }
                    if (!any)
                    {
                        // The middle of the side farthest from the door (the nearest candidate to it).
                        float far = -1f;
                        foreach (var c in free)
                        {
                            var m = SideMiddle(c.Side, _min, _max);
                            float dd = (m.x - _door.x) * (m.x - _door.x) + (m.z - _door.z) * (m.z - _door.z);
                            float mid = c.Side < 2 ? Math.Abs(c.Z - (_min.z + _max.z) / 2f) : Math.Abs(c.X - (_min.x + _max.x) / 2f);
                            float score = dd * 1000f - mid;
                            if (score > far) { far = score; pick = c; }
                        }
                    }
                    else
                    {
                        foreach (var c in free)
                        {
                            float near = float.MaxValue;
                            foreach (var h in _chosen) if (h.Ring == _ring) near = Math.Min(near, Dist(c, h));
                            if (near > best + 1e-4f) { best = near; pick = c; }
                        }
                    }
                    _chosen.Add(pick);
                    return pick;
                }
                throw new InvalidOperationException("no free hinge");
            }

            private static bool Same(StrandHinge a, StrandHinge b) => a.Ring == b.Ring && a.Side == b.Side && Math.Abs(a.X - b.X) < 1e-3f && Math.Abs(a.Z - b.Z) < 1e-3f;
        }

        /// <summary>
        /// Fills the strands. Bigger slimes first. Each slime goes to a strand with the fewest links that has room (at most
        /// maxPer slimes, no centre deeper than the cap), so the strands share the slimes evenly and the biggest hang nearest the hull.
        /// Among equal strands it takes the nearest hinge. A new strand opens only when none has room.
        /// </summary>
        public sealed class Layout
        {
            private readonly int _maxPer;
            private readonly float _maxDepth;
            private readonly HingePicker _picker;
            private readonly List<StrandHinge> _hinges = new List<StrandHinge>();
            private readonly List<List<float>> _radii = new List<List<float>>();

            public Layout(IReadOnlyList<float> expected, float widest, int maxPer, float maxDepth, (float x, float z) min, (float x, float z) max, (float x, float z) door)
            {
                _maxPer = Math.Max(1, maxPer);
                _maxDepth = maxDepth;
                foreach (float r in expected) widest = Math.Max(widest, r);
                int k = StrandsFor(expected, _maxPer, maxDepth, out float rowReach);
                _picker = new HingePicker(min, max, door, widest, rowReach, maxDepth);
                for (int i = 0; i < k; i++) Open();
            }

            private void Open() { _hinges.Add(_picker.Next()); _radii.Add(new List<float>()); }

            public int Strands => _hinges.Count;
            public int Rings => _picker.Rings;
            public StrandHinge Hinge(int strand) => _hinges[strand];
            public int[] Counts() { var c = new int[_radii.Count]; for (int i = 0; i < c.Length; i++) c[i] = _radii[i].Count; return c; }

            /// <summary>The deepest centre of any slime in a strand, in metres below the hull.</summary>
            public float DeepestCentre()
            {
                float best = 0f;
                foreach (var r in _radii) if (r.Count > 0) { var d = ShipChain.Depths(r); best = Math.Max(best, d[d.Length - 1]); }
                return best;
            }

            public string Summary()
            {
                var c = Counts();
                Array.Sort(c, (a, b) => b.CompareTo(a));
                return $"{Strands} strand(s) ({string.Join(",", c)}), deepest centre {DeepestCentre():0.0} m (cap {_maxDepth:0.#} m), {Rings} ring(s)";
            }

            public StrandSlot[] AddBatch(IReadOnlyList<float> radii, IReadOnlyList<(float x, float z)>? from)
            {
                var order = new List<int>();
                for (int i = 0; i < radii.Count; i++) order.Add(i);
                order.Sort((a, b) => { int c = radii[b].CompareTo(radii[a]); return c != 0 ? c : a.CompareTo(b); });
                var slots = new StrandSlot[radii.Count];
                foreach (int i in order) slots[i] = Add(radii[i], from != null ? from[i] : ((float x, float z)?)null);
                return slots;
            }

            private bool Fits(int s, float radius)
            {
                var list = _radii[s];
                if (list.Count == 0) return true;
                if (list.Count >= _maxPer) return false;
                list.Add(radius);
                var d = ShipChain.Depths(list);
                list.RemoveAt(list.Count - 1);
                return d[d.Length - 1] <= _maxDepth;
            }

            public StrandSlot Add(float radius, (float x, float z)? from)
            {
                int pick = -1;
                float best = float.MaxValue;
                int fewest = int.MaxValue;
                for (int s = 0; s < _hinges.Count; s++)
                    if (Fits(s, radius)) fewest = Math.Min(fewest, _radii[s].Count);
                if (fewest == int.MaxValue) { Open(); pick = _hinges.Count - 1; }
                else
                    for (int s = 0; s < _hinges.Count; s++)
                    {
                        if (_radii[s].Count != fewest || !Fits(s, radius)) continue;
                        float d = s;
                        if (from.HasValue)
                        {
                            var h = _hinges[s];
                            d = (h.X - from.Value.x) * (h.X - from.Value.x) + (h.Z - from.Value.z) * (h.Z - from.Value.z);
                        }
                        if (d < best) { best = d; pick = s; }
                    }
                _radii[pick].Add(radius);
                var depths = ShipChain.Depths(_radii[pick]);
                return new StrandSlot(pick, _hinges[pick], depths[depths.Length - 1]);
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
        public static (float x, float y, float z) Pose(float hingeX, float hingeZ, int side, float depth, float radius, float fold, float t, (float x, float z) trail, float speed, float hingeY)
        {
            var h = (x: hingeX, z: hingeZ);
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
