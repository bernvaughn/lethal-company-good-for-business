using System;

namespace GoodForBusiness.Logic
{
    public enum PlanAction { Continue, Replan, Launch }

    public readonly struct PlanStep
    {
        public readonly PlanAction Action;
        public readonly string Reason;
        public PlanStep(PlanAction action, string reason) { Action = action; Reason = reason; }
    }

    /// <summary>
    /// The landing plan runs over several frames. After each slice this says what comes next: search on, search again after a short
    /// wait (the ground may have loaded), or launch the slimes that have a spot.
    /// </summary>
    public static class LandingPlanSlices
    {
        public const int MaxSlices = 16;
        public const int MaxReplans = 2;
        public const float ReplanDelay = 1f;
        /// <summary>Most milliseconds one slice may search before it hands the frame back.</summary>
        public const double SliceMs = 12.0;

        public static PlanStep Next(RingSpots.SearchEnd end, int left, int slicesDone, int replansDone, float secondsLeft, float reserve)
        {
            if (end == RingSpots.SearchEnd.AllPlaced || left <= 0) return new PlanStep(PlanAction.Launch, "all placed");
            if (end == RingSpots.SearchEnd.Budget)
            {
                if (slicesDone >= MaxSlices) return new PlanStep(PlanAction.Launch, "slice cap");
                if (secondsLeft <= reserve) return new PlanStep(PlanAction.Launch, "launch time");
                return new PlanStep(PlanAction.Continue, "budget");
            }
            if (replansDone >= MaxReplans) return new PlanStep(PlanAction.Launch, "limit");
            if (secondsLeft <= reserve + ReplanDelay) return new PlanStep(PlanAction.Launch, "launch time");
            return new PlanStep(PlanAction.Replan, "limit");
        }
    }
}
