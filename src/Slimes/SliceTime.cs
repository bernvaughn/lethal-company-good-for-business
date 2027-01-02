using GoodForBusiness.Logic;
using UnityEngine;

namespace GoodForBusiness.Slimes
{
    /// <summary>
    /// The one per-frame time budget for all sliced work (walk map, ground probe, landing plan, roof retry, face upload),
    /// and the clock they run on. <c>WalkMapSliceMs</c> is the total per frame, shared by every claimant.
    /// </summary>
    internal static class SliceTime
    {
        public const string WalkMap = "walk map", Probe = "probe", LandingPlan = "landing plan", RoofRetry = "roof retry", FaceUpload = "face upload", Structures = "structures", StackKeep = "stack keep";

        private static readonly FrameBudget Budget = new FrameBudget();

        public static double NowMs() => Time.realtimeSinceStartupAsDouble * 1000.0;

        /// <summary>The ms this claimant may use now, out of the shared per-frame total.</summary>
        public static double Grant(string claimant) => Budget.Grant(Time.frameCount, claimant, GoodForBusinessPlugin.ModConfig.WalkMapSliceMs.Value);

        /// <summary>Records what a claimant used.</summary>
        public static void Spend(string claimant, double ms) => Budget.Spend(Time.frameCount, claimant, ms);

        /// <summary>Pumps a job with the claimant's share of this frame's budget, and charges what it used.</summary>
        public static void Run(SliceRunner job, string claimant)
        {
            double left = Grant(claimant);
            double t = NowMs();
            job.Pump(NowMs, left);
            Spend(claimant, NowMs() - t);
            FrameWatch.NoteStep(claimant + " > " + job.LastPumpStep, job.LastPumpStepMs);
        }
    }
}
