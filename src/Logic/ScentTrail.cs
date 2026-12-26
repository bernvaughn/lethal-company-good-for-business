using System;
using System.Collections.Generic;

namespace GoodForBusiness.Logic
{
    /// <summary>Pure maths for the trail of motes a too-big Scout leaves. A route is a list of points.</summary>
    public static class ScentTrail
    {
        public const int MaxMotes = 200;
        public const float MoteSpeed = 1.2f;
        public const float LaunchSeconds = 6f;
        public const float FadeIn = 0.1f;
        public const float FadeOut = 0.25f;

        public static float Length(IList<(float x, float y, float z)> route)
        {
            float len = 0f;
            if (route == null) return 0f;
            for (int i = 1; i < route.Count; i++) len += Dist(route[i - 1], route[i]);
            return len;
        }

        private static float Dist((float x, float y, float z) a, (float x, float y, float z) b)
        {
            float dx = b.x - a.x, dy = b.y - a.y, dz = b.z - a.z;
            return (float)Math.Sqrt(dx * dx + dy * dy + dz * dz);
        }

        /// <summary>Position and unit direction of the route at distance d. d is clamped to the route.</summary>
        public static ((float x, float y, float z) pos, (float x, float y, float z) dir) PointAt(IList<(float x, float y, float z)> route, float d)
        {
            if (route == null || route.Count == 0) return ((0f, 0f, 0f), (0f, 0f, 0f));
            if (route.Count == 1) return (route[0], (0f, 0f, 0f));
            d = Math.Max(0f, d);
            (float x, float y, float z) lastDir = (0f, 0f, 0f);
            for (int i = 1; i < route.Count; i++)
            {
                var a = route[i - 1];
                var b = route[i];
                float seg = Dist(a, b);
                if (seg <= 1e-6f) continue;
                var dir = ((b.x - a.x) / seg, (b.y - a.y) / seg, (b.z - a.z) / seg);
                lastDir = dir;
                if (d <= seg || i == route.Count - 1)
                {
                    float t = Math.Min(d, seg);
                    return ((a.x + dir.Item1 * t, a.y + dir.Item2 * t, a.z + dir.Item3 * t), dir);
                }
                d -= seg;
            }
            return (route[route.Count - 1], lastDir);
        }

        /// <summary>Distances along the route where motes start: 0, spacing, 2 spacing ... below the length. The count is capped, and a capped count widens the spacing evenly.</summary>
        public static List<float> SpawnDistances(float length, float spacing, int cap = MaxMotes)
        {
            var list = new List<float>();
            if (length <= 0f || spacing <= 0f || cap <= 0) return list;
            int count = (int)Math.Ceiling(length / spacing);
            if (count > cap) { count = cap; spacing = length / cap; }
            for (int i = 0; i < count; i++) list.Add(i * spacing);
            return list;
        }

        /// <summary>Mote life in seconds. A stage above the first too-big stage lives twice as long.</summary>
        public static float Lifetime(float baseSeconds, int stage, int firstTooBig)
            => stage > firstTooBig ? baseSeconds * 2f : baseSeconds;

        /// <summary>A deterministic phase in seconds for mote i, so every peer shows the same trail.</summary>
        public static float Phase(int index, float lifetime)
        {
            double f = index * 0.618033988749895;
            f -= Math.Floor(f);
            return (float)(f * lifetime);
        }

        /// <summary>Where a mote is at the given time. Distance never goes back, so it moves toward the route end. Alpha fades in and out.</summary>
        public static (float distance, float alpha, float age) Mote(float spawnD, float phase, float time, float lifetime, float speed, float length)
        {
            if (lifetime <= 0f) return (Math.Min(spawnD, length), 0f, 0f);
            float age = (time + phase) % lifetime;
            if (age < 0f) age += lifetime;
            float d = Math.Min(length, spawnD + speed * age);
            float t = age / lifetime;
            float a = 1f;
            if (t < FadeIn) a = t / FadeIn;
            else if (t > 1f - FadeOut) a = (1f - t) / FadeOut;
            return (d, Math.Max(0f, Math.Min(1f, a)), age);
        }
    }
}
