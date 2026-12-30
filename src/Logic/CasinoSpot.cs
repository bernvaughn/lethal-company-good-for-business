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


        // ---- Watching beside the player ----

        public const float MinFromPlayerEdge = 1.5f;
        public const float MinFromGameEdge = 0.5f;
        public const float ConeDegrees = 60f;
        public const float BehindDegrees = 90f;
        public const float RingHalfWidth = 0.5f;
        public const float FallbackReach = 5f;
        /// <summary>The view cone only counts within this distance of the player. Farther away, the slime is not in the way.</summary>
        public const float ConeReachMeters = 8f;
        /// <summary>A refusal of a spot lasts this long, or until the slime moved this far from where it refused.</summary>
        public const float RefusalSeconds = 30f;
        public const float RefusalMoveMeters = 3f;

        public static bool RefusalLive(float ageSeconds, float movedMeters)
            => ageSeconds < RefusalSeconds && movedMeters <= RefusalMoveMeters;

        /// <summary>A candidate ground point. Sight is true when a line from it to the game is clear.</summary>
        public readonly struct Cand
        {
            public readonly float X, Z;
            public readonly bool Sight;
            public Cand(float x, float z, bool sight) { X = x; Z = z; Sight = sight; }
        }

        /// <summary>The answer of PickNearPlayer. Counts say why nearer spots were refused.</summary>
        public sealed class Result
        {
            public bool Found;
            public (float x, float z) Spot;
            public float Yaw;
            public float PlayerGap;
            public float GameGap;
            public bool Behind;
            public bool Fallback;
            public int NearPlayer, InCone, NearGame, Taken, NoSight, TooFar, OutOfRing;

            public string RefusalText()
            {
                var parts = new List<string>();
                if (NearPlayer > 0) parts.Add($"{NearPlayer} too near the player");
                if (InCone > 0) parts.Add($"{InCone} in view cone");
                if (NearGame > 0) parts.Add($"{NearGame} near the game");
                if (Taken > 0) parts.Add($"{Taken} taken");
                if (NoSight > 0) parts.Add($"{NoSight} without sight");
                if (TooFar > 0) parts.Add($"{TooFar} too far");
                return parts.Count == 0 ? "none" : string.Join(", ", parts);
            }
        }

        /// <summary>
        /// Picks where a slime stands to watch a player at a game. The body edge keeps 1.5 m from the player and 0.5 m from the game, and the
        /// spot is outside the view cone (60 degrees either side of the line from the player to the game). It prefers a ring round the player
        /// (watchDistance +- 0.5 m, behind the shoulder line first). A full ring falls back to the nearest clear spot up to 5 m with sight.
        /// </summary>
        public static Result PickNearPlayer((float x, float z) player, (float x, float z, float r) game, IReadOnlyList<Cand> candidates,
            IReadOnlyList<(float x, float z, float r)> others, float myRadius, float watchDistance, Random rng)
        {
            var res = new Result();
            if (candidates == null) return res;
            float lo = Math.Max(watchDistance - RingHalfWidth, MinFromPlayerEdge + myRadius);
            float hi = Math.Max(watchDistance + RingHalfWidth, lo + 0.5f);
            var ring = new List<(Cand c, float score)>();
            var far = new List<(Cand c, float d)>();
            foreach (var c in candidates)
            {
                float dp = Dist((c.X, c.Z), player);
                if (dp - myRadius < MinFromPlayerEdge) { res.NearPlayer++; continue; }
                if (Dist((c.X, c.Z), (game.x, game.z)) - game.r - myRadius < MinFromGameEdge) { res.NearGame++; continue; }
                if (InCone(player, (game.x, game.z), (c.X, c.Z))) { res.InCone++; continue; }
                if (!Clear((c.X, c.Z), others, myRadius, out float gap)) { res.Taken++; continue; }
                if (dp > FallbackReach) { res.TooFar++; continue; }
                if (dp >= lo && dp <= hi)
                {
                    float ang = AngleAt(player, (game.x, game.z), (c.X, c.Z));
                    float score = (ang >= BehindDegrees ? 0f : 100f) + Math.Abs(dp - watchDistance) * 10f - Math.Min(gap, 5f)
                        + (float)rng.NextDouble() * 0.01f;
                    ring.Add((c, score));
                }
                else if (c.Sight) far.Add((c, dp));
                else res.NoSight++;
            }
            if (ring.Count > 0)
            {
                ring.Sort((a, b) => a.score.CompareTo(b.score));
                return Fill(res, ring[0].c, player, game, myRadius, false);
            }
            if (far.Count > 0)
            {
                far.Sort((a, b) => a.d.CompareTo(b.d));
                return Fill(res, far[0].c, player, game, myRadius, true);
            }
            return res;
        }

        private static Result Fill(Result res, Cand c, (float x, float z) player, (float x, float z, float r) game, float myR, bool fallback)
        {
            res.Found = true;
            res.Spot = (c.X, c.Z);
            res.Yaw = YawToward(res.Spot, (game.x, game.z));
            res.PlayerGap = Dist(res.Spot, player) - myR;
            res.GameGap = Dist(res.Spot, (game.x, game.z)) - game.r - myR;
            res.Behind = AngleAt(player, (game.x, game.z), res.Spot) >= BehindDegrees;
            res.Fallback = fallback;
            return res;
        }

        private static bool Clear((float x, float z) c, IReadOnlyList<(float x, float z, float r)> others, float myR, out float minGap)
        {
            minGap = float.MaxValue;
            if (others == null) return true;
            foreach (var o in others)
            {
                float d = Dist(c, (o.x, o.z));
                float need = o.r + myR + LaunchSpots.ApartExtra;
                if (d < need) return false;
                minGap = Math.Min(minGap, d - need);
            }
            return true;
        }

        /// <summary>The angle in degrees at the player between the game and a point.</summary>
        public static float AngleAt((float x, float z) player, (float x, float z) game, (float x, float z) p)
        {
            double ax = game.x - player.x, az = game.z - player.z, bx = p.x - player.x, bz = p.z - player.z;
            double la = Math.Sqrt(ax * ax + az * az), lb = Math.Sqrt(bx * bx + bz * bz);
            if (la < 1e-4 || lb < 1e-4) return 180f;
            double cos = Math.Max(-1.0, Math.Min(1.0, (ax * bx + az * bz) / (la * lb)));
            return (float)(Math.Acos(cos) * 180.0 / Math.PI);
        }

        /// <summary>True when the point is within the cone toward the game, or is between the player and the game.</summary>
        public static bool InCone((float x, float z) player, (float x, float z) game, (float x, float z) p)
            => AngleAt(player, game, p) <= ConeDegrees;

        /// <summary>True when a slime that stands at a point must move: it is too near the player or in the player's view cone.</summary>
        public static bool NeedsBackOff((float x, float z) slime, float myRadius, (float x, float z) player, (float x, float z) game)
            => Dist(slime, player) - myRadius < MinFromPlayerEdge || (Dist(slime, player) <= ConeReachMeters && InCone(player, game, slime));

        /// <summary>Candidate points round the player: 24 angles, 1.5 to 5 m in 0.5 m steps.</summary>
        public static List<(float x, float z)> CandidatesAroundPlayer((float x, float z) player)
        {
            var list = new List<(float x, float z)>();
            for (float r = 1.5f; r <= FallbackReach + 0.001f; r += 0.5f)
                for (int i = 0; i < 24; i++)
                {
                    double a = i * Math.PI * 2.0 / 24.0;
                    list.Add((player.x + (float)Math.Sin(a) * r, player.z + (float)Math.Cos(a) * r));
                }
            return list;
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

    /// <summary>How many watch-spot points each rule refused. For the "no watch spot" log line.</summary>
    public struct SpotRefusals
    {
        public int Cone, NearGame, NoFloor, WrongLevel, NoRoom, Checked;

        public string Text()
        {
            var parts = new List<string>();
            void Add(int n, string what) { if (n > 0) parts.Add($"{n} {what}"); }
            Add(Cone, "in the view cone");
            Add(NearGame, "too near the game");
            Add(NoFloor, "no floor hit");
            Add(WrongLevel, "wrong level or outside");
            Add(NoRoom, "no room for the body");
            return parts.Count == 0 ? "none refused" : string.Join(", ", parts);
        }
    }
}
