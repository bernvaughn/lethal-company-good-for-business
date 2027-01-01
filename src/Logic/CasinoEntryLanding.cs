using System;
using System.Collections.Generic;

namespace GoodForBusiness.Logic
{
    public static class CasinoEntryLanding
    {
        public static IEnumerable<(float x, float z)> Candidates((float x, float z) center,
            (float x, float z) outward, float width, bool exiting)
        {
            float reach = Math.Min(2f, width / 2f + 1f);
            float sign = exiting ? 1f : -1f;
            foreach (float depth in new[] { 2.5f, 2f, 3f })
                foreach (int side in new[] { 0, -1, 1, -2, 2 })
                    if (Math.Abs(side) <= reach)
                        yield return (center.x + sign * depth * outward.x - side * outward.z,
                                      center.z + sign * depth * outward.z + side * outward.x);
        }

        public static bool Choose(IEnumerable<(float x, float z)> points, float? level, float radius,
            (float x, float z)? bag, IReadOnlyList<(float x, float z, float r)> others,
            Func<float, float, float?> floor, Func<float, float, float, bool> fits,
            out (float x, float y, float z) pick, out string line)
            => ChooseWithBags(points, level, radius, bag.HasValue ? new[] { bag.Value } : null, others, floor, fits, out pick, out line);

        public static bool ChooseWithBags(IEnumerable<(float x, float z)> points, float? level, float radius,
            IReadOnlyList<(float x, float z)>? bags, IReadOnlyList<(float x, float z, float r)> others,
            Func<float, float, float?> floor, Func<float, float, float, bool> fits,
            out (float x, float y, float z) pick, out string line)
        {
            int missing = 0, nearBag = 0, occupied = 0, blocked = 0;
            pick = default;
            foreach (var p in points)
            {
                if (!ClearOfBags(p, radius, bags)) { nearBag++; continue; }
                if (!CasinoChipSpot.ClearOfSlimes(p, others, radius + LaunchSpots.ApartExtra)) { occupied++; continue; }
                var y = floor(p.x, p.z);
                if (!y.HasValue || (level.HasValue && Math.Abs(y.Value - level.Value) > CasinoFloor.Tolerance)) { missing++; continue; }
                if (!fits(p.x, y.Value, p.z)) { blocked++; continue; }
                pick = (p.x, y.Value, p.z);
                line = Tally();
                return true;
            }
            line = Tally();
            return false;

            static bool ClearOfBags((float x, float z) p, float r, IReadOnlyList<(float x, float z)>? bags)
            {
                if (bags != null) foreach (var b in bags) if (!CasinoEntrance.ClearOfBag(p, r, b)) return false;
                return true;
            }

            string Tally() => $"{missing} no floor, {nearBag} near bag, {occupied} slime or claim, {blocked} no room";
        }
    }
}
