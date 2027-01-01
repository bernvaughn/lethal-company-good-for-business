using System;
using GoodForBusiness.Logic;
using Xunit;

namespace GoodForBusiness.Tests
{
    /// <summary>Counted room tests of one hop search: the first pass, then the squeeze pass over only the candidates it can change.</summary>
    public class HopSearchCountTests
    {
        public enum Why { Pass, OtherSlime, PathBlocked }

        /// <summary>The two-pass search of SlimeHopper.TryFindTarget on the real HopLength.Pick. Returns the room tests run.</summary>
        public static int Search(Func<int, Why> why, bool squeezeAllowed, bool prune, out bool found)
        {
            var range = HopLength.Range(2f, 1f);
            int tests = 0, serial = 0;
            var assigned = new System.Collections.Generic.Dictionary<(float, float), Why>();
            var draw = prune ? new HopDraw() : null;
            bool Pass(bool squeeze)
            {
                serial = 0;
                return HopLength.Pick((0f, 0f), 0f, range, 1f, new Random(3), c =>
                {
                    tests++; // the room test
                    if (!assigned.TryGetValue(c, out var w)) assigned[c] = w = why(serial++);
                    if (w == Why.Pass) return true;
                    if (w == Why.PathBlocked && !squeeze) draw?.Again();
                    return false;
                }, out _, out _, draw);
            }
            found = Pass(false);
            if (!found && squeezeAllowed && (!prune || draw!.AgainCount > 0))
            {
                draw?.StartReplay();
                found = Pass(true);
            }
            return tests;
        }

        [Fact]
        public void AllRefusedByAnotherSlimeIsOneOfTheTwoPasses()
        {
            int tests = Search(_ => Why.OtherSlime, true, true, out bool found);
            Assert.False(found);
            int before = Search(_ => Why.OtherSlime, true, false, out _);
            Assert.Equal(48, before); // the old search: 24, then 24 again
            Assert.True(tests <= 24, "tests " + tests);
        }

        [Fact]
        public void AllRefusedByAPathBlockIsRetestedOnlyThroughThoseCandidates()
        {
            int tests = Search(_ => Why.PathBlocked, true, true, out bool found);
            Assert.False(found);
            Assert.Equal(48, tests); // every candidate was blocked by a path: all are tested again
            // Half blocked by a path, half by another slime: the second pass tests only the blocked half.
            int mixed = Search(i => i % 2 == 0 ? Why.PathBlocked : Why.OtherSlime, true, true, out _);
            Assert.True(mixed < 48, "tests " + mixed);
            Assert.Equal(36, mixed);
        }

        [Fact]
        public void TheFirstCandidateThatPassesStopsTheSearch()
        {
            int tests = Search(_ => Why.Pass, true, true, out bool found);
            Assert.True(found);
            Assert.Equal(1, tests);
        }

        [Fact]
        public void TheSecondPassKeepsTheOrderOfTheFirst()
        {
            // Candidate 2 of tier 0 passes only in the squeeze pass: it is found, and the pruned search finds the same spot.
            var range = HopLength.Range(2f, 1f);
            var draw = new HopDraw();
            int serial = 0;
            HopLength.Pick((0f, 0f), 0f, range, 1f, new Random(3), c => { if (serial++ == 2) draw.Again(); return false; }, out _, out _, draw);
            draw.StartReplay();
            var seen = new System.Collections.Generic.List<(float, float)>();
            HopLength.Pick((0f, 0f), 0f, range, 1f, new Random(3), c => { seen.Add(c); return true; }, out var spot, out _, draw);
            Assert.Single(seen);
            Assert.Equal(seen[0], spot);
            HopLength.Pick((0f, 0f), 0f, range, 1f, new Random(3), c => false, out var plain, out _, null);
            Assert.Equal(default, plain);
        }
    }
}
