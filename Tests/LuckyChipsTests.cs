using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using GoodForBusiness.Logic;
using Xunit;

namespace GoodForBusiness.Tests
{
    public class LuckyChipsTests
    {
        [Theory]
        [InlineData(0)] [InlineData(1)] [InlineData(36)] [InlineData(10000)]
        public void SplitStaysInRangeAndAddsUp(int value)
        {
            for (int i = 0; i <= 1000; i++)
            {
                var (chips, kept) = LuckyChips.Split(value, i / 1000.0);
                Assert.InRange(chips, 0, value);
                Assert.Equal(value, chips + kept);
            }
        }

        [Fact]
        public void SplitZeroAndFull()
        {
            Assert.Equal((0, 36), LuckyChips.Split(36, 0.0));
            Assert.Equal((36, 0), LuckyChips.Split(36, 1.0));
            Assert.Equal((36, 0), LuckyChips.Split(36, 0.9999));
            Assert.Equal((20, 16), LuckyChips.Split(36, 20.5 / 37));
        }

        [Fact]
        public void BadRollsGiveNoChips()
        {
            Assert.Equal((0, 36), LuckyChips.Split(36, double.NaN));
            Assert.Equal((0, 36), LuckyChips.Split(36, -0.5));
            Assert.Equal((36, 0), LuckyChips.Split(36, 7.0));
        }

        [Fact]
        public void EachOutcomeIsEquallyLikely()
        {
            const int value = 9;
            var counts = new int[value + 1];
            for (int i = 0; i < 1000; i++) counts[LuckyChips.Split(value, (i + 0.5) / 1000.0).Chips]++;
            Assert.All(counts, c => Assert.Equal(100, c));
        }

        [Fact]
        public void PaysNeedsSettingAndChipItem()
        {
            Assert.True(LuckyChips.Pays(true, true, 36));
            Assert.False(LuckyChips.Pays(false, true, 36));
            Assert.False(LuckyChips.Pays(true, false, 36));
        }

        [Fact]
        public void CandidatesStayWithinTwoMetersSlimeSideFirst()
        {
            var list = LuckyChips.SpotCandidates((10f, 10f), (14f, 10f));
            Assert.Equal(24, list.Count);
            Assert.All(list, c => Assert.True(Math.Sqrt((c.x - 10f) * (c.x - 10f) + (c.z - 10f) * (c.z - 10f)) <= 2f + 1e-3));
            Assert.Equal(11f, list[0].x, 3);
            Assert.Equal(10f, list[0].z, 3);
        }

        private static LuckyChips.RecentBag Bag(ulong id, ulong slime, float t, float x) => new LuckyChips.RecentBag(id, slime, t, x, 0f);

        [Fact]
        public void MergePicksRecentNearBagOfThisSlime()
        {
            var list = new List<LuckyChips.RecentBag> { Bag(1, 7, 0f, 0f), Bag(2, 7, 5f, 1f) };
            Assert.Equal(1, LuckyChips.PickMerge(list, 7, 6f, (0f, 0f), _ => true));
        }

        [Fact]
        public void MergeRefusesOtherSlimeOldFarAndAirborneBags()
        {
            Assert.Equal(-1, LuckyChips.PickMerge(new[] { Bag(1, 8, 0f, 0f) }, 7, 1f, (0f, 0f), _ => true));
            Assert.Equal(-1, LuckyChips.PickMerge(new[] { Bag(1, 7, 0f, 0f) }, 7, 10f, (0f, 0f), _ => true));
            Assert.Equal(-1, LuckyChips.PickMerge(new[] { Bag(1, 7, 0f, 3f) }, 7, 1f, (0f, 0f), _ => true));
            Assert.Equal(-1, LuckyChips.PickMerge(new[] { Bag(1, 7, 0f, 0f) }, 7, 1f, (0f, 0f), _ => false));
            Assert.Equal(0, LuckyChips.PickMerge(new[] { Bag(1, 7, 0f, 2.9f) }, 7, 9.9f, (0f, 0f), _ => true));
        }

        [Fact]
        public void PruneDropsOldBags()
        {
            var list = new List<LuckyChips.RecentBag> { Bag(1, 7, 0f, 0f), Bag(2, 7, 8f, 0f) };
            LuckyChips.Prune(list, 10f);
            Assert.Single(list);
        }

        [Fact]
        public void LogLineIsInvariantUnderGermanCulture()
        {
            var old = CultureInfo.CurrentCulture;
            try
            {
                CultureInfo.CurrentCulture = CultureInfo.GetCultureInfo("de-DE");
                Assert.Equal("Casino Slime lucky feed Burstberry: value 36, split 20 chips / 16 kept, chips bag 20 at (1.2, -2.7, 3.4), fed 316 / 100.",
                    LuckyChips.LogLine("Burstberry", 36, 20, 16, 20, (1.2f, -2.7f, 3.4f), false, 316, 100));
                Assert.Contains("added to bag (now 45)", LuckyChips.LogLine("x", 36, 20, 16, 45, null, true, 1, 2));
                Assert.Contains("no chips", LuckyChips.LogLine("x", 5, 0, 5, 0, null, false, 1, 2));
            }
            finally { CultureInfo.CurrentCulture = old; }
        }
    }
}
