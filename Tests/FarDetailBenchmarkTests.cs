using GoodForBusiness.Logic;
using Xunit;
using Xunit.Abstractions;

namespace GoodForBusiness.Tests
{
    /// <summary>
    /// Counted work of 48 idle slimes for 60 s at 60 fps, 36 of them far from every player. Before: every interval runs and every hop draws an arc,
    /// squash and face. After: the real FarRules skip two intervals in three for a far idle slime, and the real DetailRules draw a far hop plain.
    /// Counts and frame numbers only, never time.
    /// </summary>
    public class FarDetailBenchmarkTests
    {
        private readonly ITestOutputHelper _out;
        public FarDetailBenchmarkTests(ITestOutputHelper output) { _out = output; }

        private const float Dt = 1f / 60f, Interval = 0.2f;

        private sealed class Result { public long Intervals, ArcEvals, SquashFaceUpdates; }

        private static Result Run(bool lowered)
        {
            var r = new Result();
            var weight = new float[48];
            var low = new bool[48];
            var skipped = new int[48];
            var timer = new float[48];
            for (int i = 0; i < 48; i++) { weight[i] = 1f; timer[i] = Interval * (i / 48f); }
            for (int f = 0; f < 3600; f++)
            {
                float now = f * Dt, prev = now - Dt;
                for (int i = 0; i < 48; i++)
                {
                    bool far = i >= 12; // 36 far
                    timer[i] += Dt;
                    if (timer[i] >= Interval)
                    {
                        timer[i] = 0f;
                        if (lowered && FarRules.SkipInterval(far, true, false, float.PositiveInfinity, 10f, skipped[i])) skipped[i]++;
                        else { skipped[i] = 0; r.Intervals++; }
                    }
                    if (lowered && DetailRules.Due((ulong)(100 + i), prev, now)) low[i] = DetailRules.WantLow(low[i], far ? 90f : 10f, false, false);
                    if (lowered) weight[i] = DetailRules.Weight(weight[i], low[i], Dt);
                    bool hopping = ((f + i * 7) % 60) < 30; // each slime hops half the time
                    if (hopping && weight[i] > 0f) r.ArcEvals++;
                    if (weight[i] > 0f) r.SquashFaceUpdates++;
                }
            }
            return r;
        }

        [Fact]
        public void FarSlimesThinkAndDrawLess()
        {
            var before = Run(false);
            var after = Run(true);
            _out.WriteLine($"before: AI intervals {before.Intervals}, arc height evaluations {before.ArcEvals}, squash and face updates {before.SquashFaceUpdates}");
            _out.WriteLine($"after:  AI intervals {after.Intervals}, arc height evaluations {after.ArcEvals}, squash and face updates {after.SquashFaceUpdates}");
            Assert.True(after.Intervals < before.Intervals);
            Assert.True(after.ArcEvals < before.ArcEvals);
            Assert.True(after.SquashFaceUpdates < before.SquashFaceUpdates);
        }

        [Fact]
        public void WorstJobStartDelayOfAFarIdleSlime()
        {
            // A job signal changes at every frame offset inside one interval. The next due interval runs: delay at most one interval plus one frame.
            int worstFrames = 0;
            for (int offset = 0; offset < (int)(Interval / Dt) + 1; offset++)
            {
                int skipped = 0, frames = 0;
                float timer = Interval - offset * Dt;
                if (timer < 0f) timer = 0f;
                float t = Interval - timer;
                while (true)
                {
                    t += Dt; frames++;
                    if (t >= Interval)
                    {
                        t = 0f;
                        if (FarRules.SkipInterval(true, true, true, float.PositiveInfinity, 10f, skipped)) { skipped++; continue; }
                        break;
                    }
                }
                if (frames > worstFrames) worstFrames = frames;
            }
            int limit = (int)System.Math.Ceiling(Interval / Dt) + 1;
            _out.WriteLine($"worst job start delay, signal change: {worstFrames} frames (limit {limit}, one interval plus one frame)");
            Assert.True(worstFrames <= limit);
            // A job that no signal shows waits at most ThinkEvery intervals.
            _out.WriteLine($"worst job start delay, no signal: {FarRules.WorstDelayIntervals} intervals ({FarRules.WorstDelayIntervals * Interval:0.0} s at a 0.2 s interval)");
        }

        [Fact]
        public void APlayerAt54MetersGivesFullDetailWithinOneCheckAndTheBlend()
        {
            float w = 0f;
            bool low = true;
            int frames = 0;
            float prev = 0f;
            while (w < 1f && frames < 600)
            {
                frames++;
                float now = frames * Dt;
                if (DetailRules.Due(77UL, prev, now)) low = DetailRules.WantLow(low, 54f, false, false);
                w = DetailRules.Weight(w, low, Dt);
                prev = now;
            }
            int limit = (int)System.Math.Ceiling(DetailRules.WorstSecondsToSwitch / Dt) + 1;
            _out.WriteLine($"full detail after {frames} frames (limit {limit})");
            Assert.True(frames <= limit);
        }
    }
}
