using System;
using System.Collections.Generic;

namespace GoodForBusiness.Logic
{
    public static class HelperJump
    {
        public static bool InReach(float route, float straight, float range, float jumpReach)
            => route <= range || jumpReach > 0f && straight <= jumpReach;

        public static string Reason(string job, string target) => job + " " + target;

        public static List<(float x, float z)> BesideRing((float x, float z) target, (float x, float z) slime, float radius)
        {
            var spots = LaunchSpots.RingPoints(target, radius + 1f, radius + 1.75f, Angles, 2);
            spots.Sort((a, b) => DistractRoute.Dist(a, slime).CompareTo(DistractRoute.Dist(b, slime)));
            return spots;
        }

        public const float RescueWideMeters = 15f;
        private const int Angles = 8;
        public const int BesideCount = 2 * Angles;

        // RingPoints emits the inner rings first. Only rescues keep searching past the two beside rings.
        public static List<(float x, float z)> RescueRing((float x, float z) target, float radius)
        {
            var spots = LaunchSpots.RingPoints(target, radius + 1f, radius + 1.75f, Angles, 2);
            spots.AddRange(LaunchSpots.RingPoints(target, radius + 2.5f, RescueWideMeters, Angles, 6));
            return spots;
        }

        public static float DistractMeters(float reach, float radius)
            => Math.Max(DistractRoute.SafeMeters, reach + radius + 4f);

        public static List<(float x, float z)> DistractRing((float x, float z) monster, (float x, float z)? chased,
            IReadOnlyList<(float x, float z)> players, (float x, float z) ship, float meters, float notice)
        {
            var spots = LaunchSpots.RingPoints(monster, meters, Math.Min(meters + 4f, notice), 16, 2);
            spots.RemoveAll(p => !DistractOk(p, monster, chased, players, ship, meters, notice));
            spots.Sort((a, b) => DistractRoute.CrewDistance(b, players, ship).CompareTo(DistractRoute.CrewDistance(a, players, ship)));
            return spots;
        }

        public static bool DistractOk((float x, float z) spot, (float x, float z) monster, (float x, float z)? chased,
            IReadOnlyList<(float x, float z)> players, (float x, float z) ship, float meters, float notice)
        {
            if (chased.HasValue)
            {
                var p = chased.Value;
                if ((spot.x - monster.x) * (p.x - monster.x) + (spot.z - monster.z) * (p.z - monster.z) > 0f) return false;
            }
            // Redirect permits a player close to the monster when the monster is already between them and the slime.
            return DistractRoute.Dist(spot, monster) >= meters - 0.01f
                && DistractRoute.CanRedirect(spot, monster, players, ship, notice, DistractRoute.SafeMeters);
        }
    }
}
