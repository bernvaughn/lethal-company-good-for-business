using System;
using System.Collections.Generic;

namespace GoodForBusiness.Logic
{
    /// <summary>Where a Casino Slime rests when no game can be watched. Never in the doorway. Pure.</summary>
    public static class CasinoRest
    {
        /// <summary>A rest spot is at least this far inside the door plane.</summary>
        public const float InsideMeters = 3f;
        /// <summary>The nearest to the door plane the score prefers, and the farthest.</summary>
        public const float PreferredMaxInside = 8f;

        /// <summary>How far inside the door plane a point is (positive inside). The normal points out of the door.</summary>
        public static float InsideBy((float x, float z) p, (float x, float z) center, (float x, float z) normal)
        {
            float len = (float)Math.Sqrt(normal.x * normal.x + normal.z * normal.z);
            if (len < 1e-4f) return 0f;
            return -((p.x - center.x) * normal.x + (p.z - center.z) * normal.z) / len;
        }

        /// <summary>How far a point is from the centre line of the door, to either side.</summary>
        public static float Lateral((float x, float z) p, (float x, float z) center, (float x, float z) normal)
        {
            float len = (float)Math.Sqrt(normal.x * normal.x + normal.z * normal.z);
            if (len < 1e-4f) return 0f;
            return Math.Abs(-(p.x - center.x) * normal.z / len + (p.z - center.z) * normal.x / len);
        }

        /// <summary>True when a body at p may rest: 3 m inside, off the door lane, off the chips bag spot, apart from other slimes.</summary>
        public static bool Qualifies((float x, float z) p, float myRadius, (float x, float z) center, (float x, float z) normal, float laneHalf,
            (float x, float z) bag, IReadOnlyList<(float x, float z, float r)> others)
            => Qualifies(p, myRadius, center, normal, laneHalf, new[] { bag }, others);

        /// <summary>As above, clear of every bag spot.</summary>
        public static bool Qualifies((float x, float z) p, float myRadius, (float x, float z) center, (float x, float z) normal, float laneHalf,
            IReadOnlyList<(float x, float z)> bags, IReadOnlyList<(float x, float z, float r)> others)
        {
            if (InsideBy(p, center, normal) < InsideMeters) return false;
            if (!CasinoEntrance.ClearOfLane(p, myRadius, center, normal, laneHalf)) return false;
            foreach (var b in bags) if (!CasinoEntrance.ClearOfBag(p, myRadius, b)) return false;
            if (others != null)
                foreach (var o in others)
                {
                    float dx = p.x - o.x, dz = p.z - o.z;
                    if (Math.Sqrt(dx * dx + dz * dz) < o.r + myRadius + LaunchSpots.ApartExtra) return false;
                }
            return true;
        }

        /// <summary>
        /// The cells that qualify, best first: farther to the side of the lane first (by the jukebox), then 3 to 8 m inside, then nearest to
        /// <paramref name="from"/>. The runner takes the first with room for the body. Empty when none qualifies.
        /// </summary>
        public static List<(float x, float y, float z)> Order(IReadOnlyList<(float x, float y, float z)> cells, (float x, float z) center,
            (float x, float z) normal, float laneHalf, (float x, float z) bag, float myRadius, IReadOnlyList<(float x, float z, float r)> others,
            (float x, float z) from)
            => Order(cells, center, normal, laneHalf, new[] { bag }, myRadius, others, from);

        /// <summary>As above, clear of every bag spot.</summary>
        public static List<(float x, float y, float z)> Order(IReadOnlyList<(float x, float y, float z)> cells, (float x, float z) center,
            (float x, float z) normal, float laneHalf, IReadOnlyList<(float x, float z)> bags, float myRadius, IReadOnlyList<(float x, float z, float r)> others,
            (float x, float z) from)
        {
            var scored = new List<((float x, float y, float z) c, float score)>();
            if (cells == null) return new List<(float x, float y, float z)>();
            foreach (var c in cells)
            {
                var p = (c.x, c.z);
                if (!Qualifies(p, myRadius, center, normal, laneHalf, bags, others)) continue;
                float inside = InsideBy(p, center, normal);
                float lat = Lateral(p, center, normal);
                float side = lat >= laneHalf + myRadius ? 0f : 100f; // beside the lane first
                float depth = inside <= PreferredMaxInside ? 0f : (inside - PreferredMaxInside) * 2f;
                float dx = c.x - from.x, dz = c.z - from.z;
                scored.Add((c, side + depth + (float)Math.Sqrt(dx * dx + dz * dz) * 0.1f + Math.Abs(inside - InsideMeters) * 0.5f));
            }
            scored.Sort((a, b) => a.score.CompareTo(b.score));
            var result = new List<(float x, float y, float z)>(scored.Count);
            foreach (var s in scored) result.Add(s.c);
            return result;
        }

        public static string Line((float x, float z) spot, (float x, float z) center, (float x, float z) normal, float laneHalf)
            => string.Format(System.Globalization.CultureInfo.InvariantCulture,
                "resting at ({0:0.0}, {1:0.0}): {2:0.0} m inside, {3:0.0} m beside the door lane, clear of the bag spot",
                spot.x, spot.z, InsideBy(spot, center, normal), Math.Max(0f, Lateral(spot, center, normal) - laneHalf));
    }

    /// <summary>What a floor ray found at a point.</summary>
    public enum CasinoFloorKind { Floor, OnProp, NoFloor, OtherLevel }

    public readonly struct FloorPickResult
    {
        public readonly CasinoFloorKind Kind;
        public readonly float Y;
        public readonly string Name;
        public FloorPickResult(CasinoFloorKind kind, float y, string name) { Kind = kind; Y = y; Name = name; }
    }

    /// <summary>Reads a floor from all the hits of a ray down, top first. Pure. The casino floor is carpet over colliders named Cube; tables and machines lie above it.</summary>
    public static class CasinoFloorPick
    {
        public const float FlatNormalY = 0.6f;

        public static FloorPickResult Pick(IReadOnlyList<(float y, float normalY, string name)> hitsTopDown, float floorY)
        {
            (float y, string name)? top = null;
            (float y, string name)? onFloor = null;
            if (hitsTopDown != null)
                foreach (var h in hitsTopDown)
                {
                    if (h.normalY < FlatNormalY) continue;
                    if (!top.HasValue) top = (h.y, h.name);
                    if (!onFloor.HasValue && Math.Abs(h.y - floorY) <= CasinoFloor.Tolerance) onFloor = (h.y, h.name);
                }
            if (!top.HasValue) return new FloorPickResult(CasinoFloorKind.NoFloor, 0f, "");
            if (!onFloor.HasValue) return new FloorPickResult(CasinoFloorKind.OtherLevel, top.Value.y, top.Value.name);
            if (top.Value.y > floorY + CasinoFloor.Tolerance) return new FloorPickResult(CasinoFloorKind.OnProp, top.Value.y, top.Value.name);
            return new FloorPickResult(CasinoFloorKind.Floor, onFloor.Value.y, onFloor.Value.name);
        }
    }

    /// <summary>The floor heights of a building, read from the top flat hit of a grid of rays. Pure.</summary>
    public static class CasinoFloorCells
    {
        public const float BinMeters = 0.1f;
        public const float MinShare = 0.1f;

        /// <summary>The heights (bin means) that hold at least 10 % of the hits, lowest first.</summary>
        public static List<float> Levels(IReadOnlyList<float> ys)
        {
            var result = new List<float>();
            if (ys == null || ys.Count == 0) return result;
            var bins = new Dictionary<int, (int n, double sum)>();
            foreach (float y in ys)
            {
                int k = (int)Math.Floor(y / BinMeters);
                bins.TryGetValue(k, out var b);
                bins[k] = (b.n + 1, b.sum + y);
            }
            foreach (var kv in bins)
                if (kv.Value.n >= Math.Max(1, MinShare * ys.Count)) result.Add((float)(kv.Value.sum / kv.Value.n));
            result.Sort();
            return result;
        }

        /// <summary>True when y lies on one of the levels.</summary>
        public static bool OnLevel(IReadOnlyList<float> levels, float y)
        {
            foreach (float l in levels) if (Math.Abs(l - y) <= CasinoFloor.Tolerance * 0.5f) return true;
            return false;
        }
    }
}
