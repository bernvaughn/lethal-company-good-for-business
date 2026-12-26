using System;
using System.Collections.Generic;

namespace GoodForBusiness.Logic
{
    /// <summary>A monster as the Distraction Slime rules see it. Flat ground position, no game types.</summary>
    public struct DistractMonster
    {
        public string? Name;
        public bool Alive;
        public bool Outside;
        public (float x, float z) Pos;
    }

    /// <summary>Pure rules for the Distraction Slime. It never leads a monster toward a player.</summary>
    public static class DistractRoute
    {
        public const string DefaultDistracts = "MouthDog,ForestGiant";
        public const float DogHoldSeconds = 2.5f;
        public const float GiantHoldSeconds = 3f;
        public const float KnockBackMeters = 3.5f;
        /// <summary>After a release, the slime cannot be grabbed again for this long.</summary>
        public const float GraceSeconds = 3f;
        /// <summary>A hop goal is never this close to a player.</summary>
        public const float SafeMeters = 12f;
        /// <summary>How far out the hop goals are from the slime.</summary>
        public const float HopRing = 8f;

        public static float Dist((float x, float z) a, (float x, float z) b)
        {
            float dx = a.x - b.x, dz = a.z - b.z;
            return (float)Math.Sqrt(dx * dx + dz * dz);
        }

        /// <summary>Distance to the nearest player or the ship. Infinity when there are none.</summary>
        public static float CrewDistance((float x, float z) p, IReadOnlyList<(float x, float z)> players, (float x, float z)? ship)
        {
            float best = float.PositiveInfinity;
            foreach (var pl in players) best = Math.Min(best, Dist(p, pl));
            if (ship.HasValue) best = Math.Min(best, Dist(p, ship.Value));
            return best;
        }

        /// <summary>
        /// The listed, living, outdoor monster that is within noticeMeters of a player or the ship.
        /// With several, the one nearest the crew wins. Returns the index, or -1.
        /// </summary>
        public static int PickTarget(IReadOnlyList<DistractMonster> monsters, IReadOnlyList<(float x, float z)> players, (float x, float z)? ship, float noticeMeters, ISet<string> list)
        {
            int best = -1;
            float bestDist = float.PositiveInfinity;
            for (int i = 0; i < monsters.Count; i++)
            {
                var m = monsters[i];
                if (!m.Alive || !m.Outside || !SlimeCombat.CanAttack(m.Name, list)) continue;
                float d = CrewDistance(m.Pos, players, ship);
                if (d > noticeMeters || d >= bestDist) continue;
                best = i;
                bestDist = d;
            }
            return best;
        }

        /// <summary>Shortest distance from a point to the segment a-b.</summary>
        public static float SegmentDistance((float x, float z) p, (float x, float z) a, (float x, float z) b)
        {
            float dx = b.x - a.x, dz = b.z - a.z;
            float len2 = dx * dx + dz * dz;
            float t = len2 <= 1e-6f ? 0f : Math.Max(0f, Math.Min(1f, ((p.x - a.x) * dx + (p.z - a.z) * dz) / len2));
            return Dist(p, (a.x + t * dx, a.z + t * dz));
        }

        /// <summary>True when the spot is a safe place to hop to. It is never nearer a player, nor within safeMeters of one, nor nearer the ship, and the monster does not pass a player on its way.</summary>
        public static bool IsSafeHop((float x, float z) slime, (float x, float z)? monster, IReadOnlyList<(float x, float z)> players, (float x, float z)? ship, (float x, float z) spot, float safeMeters)
        {
            foreach (var pl in players)
            {
                float d = Dist(spot, pl);
                if (d < Dist(slime, pl)) return false;
                if (d < safeMeters) return false;
                if (monster.HasValue && SegmentDistance(pl, monster.Value, spot) < safeMeters) return false;
            }
            if (ship.HasValue && Dist(spot, ship.Value) < Dist(slime, ship.Value)) return false;
            return true;
        }

        /// <summary>
        /// The safe candidate that is farthest from the nearest player or the ship. Returns false when none is safe: the slime then holds still and keeps its siren on.
        /// </summary>
        public static bool PickAwayHop((float x, float z) slime, (float x, float z)? monster, IReadOnlyList<(float x, float z)> players, (float x, float z)? ship, IReadOnlyList<(float x, float z)> candidates, float safeMeters, out (float x, float z) spot)
        {
            spot = default;
            float best = float.NegativeInfinity;
            bool found = false;
            foreach (var c in candidates)
            {
                if (!IsSafeHop(slime, monster, players, ship, c, safeMeters)) continue;
                float score = CrewDistance(c, players, ship);
                if (score > best) { best = score; spot = c; found = true; }
            }
            return found;
        }

        /// <summary>
        /// True when the slime may draw the monster to itself: it is at least safeMeters from every player and the ship,
        /// and the monster's straight line to it passes no player within safeMeters. Otherwise the slime stays quiet,
        /// so a siren never pulls a monster toward the crew.
        /// </summary>
        public static bool CanLure((float x, float z) slime, (float x, float z)? monster, IReadOnlyList<(float x, float z)> players, (float x, float z)? ship, float safeMeters)
        {
            if (CrewDistance(slime, players, ship) < safeMeters) return false;
            if (monster.HasValue)
                foreach (var pl in players)
                    if (SegmentDistance(pl, monster.Value, slime) < safeMeters) return false;
            return true;
        }

        /// <summary>Seconds a too-big slime stays held by this monster.</summary>
        public static float HoldSeconds(string? monsterName)
            => string.Equals(monsterName, "ForestGiant", StringComparison.OrdinalIgnoreCase) ? GiantHoldSeconds : DogHoldSeconds;
    }
}
