using System;
using System.Collections.Generic;
using GoodForBusiness.Logic;
using Xunit;
using Xunit.Abstractions;

namespace GoodForBusiness.Tests
{
    /// <summary>
    /// Counted work of 48 slimes that look for a deck spot in a ship with fewer free spots than slimes. The costly test (a walk map
    /// path test in game) is counted, not timed. Also prints the expected landed and orbit cost from the counted work and modelled costs.
    /// </summary>
    public class DeckSpotBenchmarkTests
    {
        private readonly ITestOutputHelper _out;
        public DeckSpotBenchmarkTests(ITestOutputHelper output) { _out = output; }

        [Fact]
        public void FullShipCostsAtMostTheBudgetAndThenNothing()
        {
            const int slimes = 48, spots = 30;
            var p = new IdleSpotPool();
            p.Reset(1, 1);
            for (int i = 0; i < spots; i++) p.Add((i % 6) * 3f, 0f, (i / 6) * 3f, 0, 2.5f);
            p.MarkReady();
            var rng = new Random(5);
            var budget = new SpotTryBudget();
            var fullAt = new int[slimes];
            for (int i = 0; i < slimes; i++) fullAt[i] = -1;
            int maxPerFrame = 0, acceptsAfterFull = 0, frame = 0, taken = 0;
            bool shipFull = false;
            for (; frame < 600; frame++)
            {
                int frameStart = p.AcceptCalls;
                for (int i = 0; i < slimes; i++)
                {
                    if (fullAt[i] == p.ClaimVersion) continue; // one compare per pick
                    int grant = budget.Grant(frame);
                    if (grant <= 0) continue;
                    int b = p.AcceptCalls;
                    var r = p.Take((ulong)(i + 1), (0f, 0f), 0, 1f, 0f, 1000f, rng, grant, out _, _ => true);
                    budget.Spend(p.AcceptCalls - b);
                    if (r == TakeResult.Taken) taken++;
                    if (r == TakeResult.Full) fullAt[i] = p.ClaimVersion;
                }
                int used = p.AcceptCalls - frameStart;
                maxPerFrame = Math.Max(maxPerFrame, used);
                if (shipFull) acceptsAfterFull += used;
                if (!shipFull && taken >= 1 && p.ClaimVersion > 0 && CountClaims(p, slimes) >= 1 && NoFree(p, slimes, rng)) shipFull = true;
            }
            Assert.True(maxPerFrame <= SpotTryBudget.PerFrame, "accept calls in one frame: " + maxPerFrame);
            Assert.Equal(0, acceptsAfterFull);
            _out.WriteLine($"48 slimes, {spots} spots: {taken} spots taken, most costly tests in one frame {maxPerFrame} (budget {SpotTryBudget.PerFrame}), after the ship was full {acceptsAfterFull}.");
        }

        private static int CountClaims(IdleSpotPool p, int slimes)
        {
            int c = 0;
            for (int i = 1; i <= slimes; i++) c += p.ClaimedBy((ulong)i);
            return c;
        }

        // The ship is full when a fresh id gets Full (the probe claims nothing on Full; on Taken it holds a spot, which is released).
        private static bool NoFree(IdleSpotPool p, int slimes, Random rng)
        {
            var r = p.Take(9999UL, (0f, 0f), 0, 1f, 0f, 1000f, rng, 0, out _);
            p.Release(9999UL);
            return r == TakeResult.Full;
        }

        [Fact]
        public void ExpectedCostFor48SlimesFromCountedWork()
        {
            // Modelled costs (ms), from the play test of build f3b7d97: a walk map test 0.02 ms, a pool scan of one spot 0.0005 ms,
            // and the frame steps that the change does not touch (goo update without deck spot and floor search).
            const double acceptMs = 0.02, scanMs = 0.0005, otherSteps = 3.0;
            int worstAccepts = SpotTryBudget.PerFrame;
            double orbitWorst = otherSteps + worstAccepts * acceptMs + 48 * 64 * scanMs;
            double orbitSteady = otherSteps; // a full ship: one compare per pick, no costly test
            _out.WriteLine($"Expected orbit with 48 slimes: steady about {orbitSteady:0.0} ms, worst frame about {orbitWorst:0.0} ms (deck spot at most {worstAccepts} costly tests per frame).");
            Assert.True(worstAccepts <= 8);
        }
    }
}
