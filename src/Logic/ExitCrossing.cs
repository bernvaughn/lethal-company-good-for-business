using System;
using System.Collections.Generic;

namespace GoodForBusiness.Logic
{
    /// <summary>Where the walk-map route out of the ship crosses the hull: the point, the flat direction out, and the node just outside.</summary>
    public sealed class ExitCrossingResult
    {
        public bool Found;
        public P3 Point;
        public float DirX, DirZ;
        public int ExitNode = -1;
        public string Why = "";
    }

    /// <summary>
    /// Finds the real exit of the ship from the walk map. The route goes from a floor node just inside the door to the first ship
    /// node on the same floor that lies outside the inner room. The crossing is the middle of the edge that leaves the room.
    /// </summary>
    public static class ExitCrossing
    {
        /// <summary>Same-floor tolerance for the outside node, in metres.</summary>
        public const float FloorTolerance = 0.6f;

        public static ExitCrossingResult Find(WalkGraph g, int start, Func<FloorNode, bool> isInside)
        {
            var res = new ExitCrossingResult();
            if (start < 0 || start >= g.Count) { res.Why = "no floor node at the inside door"; return res; }
            float y0 = g[start].Y;
            var path = g.FindPath(start, i =>
            {
                var n = g[i];
                return n.Kind == FloorKind.Ship && !isInside(n) && Math.Abs(n.Y - y0) <= FloorTolerance;
            });
            if (path == null || path.Count < 2) { res.Why = "no ship floor outside the room on the inside door's floor"; return res; }
            int e = 0;
            for (int i = 0; i + 1 < path.Count; i++)
                if (isInside(g[path[i]]) && !isInside(g[path[i + 1]])) { e = i; break; }
                else e = i;
            var a = g[path[e]];
            var b = g[path[e + 1]];
            res.Point = new P3((a.X + b.X) * 0.5f, (a.Y + b.Y) * 0.5f, (a.Z + b.Z) * 0.5f);
            int back = e, fwd = e + 1;
            while (back > 0 && Flat(g[path[back]], res.Point) < 1f) back--;
            while (fwd < path.Count - 1 && Flat(g[path[fwd]], res.Point) < 1f) fwd++;
            float dx = g[path[fwd]].X - g[path[back]].X, dz = g[path[fwd]].Z - g[path[back]].Z;
            float l = (float)Math.Sqrt(dx * dx + dz * dz);
            if (l < 1e-3f) { res.Why = "the route out has no flat direction"; return res; }
            res.DirX = dx / l;
            res.DirZ = dz / l;
            res.ExitNode = path[path.Count - 1];
            res.Found = true;
            return res;
        }

        private static float Flat(FloorNode n, P3 p)
        {
            float dx = n.X - p.X, dz = n.Z - p.Z;
            return (float)Math.Sqrt(dx * dx + dz * dz);
        }
    }
}
