using System;
using System.Collections.Generic;

namespace GoodForBusiness.Logic
{
    /// <summary>
    /// Landing points that look scattered, not drawn with a compass. Each slime gets a wanted distance from the hull, drawn from
    /// a range that grows with the herd, and takes a free spot near that distance. The range never passes the setting's maximum.
    /// All of it is seeded, so the host's pick can be repeated in a test.
    /// </summary>
    public static class LandingScatter
    {
        /// <summary>A herd of this size uses the whole range.</summary>
        public const int FullHerd = 48;
        /// <summary>The smallest share of the range a tiny herd uses.</summary>
        public const float MinShare = 0.5f;
        /// <summary>Above 1 favours near distances.</summary>
        public const float Skew = 1.15f;
        /// <summary>Share of door-size samples drawn uniformly over the whole range, so a crowded herd still finds room out to the cap.</summary>
        public const float UniformShare = 0.25f;
        /// <summary>How far the seeded jitter moves a too-big slime's rank, in metres. It varies the angle inside a sector.</summary>
        public const float JitterMeters = 2f;

        /// <summary>The farthest wanted distance for a herd of n: min plus a herd-sized share of (max - min). Never above max.</summary>
        public static float Reach(int n, float min, float max)
        {
            if (max <= min) return min;
            float share = (float)Math.Sqrt(Math.Max(0, n) / (double)FullHerd);
            share = Math.Min(1f, Math.Max(MinShare, share));
            return min + (max - min) * share;
        }

        /// <summary>A wanted distance in [min, reach], skewed toward min.</summary>
        public static float Want(Random rng, float min, float reach)
        {
            if (reach <= min) return min;
            double u = rng.NextDouble();
            return min + (reach - min) * (float)Math.Pow(u, Skew);
        }

        /// <summary>A stable hash of two values into [0, 1).</summary>
        public static float Jitter(int seed, int id)
        {
            unchecked
            {
                uint h = (uint)seed * 2654435761u ^ (uint)id * 2246822519u;
                h ^= h >> 15; h *= 2246822519u; h ^= h >> 13; h *= 3266489917u; h ^= h >> 16;
                return (h & 0xFFFFFF) / (float)0x1000000;
            }
        }

        /// <summary>A stable hash of values into a seed.</summary>
        public static int Seed(int a, int b = 0, int c = 0)
        {
            unchecked
            {
                int h = 17;
                h = h * 31 + a;
                h = h * 31 + b;
                h = h * 31 + c;
                return h;
            }
        }

        /// <summary>
        /// Candidate points round the hull box: a random angle and a wanted distance each. Most draw from [min, reach], skewed near;
        /// a share draws uniformly from [min, max].
        /// </summary>
        public static List<(float x, float z)> Samples(Random rng, (float x, float z) hullMin, (float x, float z) hullMax, float min, float reach, float max, int count)
        {
            var list = new List<(float x, float z)>(Math.Max(0, count));
            if (count < 1 || max < min) return list;
            for (int i = 0; i < count; i++)
            {
                double angle = rng.NextDouble() * Math.PI * 2.0;
                float d = rng.NextDouble() < UniformShare ? min + (max - min) * (float)rng.NextDouble() : Want(rng, min, Math.Min(reach, max));
                list.Add(ShipHull.PointAt(hullMin, hullMax, angle, d));
            }
            return list;
        }
    }
}
