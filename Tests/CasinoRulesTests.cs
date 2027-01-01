using System.Linq;
using GoodForBusiness.Core;
using GoodForBusiness.Logic;
using Xunit;

namespace GoodForBusiness.Tests
{
    public class CasinoRulesTests
    {
        [Fact]
        public void DefaultFeedRangesPerStage()
        {
            var r = CasinoRules.ParseRanges(CasinoRules.DefaultFeedRanges, CasinoRules.DefaultFeedRanges);
            Assert.Equal((10, 40), CasinoRules.RangeFor(r, 0));
            Assert.Equal((20, 60), CasinoRules.RangeFor(r, 1));
            Assert.Equal((30, 80), CasinoRules.RangeFor(r, 2));
            Assert.Equal((40, 100), CasinoRules.RangeFor(r, 3));
            Assert.Equal((40, 100), CasinoRules.RangeFor(r, 7));
        }

        [Fact]
        public void DefaultChipRangesPerStage()
        {
            var r = CasinoRules.ParseRanges(CasinoRules.DefaultChipRanges, CasinoRules.DefaultChipRanges);
            Assert.Equal((0, 0), CasinoRules.RangeFor(r, 0));
            Assert.Equal((0, 0), CasinoRules.RangeFor(r, 1));
            Assert.Equal((50, 150), CasinoRules.RangeFor(r, 2));
            Assert.Equal((100, 300), CasinoRules.RangeFor(r, 3));
        }

        [Theory]
        [InlineData(null)]
        [InlineData("")]
        [InlineData("garbage")]
        [InlineData("a-b,c-d")]
        public void BadTextUsesDefaults(string? text)
        {
            var r = CasinoRules.ParseRanges(text, CasinoRules.DefaultFeedRanges);
            Assert.Equal(new[] { (10, 40), (20, 60), (30, 80), (40, 100) }, r);
        }

        [Fact]
        public void OneBadEntryUsesThatStagesDefault()
        {
            var r = CasinoRules.ParseRanges("5-6,oops,7-8,9-10", CasinoRules.DefaultFeedRanges);
            Assert.Equal(new[] { (5, 6), (20, 60), (7, 8), (9, 10) }, r);
        }

        [Fact]
        public void ReversedPairSwapsAndValuesClamp()
        {
            var r = CasinoRules.ParseRanges("40-10,0-99999,5,-3-4", CasinoRules.DefaultFeedRanges);
            Assert.Equal((10, 40), r[0]);
            Assert.Equal((0, CasinoRules.ValueCap), r[1]);
            Assert.Equal((5, 5), r[2]);
            Assert.Equal((40, 100), r[3]); // "-3-4" is not a pair
        }

        [Fact]
        public void ShortListUsesDefaultsForMissingStages()
        {
            var r = CasinoRules.ParseRanges("1-2,3-4", CasinoRules.DefaultFeedRanges);
            Assert.Equal(new[] { (1, 2), (3, 4), (30, 80), (40, 100) }, r);
        }

        [Fact]
        public void LongListKeepsExtraStages()
        {
            var r = CasinoRules.ParseRanges("1-2,3-4,5-6,7-8,9-10", CasinoRules.DefaultFeedRanges);
            Assert.Equal(5, r.Length);
            Assert.Equal((9, 10), CasinoRules.RangeFor(r, 4));
            Assert.Equal((9, 10), CasinoRules.RangeFor(r, 9));
        }

        [Fact]
        public void RollCoversTheRange()
        {
            Assert.Equal(10, CasinoRules.Roll((10, 40), 0));
            Assert.Equal(40, CasinoRules.Roll((10, 40), 1));
            Assert.Equal(25, CasinoRules.Roll((10, 40), 0.5));
            Assert.Equal(10, CasinoRules.Roll((10, 40), -1));
            Assert.Equal(40, CasinoRules.Roll((10, 40), 7));
            Assert.Equal(0, CasinoRules.Roll((0, 0), 0.7));
            Assert.Equal(10, CasinoRules.Roll((10, 40), double.NaN));
        }

        [Fact]
        public void LuckyNeedsAGrownCasinoSlimeAndAWorthlessItem()
        {
            Assert.True(CasinoRules.IsLucky(SlimeType.Casino, true, true, 0, false));
            Assert.True(CasinoRules.IsLucky(SlimeType.Casino, true, true, 0, true));
            Assert.True(CasinoRules.IsLucky(SlimeType.Casino, true, false, 0, true));
            Assert.False(CasinoRules.IsLucky(SlimeType.Casino, true, true, 12, false));
            Assert.False(CasinoRules.IsLucky(SlimeType.Casino, true, false, 0, false)); // a store tool
            Assert.False(CasinoRules.IsLucky(SlimeType.Casino, false, true, 0, false));  // a baby
            Assert.False(CasinoRules.IsLucky(SlimeType.Medic, true, true, 0, false));
        }

        [Fact]
        public void KeyEntryIsDroppedOnlyForACasinoSlimeThatEatsKeys()
        {
            var list = FoodRules.ParseNames(FoodRules.DefaultNeverEatNames);
            Assert.Contains("key", list);
            Assert.DoesNotContain("key", CasinoRules.NeverEatEntries(list, true, true));
            Assert.Contains("key", CasinoRules.NeverEatEntries(list, true, false));
            Assert.Contains("key", CasinoRules.NeverEatEntries(list, false, true));
            Assert.Contains("key", CasinoRules.NeverEatEntries(list, false, false));
            // The other entries stay.
            Assert.Equal(list.Length - 1, CasinoRules.NeverEatEntries(list, true, true).Length);
        }

        [Fact]
        public void KeyIsRefusedByOtherKindsButEatenByACasinoSlime()
        {
            var list = FoodRules.ParseNames(FoodRules.DefaultNeverEatNames);
            Assert.True(FoodRules.NameMatches(CasinoRules.NeverEatEntries(list, false, true), "Key"));
            Assert.False(FoodRules.NameMatches(CasinoRules.NeverEatEntries(list, true, true), "Key"));
            Assert.True(FoodRules.NameMatches(CasinoRules.NeverEatEntries(list, true, true), "Apparatus"));
            Assert.True(FoodRules.NameMatches(CasinoRules.NeverEatEntries(list, true, false), "Key"));
        }

        [Fact]
        public void LuckyTipAndFeedVerdict()
        {
            Assert.Equal("I'm feeling lucky! (feed): Hold [E]", FeedRules.TipFor(FeedVerdict.Ok, 0, false, 1, false, false, true));
            Assert.Equal("Eat worthless item: Hold [E]", FeedRules.TipFor(FeedVerdict.Ok, 0, false, 1));
            Assert.Equal("Slime won't eat this", FeedRules.TipFor(FeedVerdict.NeverEat, 0, false, 1, false, false, true));
        }

        [Theory]
        [InlineData(SlimeType.Casino, true, false, false, true, 0, "I'm feeling lucky! (feed): Hold [E]")]
        [InlineData(SlimeType.Casino, true, true, false, true, 0, "I'm feeling lucky! (feed): Hold [E]")]
        [InlineData(SlimeType.Casino, true, false, true, false, 0, "I'm feeling lucky! (feed): Hold [E]")]
        [InlineData(SlimeType.Casino, true, true, true, false, 0, "I'm feeling lucky! (feed): Hold [E]")]
        [InlineData(SlimeType.Casino, true, false, false, false, 0, "Slime won't eat this")]
        [InlineData(SlimeType.Casino, true, true, false, false, 0, "Fully grown")]
        [InlineData(SlimeType.Casino, true, true, true, false, 25, "Fully grown")]
        [InlineData(SlimeType.Casino, false, false, true, false, 0, "Eat worthless item: Hold [E]")]
        [InlineData(SlimeType.Medic, true, false, true, false, 0, "Eat worthless item: Hold [E]")]
        [InlineData(SlimeType.Medic, true, true, true, false, 0, "Fully grown")]
        public void HeldItemTip(SlimeType kind, bool grown, bool full, bool scrap, bool key, int value, string expected)
        {
            bool lucky = CasinoRules.IsLucky(kind, grown, scrap, value, key);
            var verdict = FeedRules.Check(full, false, false, null, false,
                storeTool: FeedRules.IsStoreTool(scrap, key), lucky: lucky);
            bool hold = FeedRules.NeedsHold(true, verdict, value);
            string tip = FeedRules.TipFor(verdict, value, false, 1, lucky: lucky);
            Assert.Equal(expected, FeedRules.WithHold(tip, hold));
            if (expected == CasinoRules.LuckyTip) Assert.True(hold);
        }

        [Fact]
        public void FullCasinoStillRespectsKeyRefusal()
        {
            var verdict = FeedRules.Check(true, false, false, "Key", false, neverEat: true, lucky: true);
            Assert.Equal(FeedVerdict.NeverEat, verdict);
            Assert.Equal("Slime won't eat this", FeedRules.TipFor(verdict, 0, false, 1, lucky: true));
        }

        [Fact]
        public void LuckyLookExplainsThePrompt()
        {
            Assert.Equal("shown", CasinoRules.LuckyReason(SlimeType.Casino, true, FeedVerdict.Ok, true));
            Assert.Contains("baby", CasinoRules.LuckyReason(SlimeType.Casino, false, FeedVerdict.Ok, false));
            Assert.Contains("other kind", CasinoRules.LuckyReason(SlimeType.Medic, true, FeedVerdict.Ok, false));
            Assert.Contains("NeverEat", CasinoRules.LuckyReason(SlimeType.Casino, true, FeedVerdict.NeverEat, false));
            Assert.Contains("StoreTool", CasinoRules.LuckyReason(SlimeType.Casino, true, FeedVerdict.StoreTool, false));
            Assert.Contains("worth 0", CasinoRules.LuckyReason(SlimeType.Casino, true, FeedVerdict.Ok, false));
        }

        [Fact]
        public void LuckyFeedStartsWhenGrown()
        {
            Assert.Contains("when grown", CasinoRules.LuckyScanBaby);
            Assert.Contains("when grown", SlimeLore.ForKind(SlimeType.Casino)!.Text());
        }

        [Fact]
        public void ChipMeshIsAClosedDisc()
        {
            var m = ChipMesh.Disc(0.1f, 0.03f, 24);
            Assert.Equal(m.VertexCount * 3, m.Positions.Length);
            Assert.Equal(m.VertexCount * 3, m.Normals.Length);
            Assert.All(m.Triangles, t => Assert.InRange(t, 0, m.VertexCount - 1));
            Assert.Equal(0, m.Triangles.Length % 3);
            Assert.Equal(0.015f, Enumerable.Range(0, m.VertexCount).Max(i => m.Positions[i * 3 + 1]), 4);
            Assert.Equal(0.1f, Enumerable.Range(0, m.VertexCount).Max(i => m.Positions[i * 3]), 4);
            Assert.True(ChipMesh.Disc(0.1f, 0.03f, 1).VertexCount > 0); // too few sides is raised to 3
        }

        [Fact]
        public void CasinoLookIsRedWithWhiteBands()
        {
            int white = 0, red = 0;
            for (int i = 0; i < 100; i++)
            {
                var c = SlimeShape.BodyColor(SlimeType.Casino, i / 100f, 0f, classic: true);
                if (SlimeShape.IsChipBand(i / 100f)) { white++; Assert.True(c.R > 0.9f && c.G > 0.9f); }
                else { red++; Assert.True(c.R > 0.5f && c.G < 0.2f); }
            }
            Assert.InRange(white, 15, 35);
            Assert.True(red > white);
        }
    }
}
