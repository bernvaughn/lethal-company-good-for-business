using System.Collections.Generic;
using System.Globalization;

namespace GoodForBusiness.Logic
{
    /// <summary>After a run that carried nothing, the Porter waits before it starts another run for the same items.</summary>
    public static class RunBackoff
    {
        public const float FirstSeconds = 20f;
        public const float MaxSeconds = 180f;

        /// <summary>20, 40, 80, 160, then 180 s for the 1st, 2nd, 3rd... empty run in a row.</summary>
        public static float Seconds(int streak)
        {
            if (streak <= 0) return 0f;
            float s = FirstSeconds;
            for (int i = 1; i < streak && s < MaxSeconds; i++) s *= 2f;
            return s > MaxSeconds ? MaxSeconds : s;
        }

        /// <summary>True while the wait runs and no item in the pile is new. A new item lifts the wait.</summary>
        public static bool Blocks(float now, float until, IEnumerable<int> pileKeys, ICollection<int> backedOffKeys)
        {
            if (now >= until) return false;
            bool any = false;
            foreach (var k in pileKeys)
            {
                any = true;
                if (!backedOffKeys.Contains(k)) return false;
            }
            return any;
        }

        public static string BackoffLine(float seconds, int streak, int items)
            => "waits " + seconds.ToString("0", CultureInfo.InvariantCulture) + " s before the next run for the same " + items + " item(s) (empty run " + streak + " in a row).";

        public static string BlockedReason(float left, int streak)
            => "backs off " + left.ToString("0", CultureInfo.InvariantCulture) + " s after " + streak + " empty run(s)";
    }
}
