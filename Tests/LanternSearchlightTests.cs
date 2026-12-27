using System.Collections.Generic;
using GoodForBusiness.Logic;
using Xunit;

namespace GoodForBusiness.Tests
{
    public class LanternSearchlightTests
    {
        private static readonly ISet<string> None = SlimeCombat.ParseNames("");
        private static readonly ISet<string> Harmless = SlimeCombat.ParseNames(SlimeCombat.DefaultHarmless);

        private static SearchCandidate C(string name, float m, ulong id = 1, bool outside = true, bool dead = false)
            => new SearchCandidate { Name = name, ShipMeters = m, Outside = outside, Dead = dead, Id = id };

        private static int Pick(List<SearchCandidate> l, ISet<string>? ignored = null, ISet<string>? extra = null)
            => LanternSearchlightRules.Pick(l, l.Count, 60f, ignored ?? None, Harmless, extra ?? None);

        [Fact]
        public void Nearest_Wins() => Assert.Equal(1, Pick(new List<SearchCandidate> { C("Hoarding bug", 40), C("Nutcracker", 20, 2) }));

        [Fact]
        public void OutOfReach_Skipped() => Assert.Equal(-1, Pick(new List<SearchCandidate> { C("Nutcracker", 61) }));

        [Fact]
        public void Dead_And_Inside_Skipped()
            => Assert.Equal(2, Pick(new List<SearchCandidate> { C("A", 5, 1, dead: true), C("B", 6, 2, outside: false), C("C", 30, 3) }));

        [Fact]
        public void Empty_IsMinusOne() => Assert.Equal(-1, Pick(new List<SearchCandidate>()));

        [Fact]
        public void IgnoreList_Skipped() => Assert.Equal(1, Pick(new List<SearchCandidate> { C("Nutcracker", 5), C("Hoarding bug", 30, 2) }, SlimeCombat.ParseNames(" nutcracker ")));

        [Fact]
        public void Harmless_Skipped()
            => Assert.Equal(2, Pick(new List<SearchCandidate> { C("Manticoil", 5), C("Docile Locust Bees", 6, 2), C("Thumper", 50, 3) }));

        [Fact]
        public void SearchlightIgnore_Skipped() => Assert.Equal(-1, Pick(new List<SearchCandidate> { C("Thumper", 5) }, null, SlimeCombat.ParseNames("Thumper, Other")));

        [Fact]
        public void Tie_GoesToLowerId() => Assert.Equal(1, Pick(new List<SearchCandidate> { C("A", 10, 9), C("B", 10, 4) }));

        [Fact]
        public void Reach_ByStage()
        {
            Assert.Equal(60f, LanternSearchlightRules.Reach(60f, 2, 2));
            Assert.Equal(90f, LanternSearchlightRules.Reach(60f, 3, 2));
            Assert.Equal(60f, LanternSearchlightRules.Reach(60f, 1, 2));
            Assert.Equal(60f, LanternSearchlightRules.Reach(60f, 3, -1));
        }

        [Fact]
        public void Leader_HighestStageThenLowestId()
        {
            var l = new List<(int, ulong)> { (2, 7), (3, 9), (3, 5) };
            Assert.Equal(2, LanternSearchlightRules.Leader(l, l.Count));
            Assert.Equal(-1, LanternSearchlightRules.Leader(new List<(int, ulong)>(), 0));
        }

        [Fact]
        public void Logs_AreExact()
        {
            Assert.Equal("Lantern searchlight: locks on Thumper at 42 m from the ship", LanternSearchlightRules.LockLog("Thumper", 42.2f));
            Assert.Equal("Lantern searchlight: nothing in reach", LanternSearchlightRules.NothingLog);
            Assert.Equal("Lantern door glow: 3 doors", LanternSearchlightRules.DoorLog(3));
        }
    }
}
