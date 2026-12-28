using System;
using System.Collections.Generic;

namespace GoodForBusiness.Logic
{
    public enum TrailMiss { DoorsUnknown, NoMeshNearStart, NoMeshNearDoor, PathPartial, PathInvalid }

    /// <summary>One try at a trail route from one start point. Corners run from the start toward the door.</summary>
    public struct TrailTry
    {
        public string Label;
        public bool Sampled;
        public bool Complete;
        public bool Partial;
        public List<(float x, float y, float z)> Corners;
    }

    /// <summary>Pure rules for starting a Scout's scent trail: radius, route choice, joins and the once-per-landing miss log.</summary>
    public static class TrailStart
    {
        public static float SampleRadius(float bodyRadius) => Math.Max(4f, bodyRadius + 4f);

        /// <summary>The first complete try wins. Else the partial try whose last corner is nearest the door. Else -1.</summary>
        public static int Pick(IReadOnlyList<TrailTry> tries, (float x, float y, float z) door, out bool partial)
        {
            partial = false;
            for (int i = 0; i < tries.Count; i++)
                if (tries[i].Complete && tries[i].Corners != null && tries[i].Corners.Count >= 2) return i;
            int best = -1;
            float bestD = float.MaxValue;
            for (int i = 0; i < tries.Count; i++)
            {
                var c = tries[i].Corners;
                if (!tries[i].Partial || c == null || c.Count < 2) continue;
                float d = Dist(c[c.Count - 1], door);
                if (d < bestD) { bestD = d; best = i; }
            }
            partial = best >= 0;
            return best;
        }

        /// <summary>
        /// back is the path from the door toward the start. When the flat gap between the two ends fits the jump reach
        /// and the rise fits the max rise, the route is fwd + reversed back. Else it is fwd alone.
        /// </summary>
        public static bool Join(IReadOnlyList<(float x, float y, float z)> fwd, IReadOnlyList<(float x, float y, float z)> back,
            float reach, float maxRise, out List<(float x, float y, float z)> route)
        {
            route = new List<(float x, float y, float z)>(fwd);
            if (fwd.Count == 0 || back == null || back.Count == 0) return false;
            var a = fwd[fwd.Count - 1];
            var b = back[back.Count - 1];
            float flat = (float)Math.Sqrt((a.x - b.x) * (a.x - b.x) + (a.z - b.z) * (a.z - b.z));
            if (flat > reach || Math.Abs(a.y - b.y) > maxRise) return false;
            for (int i = back.Count - 1; i >= 0; i--) route.Add(back[i]);
            return true;
        }

        public static float Dist((float x, float y, float z) a, (float x, float y, float z) b)
        {
            float dx = a.x - b.x, dy = a.y - b.y, dz = a.z - b.z;
            return (float)Math.Sqrt(dx * dx + dy * dy + dz * dz);
        }

        public static string MissLine(TrailMiss miss, string detail)
        {
            string why;
            switch (miss)
            {
                case TrailMiss.DoorsUnknown: why = "doors unknown"; break;
                case TrailMiss.NoMeshNearStart: why = "no NavMesh near the start " + detail; break;
                case TrailMiss.NoMeshNearDoor: why = "no NavMesh near the main entrance " + detail; break;
                case TrailMiss.PathPartial: why = "path from " + detail; break;
                default: why = "path from " + detail + " invalid"; break;
            }
            return "Scent trail not started: " + why;
        }
    }

    /// <summary>Logs each key once, until Reset (a new landing).</summary>
    public sealed class TrailMissLog
    {
        private readonly HashSet<string> _seen = new HashSet<string>();
        public bool ShouldLog(string key) => _seen.Add(key);
        public void Reset() => _seen.Clear();
    }
}
