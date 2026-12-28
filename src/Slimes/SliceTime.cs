using GoodForBusiness.Logic;
using UnityEngine;

namespace GoodForBusiness.Slimes
{
    /// <summary>The per-frame time budget the walk map and the ground probe share, and the clock they run on.</summary>
    internal static class SliceTime
    {
        private static readonly FrameBudget Budget = new FrameBudget();

        public static double NowMs() => Time.realtimeSinceStartupAsDouble * 1000.0;

        /// <summary>Pumps a job with what is left of this frame's budget, and charges what it used.</summary>
        public static void Run(SliceRunner job)
        {
            int frame = Time.frameCount;
            double left = Budget.Remaining(frame, GoodForBusinessPlugin.ModConfig.WalkMapSliceMs.Value);
            double t = NowMs();
            job.Pump(NowMs, left);
            Budget.Spend(frame, NowMs() - t);
        }
    }
}
