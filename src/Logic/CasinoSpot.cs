using System;
using System.Collections.Generic;

namespace GoodForBusiness.Logic
{
    /// <summary>Picks where a Casino Slime stands to watch a game. Pure.</summary>
    public static class CasinoSpot
    {
        public const float MinFromGame = 1.5f;
        public const float MaxFromGame = 3f;
        public const float AwayFromPlayer = 1.2f;
        public const float AwayFromInteract = 1.2f;

        /// <summary>
        /// Picks one of the candidate ground points. It is 1.5 to 3 m from the game, at least 1.2 m from the player and from the machine's
        /// interact point, and apart from other slimes. Yaw is the angle, in degrees, that faces the game. False when nothing fits.
        /// </summary>
        public static bool Pick((float x, float z) game, (float x, float z)? interact, (float x, float z)? player,
            IReadOnlyList<(float x, float z)> candidates, IReadOnlyList<(float x, float z, float r)> others, float myRadius,
            Random rng, out (float x, float z) spot, out float yaw)
        {
            spot = default;
            yaw = 0f;
            if (candidates == null || candidates.Count == 0) return false;
            var fit = new List<(float x, float z)>();
            foreach (var c in candidates)
            {
                float d = Dist(c, game);
                if (d < MinFromGame || d > MaxFromGame) continue;
                if (interact.HasValue && Dist(c, interact.Value) < AwayFromInteract) continue;
                if (player.HasValue && Dist(c, player.Value) < AwayFromPlayer) continue;
                bool clear = true;
                if (others != null)
                    foreach (var o in others)
                        if (Dist(c, (o.x, o.z)) < o.r + myRadius + LaunchSpots.ApartExtra) { clear = false; break; }
                if (clear) fit.Add(c);
            }
            if (fit.Count == 0) return false;
            spot = fit[rng.Next(fit.Count)];
            yaw = YawToward(spot, game);
            return true;
        }

        /// <summary>Candidate points on rings around the game, for sampling the ground.</summary>
        public static List<(float x, float z)> Candidates((float x, float z) game)
            => LaunchSpots.RingPoints(game, MinFromGame, MaxFromGame, 12, 3);

        /// <summary>Degrees about the vertical axis, 0 along +z, that look from a point toward a target.</summary>
        public static float YawToward((float x, float z) from, (float x, float z) to)
            => (float)(Math.Atan2(to.x - from.x, to.z - from.z) * 180.0 / Math.PI);

        private static float Dist((float x, float z) a, (float x, float z) b)
        {
            float dx = a.x - b.x, dz = a.z - b.z;
            return (float)Math.Sqrt(dx * dx + dz * dz);
        }
    }
}
