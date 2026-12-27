using System;
using System.Collections.Generic;

namespace GoodForBusiness.Logic
{
    /// <summary>
    /// Plans a door shot as one route: the walk-map route from the slime to the exit (pulled straight where the way is clear),
    /// through the real doorway, straight out along the door normal, then an arc to the slime's own rest point.
    /// Every segment is checked with the squeezed body radius. Pure maths with a pluggable collider check, so tests need no game.
    /// </summary>
    public static class ShotPath
    {
        private static readonly float[] FirstPeaks = { 0f, 0.3f, 1f };
        private static readonly float[] NoPeak = { 0f };
        public const int MaxInside = 16;
        public const int MaxPoints = 24;
        private const float StepLength = 0.5f;
        /// <summary>The body radius used for one step of the walk map when the full radius does not fit. The step itself was swept as a line by the map.</summary>
        public const float NarrowRadius = 0.02f;

        /// <summary>The check radius of the squeezed body: half its squeezed width, between 0.2 and 0.35 m, and inside the door.</summary>
        public static float Radius(float bodyWidth, float squeezedLateral, float doorHalfWidth)
        {
            float r = Math.Max(0.2f, Math.Min(0.35f, 0.5f * bodyWidth * squeezedLateral));
            return Math.Max(0.1f, Math.Min(r, doorHalfWidth - 0.1f));
        }

        /// <summary>
        /// The doorways a route passes, from the width of every node on it: a run of narrow nodes (under 2 m) closed by a wide node
        /// (2.5 m or more) is one doorway. At least 1: the exit. For the log only.
        /// </summary>
        public static int CountDoorways(IList<float> widths)
        {
            int runs = 0;
            bool seenWide = false, inRun = false;
            foreach (float w in widths)
            {
                if (w >= 2.5f)
                {
                    if (inRun && seenWide) runs++;
                    inRun = false;
                    seenWide = true;
                }
                else if (w < 2f) inRun = true;
            }
            return Math.Max(1, runs);
        }

        /// <summary>Flat distance along the door normal from the door centre to the edge of the hull box, 0.5 m without a hull, at most 4 m.</summary>
        public static float HullClearance(ShotDoorway d, bool hasHull, P3 hullMin, P3 hullMax)
        {
            if (!hasHull) return 0.5f;
            float t = float.MaxValue;
            if (Math.Abs(d.NormalX) > 1e-4f) t = Math.Min(t, ((d.NormalX > 0f ? hullMax.X : hullMin.X) - d.Centre.X) / d.NormalX);
            if (Math.Abs(d.NormalZ) > 1e-4f) t = Math.Min(t, ((d.NormalZ > 0f ? hullMax.Z : hullMin.Z) - d.Centre.Z) / d.NormalZ);
            return Math.Max(0f, Math.Min(4f, t));
        }

        private static float Lateral(ShotDoorway d, P3 p) => (p.X - d.Centre.X) * -d.NormalZ + (p.Z - d.Centre.Z) * d.NormalX;

        /// <summary>
        /// <paramref name="corners"/> is the walk-map route from the slime to the outside of the exit (ship-local, floor points). It may be
        /// empty: then the slime tries the straight way. <paramref name="blocked"/>(a, b, radius, leg) returns the first thing a sphere
        /// sweep hits, or null. Leg 1 is inside, leg 2 outside the door.
        /// </summary>
        public static ShotRouteResult Plan(P3 start, IList<P3> corners, ShotDoorway door, P3 target, bool deckEnd, float lastPeak, float radius,
            bool hasHull, P3 hullMin, P3 hullMax, float hullTop, Func<P3, P3, float, int, ShotBlocker?> blocked, int doorways = 1)
        {
            var inside = ShotRoute.InsidePoint(door, radius);
            var dpt = ShotRoute.DoorPoint(door, radius);
            float floorMin = Math.Min(door.Bottom, start.Y) - 0.5f;
            foreach (var c in corners) floorMin = Math.Min(floorMin, c.Y - 0.5f);

            // The route up to the doorway: stop at the first corner that is at the door, then go to the inside point.
            var wp = new List<P3> { start };
            float cutSide = -(0.5f + radius);
            foreach (var c in corners)
            {
                if (P3.Distance(c, wp[wp.Count - 1]) < 0.05f) continue;
                if (door.Side(c) >= cutSide && Math.Abs(Lateral(door, c)) <= door.HalfWidth + 0.8f) break;
                wp.Add(c);
            }
            wp.Add(inside);
            int k = wp.Count - 1;

            var res = new ShotRouteResult { LastPeak = lastPeak, DoorwaysPassed = doorways };
            var pts = new List<P3> { start };
            ShotRouteResult? fail = null;
            int i = 0;
            while (i < k)
            {
                int next = -1;
                bool first = pts.Count == 1;
                for (int j = k; j > i && next < 0; j--)
                    foreach (float peak in first ? FirstPeaks : NoPeak)
                    {
                        var f = Segment(wp[i], wp[j], peak, door, radius, floorMin, hasHull, hullTop, blocked);
                        // A step of the walk map is known to be walkable. When only the squeezed body is too wide for it
                        // (a node beside a wall, a step that cuts a jamb corner), a thin body still flies it.
                        if (f != null && f.Hit.HasValue && j == i + 1 && radius > NarrowRadius)
                            f = Segment(wp[i], wp[j], peak, door, NarrowRadius, floorMin, hasHull, hullTop, blocked) == null ? null : f;
                        if (f == null) { next = j; if (first) res.FirstPeak = peak; break; }
                        if (j == i + 1) fail ??= f;
                    }
                if (next < 0) return fail!;
                pts.Add(wp[next]);
                i = next;
            }
            if (pts.Count - 1 > MaxInside) return ShotRoute.Fail(1, "the route inside has too many turns", null);
            var last = Segment(pts[pts.Count - 1], dpt, 0f, door, radius, floorMin, hasHull, hullTop, blocked);
            if (last != null) return last;
            pts.Add(dpt);
            int doorIndex = pts.Count - 1;

            // Outside: straight out along the normal, clear of the hull, then the arc to the rest point.
            float want = ShotPath.HullClearance(door, hasHull, hullMin, hullMax) + radius + 0.5f;
            float outDist = Math.Min(want, Math.Max(0.6f, door.Side(target) - 0.3f));
            var outPt = new P3(dpt.X + door.NormalX * outDist, dpt.Y, dpt.Z + door.NormalZ * outDist);
            var hit = blocked(dpt, outPt, radius, 2);
            if (hit.HasValue) return ShotRoute.Fail(2, "something blocks the way straight out of the door", hit);
            var arc = DoorShot.ArcPoints(outPt, target, lastPeak, 14);
            for (int a = 0; a < arc.Count; a++)
                if (door.Side(arc[a]) < -radius - 0.01f) return ShotRoute.Fail(2, "the outside path turns back into the ship", null);
            if (!deckEnd && hasHull
                && !DoorShot.ClearsHull(new[] { target }, new P3(hullMin.X, -1000f, hullMin.Z), new P3(hullMax.X, 1000f, hullMax.Z), hullTop, null, 0f))
                return ShotRoute.Fail(2, "the rest point is not clear of the ship", null);
            for (int a = 1; a < arc.Count; a++)
            {
                hit = blocked(arc[a - 1], arc[a], radius, 2);
                if (hit.HasValue) return ShotRoute.Fail(2, "something blocks the path outside the door", hit);
            }
            pts.Add(outPt);
            pts.Add(target);
            if (pts.Count > MaxPoints) return ShotRoute.Fail(1, "the route has too many points", null);
            res.Ok = true;
            res.Points = pts;
            res.DoorIndex = doorIndex;
            res.Segments = pts.Count - 1;
            return res;
        }

        /// <summary>Null when the segment is clear, else the failure. Sampled, and each step is swept with the squeezed body.</summary>
        private static ShotRouteResult? Segment(P3 a, P3 b, float peak, ShotDoorway door, float radius, float floorMin, bool hasHull, float hullTop,
            Func<P3, P3, float, int, ShotBlocker?> blocked)
        {
            int n = Math.Max(peak > 0f ? 12 : 3, (int)Math.Ceiling(P3.Distance(a, b) / StepLength) + 1);
            var samples = DoorShot.ArcPoints(a, b, peak, n);
            P3? prev = null;
            foreach (var p in samples)
            {
                if (door.Side(p) > radius + 0.01f && Math.Abs(Lateral(door, p)) < door.HalfWidth + 0.3f)
                    return ShotRoute.Fail(1, "the path leaves the room through the door plane", null);
                if (p.Y < floorMin) return ShotRoute.Fail(1, "the path goes under the floor", null);
                if (hasHull && p.Y > hullTop - radius) return ShotRoute.Fail(1, "the path rises through the ceiling", null);
                if (prev.HasValue)
                {
                    var hit = blocked(prev.Value, p, radius, 1);
                    if (hit.HasValue) return ShotRoute.Fail(1, "something blocks the path to the door", hit);
                }
                prev = p;
            }
            return null;
        }
    }
}
