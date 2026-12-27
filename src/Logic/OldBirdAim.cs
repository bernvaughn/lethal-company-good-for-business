using System;
using System.Collections.Generic;
using GoodForBusiness.Core;

namespace GoodForBusiness.Logic
{
    /// <summary>Pure rule for which slime an Old Bird targets. A player in sight always wins. No game types.</summary>
    public static class OldBirdAim
    {
        public const string EnemyName = "RadMech";
        public const float SightMeters = 60f;
        public const float HalfAngle = 80f;

        /// <summary>Index of the nearest slime that is seen, eligible, in range and in the view cone. -1 for none, or when a player is visible.</summary>
        public static int Pick(bool playerVisible, IReadOnlyList<(float dist, float angle, bool seen, bool eligible)> slimes)
        {
            if (playerVisible) return -1;
            int best = -1;
            float bestDist = float.MaxValue;
            for (int i = 0; i < slimes.Count; i++)
            {
                var s = slimes[i];
                if (!s.seen || !s.eligible) continue;
                if (s.dist > SightMeters || Math.Abs(s.angle) > HalfAngle) continue;
                if (s.dist < bestDist) { bestDist = s.dist; best = i; }
            }
            return best;
        }

        /// <summary>True when the Old Bird may target this slime. Both ignore lists apply.</summary>
        public static bool Eligible(string? enemyName, SlimeType kind, bool tooBig, ISet<string> ignored, ISet<string> ignoredTooBig)
            => SlimeCombat.Attacks(enemyName, kind, tooBig, ignored, ignoredTooBig);
    }
}
