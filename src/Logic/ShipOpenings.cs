using System;
using System.Collections.Generic;

namespace GoodForBusiness.Logic
{
    /// <summary>
    /// Doorways and narrow openings of the ship, found from the walk map. The free width of a covered ship node is the
    /// shorter of its two axis runs of linked nodes. A node whose free width is less than a slime's body is an opening.
    /// Pure maths: the game side owns the map and the spot choices.
    /// </summary>
    public static class ShipOpenings
    {
        /// <summary>No width is measured past this (m). A bigger run is open floor.</summary>
        public const float MaxWidth = 8f;
        /// <summary>The body may reach this far (m) into the keep-clear zone before it counts as overlapping.</summary>
        public const float Slack = 0.25f;
        /// <summary>Largest height difference (m) for a node to count as the same level.</summary>
        public const float SameLevel = 0.7f;

        /// <summary>Free width (m) of every node. Only covered ship nodes get a measured width; the rest read as <see cref="MaxWidth"/>.</summary>
        public static float[] FreeWidths(WalkGraph g)
        {
            var result = new float[g.Count];
            var steps = FreeWidthsSteps(g, result);
            while (steps.MoveNext()) { }
            return result;
        }

        /// <summary>The same measure in slices: yields every <see cref="SliceEvery"/> nodes, so a big map does not take one long frame.</summary>
        public static System.Collections.IEnumerator FreeWidthsSteps(WalkGraph g, float[] result)
        {
            float cell = g.CellSize;
            int cap = Math.Max(1, (int)(MaxWidth / cell));
            for (int i = 0; i < g.Count; i++)
            {
                var n = g[i];
                if (n.Kind != FloorKind.Ship || !n.Covered) result[i] = MaxWidth;
                else
                {
                    int rx = Run(g, i, 1, 0, cap), rz = Run(g, i, 0, 1, cap);
                    result[i] = Math.Min(MaxWidth, Math.Min(rx, rz) * cell);
                }
                if ((i + 1) % SliceEvery == 0) yield return "free widths";
            }
        }

        public const int SliceEvery = 512;

        /// <summary>Nodes in the linked run through node i along one grid axis, itself included.</summary>
        private static int Run(WalkGraph g, int i, int ax, int az, int cap)
        {
            int count = 1;
            for (int sign = -1; sign <= 1; sign += 2)
            {
                int at = i;
                while (count < cap)
                {
                    int next = -1;
                    var a = g[at];
                    foreach (int j in g.Neighbours(at))
                    {
                        var b = g[j];
                        if (b.Ix == a.Ix + sign * ax && b.Iz == a.Iz + sign * az) { next = j; break; }
                    }
                    if (next < 0) break;
                    at = next;
                    count++;
                }
            }
            return count;
        }

        /// <summary>
        /// True when the body at (x, y, z) overlaps an opening node: one with a free width under bodyWidth that lies within
        /// radius minus the slack, flat, and the same level. width gets the narrowest opening found.
        /// </summary>
        public static bool Overlaps(WalkGraph g, IReadOnlyList<float> freeWidth, float x, float y, float z, float radius, float bodyWidth, out float width)
        {
            width = 0f;
            float reach = Math.Max(0.1f, radius - Slack);
            bool found = false;
            float narrowest = float.MaxValue;
            foreach (int i in g.NodesWithin(x, y, z, reach, SameLevel))
            {
                if (g[i].Kind != FloorKind.Ship || freeWidth[i] >= bodyWidth) continue;
                found = true;
                narrowest = Math.Min(narrowest, freeWidth[i]);
            }
            if (found) width = narrowest;
            return found;
        }

        /// <summary>Orders candidate spots (flat x, z) nearest first. A spot ahead of the heading counts as 0.6 of its distance.</summary>
        public static List<int> OrderExits(IReadOnlyList<(float x, float z)> spots, (float x, float z) from, (float x, float z) heading)
        {
            var scored = new List<(float cost, int i)>();
            for (int k = 0; k < spots.Count; k++)
            {
                float dx = spots[k].x - from.x, dz = spots[k].z - from.z;
                float d = (float)Math.Sqrt(dx * dx + dz * dz);
                bool ahead = dx * heading.x + dz * heading.z > 0f;
                scored.Add((ahead ? d * 0.6f : d, k));
            }
            scored.Sort((p, q) => p.cost.CompareTo(q.cost));
            var order = new List<int>(scored.Count);
            foreach (var s in scored) order.Add(s.i);
            return order;
        }

        /// <summary>
        /// The nodes a body of bodyWidth reaches from start without squeezing: a walk over linked nodes whose free width
        /// is at least bodyWidth. Nodes that are not covered ship floor always pass. The start node is always in the region.
        /// </summary>
        public static HashSet<int> Region(WalkGraph g, IReadOnlyList<float> freeWidth, int start, float bodyWidth)
        {
            var seen = new HashSet<int>();
            if (start < 0 || start >= g.Count) return seen;
            var queue = new Queue<int>();
            seen.Add(start);
            queue.Enqueue(start);
            while (queue.Count > 0)
            {
                int cur = queue.Dequeue();
                foreach (int j in g.Neighbours(cur))
                {
                    if (seen.Contains(j) || freeWidth[j] < bodyWidth) continue;
                    seen.Add(j);
                    queue.Enqueue(j);
                }
            }
            return seen;
        }
    }
}
