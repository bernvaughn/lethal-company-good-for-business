using System;
using System.Collections.Generic;
using System.Globalization;

namespace GoodForBusiness.Logic
{
    /// <summary>A monster that a travelling slime has to think about.</summary>
    public struct TravelThreat
    {
        public (float x, float z) Pos;
        /// <summary>The monster closes on the slime (measured, see <see cref="MonsterTrack"/>).</summary>
        public bool Chasing;
        /// <summary>The monster stays in one place (a spider in its burrow, a web or ambush spider).</summary>
        public bool Stationary;
        public string Name;
        /// <summary>The monster hurts whatever is near it. The slime goes around at AlwaysKeepClearMeters, never flees or turns back for it.</summary>
        public bool KeepClear;
        /// <summary>When above 0, the circle the route goes around (a turret's fire range). 0 uses the configured keep-clear radius.</summary>
        public float Radius;
    }

    public enum DetourVerdict { Clear, GoAround, Hold, Flee }

    /// <summary>
    /// What a travelling slime does about the monsters near its route: carry on, go around on a bent route, hold (wait and retry) or flee.
    /// Pure rules, no game types. The game code supplies the route, the threats and two checks on the walk map.
    /// </summary>
    public static class MonsterDetour
    {
        public const float KeepClearDefault = 10f;
        public const float FleeDefault = 6f;
        public const float AlwaysKeepClearDefault = 12f;
        /// <summary>A threat that moved this far since the last plan makes a new plan.</summary>
        public const float ReplanMeters = 3f;
        /// <summary>The ring the route follows is a little wider than the keep-clear circle.</summary>
        public const float RingScale = 1.15f;
        private const float RingStepRadians = (float)(Math.PI / 6.0);
        private const int MaxPasses = 4;

        public static string GoAroundLine(string kind, string monster, float distance, float extra)
            => "Slime goes around (" + monster + ", " + kind + "): " + distance.ToString("0.0", CultureInfo.InvariantCulture)
               + " m, detour +" + extra.ToString("0.0", CultureInfo.InvariantCulture) + " m";

        public static string KeepClearLine(string kind, string monster, float distance, float extra)
            => "Slime keeps clear (" + monster + ", " + kind + "): " + distance.ToString("0.0", CultureInfo.InvariantCulture)
               + " m, detour +" + extra.ToString("0.0", CultureInfo.InvariantCulture) + " m";

        /// <summary>
        /// The verdict for a slime at the start of <paramref name="route"/>. On GoAround, <paramref name="detour"/> is the bent route.
        /// <paramref name="who"/> is the index of the threat that decided it, or -1.
        /// </summary>
        public static DetourVerdict Assess(
            IReadOnlyList<(float x, float z)> route, IReadOnlyList<TravelThreat> threats, float keepClear, float flee,
            Func<(float x, float z), bool> walkable, Func<(float x, float z), (float x, float z), bool> legOk,
            out List<(float x, float z)>? detour, out int who, out float extra, bool brave = false, float alwaysKeepClear = 0f)
        {
            detour = null; who = -1; extra = 0f;
            if (route == null || route.Count == 0 || threats == null || threats.Count == 0) return DetourVerdict.Clear;
            var slime = route[0];
            var goal = route[route.Count - 1];
            float fleeR = Math.Min(flee, keepClear);

            // Flee: too close, or chasing. A monster that stays in one place only flees the slime by being close.
            // A brave slime (on a job) never flees from where a monster is. Only a monster that targets it matters, and the caller handles that.
            for (int i = 0; i < threats.Count && !brave; i++)
            {
                var t = threats[i];
                if (t.KeepClear) continue; // go around, never turn back
                if (Dist(t.Pos, slime) < fleeR || (t.Chasing && !t.Stationary)) { who = i; return DetourVerdict.Flee; }
            }

            var near = new List<int>();
            for (int i = 0; i < threats.Count; i++)
                if (OnRoute(threats[i].Pos, route, slime, goal, RadiusOf(threats[i], keepClear, alwaysKeepClear))) near.Add(i);
            if (near.Count == 0) return DetourVerdict.Clear;

            who = Nearest(threats, near, slime);
            var circles = new List<((float x, float z) c, float r)>();
            bool mobile = false;
            foreach (var i in near) { circles.Add((threats[i].Pos, RadiusOf(threats[i], keepClear, alwaysKeepClear))); if (!threats[i].Stationary) mobile = true; }

            var bent = Detour(route, circles, walkable, legOk);
            bool anyKeepClear = false;
            foreach (var i in near) if (threats[i].KeepClear) anyKeepClear = true;
            if (bent == null && anyKeepClear) return DetourVerdict.Hold; // never shrink its circle, never pass: wait at the edge and retry
            if (bent == null && (!mobile || brave))
            {
                // Monsters that stay put: try again with a smaller circle. With no route, carry on. Only the flee rule stops the slime.
                circles.Clear();
                foreach (var i in near) circles.Add((threats[i].Pos, fleeR + 1f));
                bent = Detour(route, circles, walkable, legOk);
                if (bent == null) { who = -1; return DetourVerdict.Clear; }
            }
            if (bent == null) return DetourVerdict.Hold;
            detour = bent;
            extra = Math.Max(0f, Length(bent) - Length(route));
            return DetourVerdict.GoAround;
        }

        private static float RadiusOf(TravelThreat t, float keepClear, float alwaysKeepClear)
            => t.Radius > 0f ? t.Radius : t.KeepClear ? Math.Max(keepClear, alwaysKeepClear) : keepClear;

        /// <summary>
        /// Drops a threat that has its own radius when the slime or the goal lies inside that circle.
        /// Such a route could never go round it, and the slime would hold for ever. Returns the kept indices.
        /// </summary>
        public static List<int> KeepRelevant(IReadOnlyList<TravelThreat> threats, (float x, float z) slime, (float x, float z) goal)
        {
            var keep = new List<int>();
            for (int i = 0; i < threats.Count; i++)
            {
                var t = threats[i];
                if (t.Radius > 0f && (Dist(t.Pos, goal) < t.Radius || Dist(t.Pos, slime) < t.Radius)) continue;
                keep.Add(i);
            }
            return keep;
        }

        /// <summary>True when the monster is within keepClear of the route ahead. A monster behind the slime counts only beyond the first corner.</summary>
        private static bool OnRoute((float x, float z) m, IReadOnlyList<(float x, float z)> route, (float x, float z) slime, (float x, float z) goal, float keepClear)
        {
            float toGoal = Dist(slime, goal);
            bool behind = (m.x - slime.x) * (goal.x - slime.x) + (m.z - slime.z) * (goal.z - slime.z) < 0f && Dist(m, goal) > toGoal;
            int from = behind ? 1 : 0;
            if (route.Count == 1) return !behind && Dist(m, route[0]) < keepClear;
            for (int k = from; k + 1 < route.Count; k++)
                if (DistractRoute.SegmentDistance(m, route[k], route[k + 1]) < keepClear) return true;
            return false;
        }

        private static int Nearest(IReadOnlyList<TravelThreat> threats, List<int> idx, (float x, float z) p)
        {
            int best = idx[0];
            float bd = float.MaxValue;
            foreach (var i in idx) { float d = Dist(threats[i].Pos, p); if (d < bd) { bd = d; best = i; } }
            return best;
        }

        /// <summary>
        /// Bends the route round every circle it cuts, on the shorter side that is walkable. Returns null when no side works.
        /// A leg that only leaves a circle the slime already stands in is fine.
        /// </summary>
        public static List<(float x, float z)>? Detour(
            IReadOnlyList<(float x, float z)> route, IReadOnlyList<((float x, float z) c, float r)> circles,
            Func<(float x, float z), bool> walkable, Func<(float x, float z), (float x, float z), bool> legOk)
        {
            var path = new List<(float x, float z)>(route);
            if (path.Count < 2) return path;
            var goal = path[path.Count - 1];
            foreach (var c in circles) if (Dist(goal, c.c) < c.r) return null;
            for (int pass = 0; pass < MaxPasses * Math.Max(1, circles.Count); pass++)
            {
                int seg = -1, which = -1;
                for (int k = 0; k + 1 < path.Count && seg < 0; k++)
                    for (int j = 0; j < circles.Count; j++)
                        if (Cuts(path[k], path[k + 1], circles[j])) { seg = k; which = j; break; }
                if (seg < 0) return path;
                List<(float x, float z)>? best = null;
                float bestLen = float.MaxValue;
                for (int side = -1; side <= 1; side += 2)
                {
                    var ring = RingPoints(path[seg], path[seg + 1], circles[which], side);
                    if (ring == null || !RingOk(path[seg], path[seg + 1], ring, circles, which, walkable, legOk)) continue;
                    float len = Length(ring) + Dist(path[seg], ring[0]) + Dist(ring[ring.Count - 1], path[seg + 1]);
                    if (len < bestLen) { bestLen = len; best = ring; }
                }
                if (best == null) return null;
                path.InsertRange(seg + 1, best);
            }
            return null;
        }

        private static bool Cuts((float x, float z) a, (float x, float z) b, ((float x, float z) c, float r) circle)
        {
            float d = DistractRoute.SegmentDistance(circle.c, a, b);
            if (d >= circle.r - 0.01f) return false;
            // A leg that starts inside the circle and never gets nearer to the centre is the slime walking out.
            float da = Dist(a, circle.c);
            return !(da < circle.r && Math.Abs(da - d) < 0.01f);
        }

        private static List<(float x, float z)>? RingPoints((float x, float z) a, (float x, float z) b, ((float x, float z) c, float r) circle, int side)
        {
            float big = circle.r * RingScale;
            float da = Dist(a, circle.c), db = Dist(b, circle.c);
            float ta = Angle(a, circle.c), tb = Angle(b, circle.c);
            float entry = ta + side * (da > big ? (float)Math.Acos(big / da) : 0f);
            float exit = tb - side * (db > big ? (float)Math.Acos(big / db) : 0f);
            float sweep = (exit - entry) * side;
            sweep = (float)(sweep - Math.Floor(sweep / (2 * Math.PI)) * 2 * Math.PI);
            if (sweep > 1.5 * Math.PI) return null;
            int steps = Math.Max(1, (int)Math.Ceiling(sweep / RingStepRadians));
            var pts = new List<(float x, float z)>();
            for (int s = 0; s <= steps; s++)
            {
                float ang = entry + side * sweep * s / steps;
                pts.Add((circle.c.x + (float)Math.Cos(ang) * big, circle.c.z + (float)Math.Sin(ang) * big));
            }
            return pts;
        }

        private static bool RingOk(
            (float x, float z) a, (float x, float z) b, List<(float x, float z)> ring, IReadOnlyList<((float x, float z) c, float r)> circles,
            int own, Func<(float x, float z), bool> walkable, Func<(float x, float z), (float x, float z), bool> legOk)
        {
            for (int i = 0; i < ring.Count; i++)
            {
                for (int j = 0; j < circles.Count; j++)
                    if (j != own && Dist(ring[i], circles[j].c) < circles[j].r) return false;
                if (!walkable(ring[i])) return false;
            }
            if (!legOk(a, ring[0])) return false;
            for (int i = 0; i + 1 < ring.Count; i++) if (!legOk(ring[i], ring[i + 1])) return false;
            return legOk(ring[ring.Count - 1], b);
        }

        public static float Length(IReadOnlyList<(float x, float z)> path)
        {
            float len = 0f;
            for (int i = 0; i + 1 < path.Count; i++) len += Dist(path[i], path[i + 1]);
            return len;
        }

        private static float Angle((float x, float z) p, (float x, float z) c) => (float)Math.Atan2(p.z - c.z, p.x - c.x);

        private static float Dist((float x, float z) a, (float x, float z) b)
        {
            float dx = a.x - b.x, dz = a.z - b.z;
            return (float)Math.Sqrt(dx * dx + dz * dz);
        }
    }

    /// <summary>Short position history per monster. Says whether a monster stays in one place and whether it closes on a spot.</summary>
    public sealed class MonsterTrack
    {
        public const float StationaryMeters = 1.5f;
        public const float StationaryWindow = 8f;
        public const float StationaryMinSeconds = 5f;
        public const float ClosingMeters = 1.5f;
        public const float ClosingWindow = 2f;
        public const float ClosingRange = 8f;
        private const float SampleEvery = 0.5f;

        private readonly Dictionary<int, List<(float t, (float x, float z) p)>> _samples = new Dictionary<int, List<(float, (float, float))>>();

        public void Sample(int id, float now, (float x, float z) pos)
        {
            if (!_samples.TryGetValue(id, out var list)) _samples[id] = list = new List<(float, (float, float))>();
            if (list.Count > 0 && now - list[list.Count - 1].t < SampleEvery) return;
            list.Add((now, pos));
            while (list.Count > 0 && now - list[0].t > StationaryWindow + 4f) list.RemoveAt(0);
        }

        public void Prune(ISet<int> alive)
        {
            var gone = new List<int>();
            foreach (var k in _samples.Keys) if (!alive.Contains(k)) gone.Add(k);
            foreach (var k in gone) _samples.Remove(k);
        }

        /// <summary>True when the monster moved less than 1.5 m over the last 8 s and has been seen for 5 s. A new monster counts as mobile.</summary>
        public bool Stationary(int id, float now)
        {
            if (!_samples.TryGetValue(id, out var list) || list.Count < 2) return false;
            if (now - list[0].t < StationaryMinSeconds) return false;
            var last = list[list.Count - 1].p;
            foreach (var s in list)
            {
                if (now - s.t > StationaryWindow) continue;
                if (Dist(s.p, last) >= StationaryMeters) return false;
            }
            return true;
        }

        /// <summary>True when the monster is within 8 m of the spot and came 1.5 m nearer in the last 2 s.</summary>
        public bool Closing(int id, float now, (float x, float z) spot)
        {
            if (!_samples.TryGetValue(id, out var list) || list.Count < 2) return false;
            var cur = list[list.Count - 1].p;
            float dNow = Dist(cur, spot);
            if (dNow > ClosingRange) return false;
            for (int i = list.Count - 2; i >= 0; i--)
            {
                if (now - list[i].t < ClosingWindow - 0.6f) continue;
                return Dist(list[i].p, spot) - dNow >= ClosingMeters;
            }
            return false;
        }

        private static float Dist((float x, float z) a, (float x, float z) b)
        {
            float dx = a.x - b.x, dz = a.z - b.z;
            return (float)Math.Sqrt(dx * dx + dz * dz);
        }
    }
}
