using System;
using System.Collections.Generic;

namespace GoodForBusiness.Logic
{
    /// <summary>Picks the next game a Casino Slime visits when nobody plays. Pure.</summary>
    public static class CasinoTour
    {
        public const float DwellMinSeconds = 12f;
        public const float DwellMaxSeconds = 25f;
        /// <summary>The slime picks among this many of the nearest games.</summary>
        public const int Nearest = 3;

        public static float Dwell(double roll)
        {
            if (double.IsNaN(roll) || roll < 0) roll = 0;
            if (roll > 1) roll = 1;
            return DwellMinSeconds + (float)roll * (DwellMaxSeconds - DwellMinSeconds);
        }

        /// <summary>The index of the next game: never the last one (unless it is the only one), one of the nearest few at random. -1 for none.</summary>
        public static int Next(IReadOnlyList<(float x, float z)> games, int last, (float x, float z) from, Random rng)
        {
            if (games == null || games.Count == 0) return -1;
            if (games.Count == 1) return 0;
            var order = new List<int>();
            for (int i = 0; i < games.Count; i++) if (i != last) order.Add(i);
            order.Sort((a, b) => Dist(games[a], from).CompareTo(Dist(games[b], from)));
            int n = Math.Min(Nearest, order.Count);
            return order[rng.Next(n)];
        }

        private static float Dist((float x, float z) a, (float x, float z) b)
        {
            float dx = a.x - b.x, dz = a.z - b.z;
            return dx * dx + dz * dz;
        }
    }
}
