using GoodForBusiness.Logic;
using Xunit;

namespace GoodForBusiness.Tests
{
    public class SizeStagesTests
    {
        private static readonly int[] Extra = SizeStages.ParseCosts(SizeStages.DefaultCosts);

        [Fact]
        public void ParseCostsDefaultsAndSkipsBad()
        {
            Assert.Equal(new[] { 200, 200, 400 }, Extra);
            Assert.Equal(new[] { 5, 7 }, SizeStages.ParseCosts("5, x, 0, 7, -2"));
            Assert.Equal(Extra, SizeStages.ParseCosts("junk"));
            Assert.Equal(Extra, SizeStages.ParseCosts(null));
            Assert.True(SizeStages.IsValid("1,2"));
            Assert.False(SizeStages.IsValid("1,x"));
        }

        [Fact]
        public void ParseScales()
        {
            Assert.Equal(new[] { 2f, 3f, 4.5f, 6f }, SizeStages.ParseScales(SizeStages.DefaultScales));
            Assert.Equal(new[] { 1.5f, 4.5f }, SizeStages.ParseScales("1.5, 4.5"));
            Assert.True(SizeStages.IsValidScales("2,3,4.5,6"));
            Assert.Equal(new[] { 2.5f }, SizeStages.ParseScales("2.5,0.5,x"));
            Assert.False(SizeStages.IsValidScales("2,x"));
            Assert.True(SizeStages.IsValidScales("2,3.5"));
        }

        [Fact]
        public void ThresholdAndStageRoundTrip()
        {
            Assert.Equal(100, SizeStages.Threshold(0, 100, Extra));
            Assert.Equal(300, SizeStages.Threshold(1, 100, Extra));
            Assert.Equal(500, SizeStages.Threshold(2, 100, Extra));
            Assert.Equal(900, SizeStages.Threshold(3, 100, Extra));
            Assert.Equal(900, SizeStages.Threshold(9, 100, Extra));
            for (int s = 0; s <= 3; s++)
            {
                int fed = (int)SizeStages.Threshold(s, 100, Extra);
                Assert.Equal(s, SizeStages.StageFor(fed, 100, Extra));
                if (s > 0) Assert.Equal(s - 1, SizeStages.StageFor(fed - 1, 100, Extra));
            }
            Assert.Equal(3, SizeStages.StageFor(int.MaxValue, 100, Extra));
            Assert.Equal(0, SizeStages.StageFor(0, 100, Extra));
        }

        [Fact]
        public void BecomesTooBig_AtLimitTwo()
        {
            Assert.True(SizeStages.BecomesTooBig(1, true, 300, 400, 100, Extra, 2));
            Assert.False(SizeStages.BecomesTooBig(0, true, 150, 100, 100, Extra, 2));
            Assert.False(SizeStages.BecomesTooBig(2, true, 600, 50, 100, Extra, 2));
            Assert.True(SizeStages.BecomesTooBig(0, false, 50, 1200, 100, Extra, 2));
            Assert.False(SizeStages.BecomesTooBig(0, false, 10, 50, 100, Extra, 2));
            Assert.False(SizeStages.BecomesTooBig(1, true, 300, 0, 100, Extra, 2));
        }

        [Fact]
        public void BecomesTooBig_NeverWithoutLimit()
        {
            Assert.False(SizeStages.BecomesTooBig(1, true, 300, 5000, 100, Extra, -1));
            Assert.False(SizeStages.BecomesTooBig(1, true, 300, 5000, 100, Extra, 9));
        }

        [Fact]
        public void ScanText_WarnsOneStageBeforeLimit()
        {
            Assert.EndsWith("next size: too big for the ship", SizeStages.ScanText(300, 1, 100, Extra, 2));
            Assert.DoesNotContain("too big", SizeStages.ScanText(150, 0, 100, Extra, 2));
            Assert.DoesNotContain("too big", SizeStages.ScanText(600, 2, 100, Extra, 2));
            Assert.DoesNotContain("too big", SizeStages.ScanText(300, 1, 100, Extra, -1));
        }

        [Fact]
        public void MaxAndNext()
        {
            Assert.Equal(3, SizeStages.MaxStage(Extra));
            Assert.True(SizeStages.IsMaxStage(3, Extra));
            Assert.False(SizeStages.IsMaxStage(2, Extra));
            Assert.Equal(300, SizeStages.NextThreshold(0, 100, Extra));
            Assert.Equal(900, SizeStages.NextThreshold(3, 100, Extra));
            Assert.Equal("fully grown", SizeStages.ScanText(1000, 3, 100, Extra));
            Assert.Equal("size 1 of 4, fed 150 / 300", SizeStages.ScanText(150, 0, 100, Extra));
        }

        [Fact]
        public void DoorLimitRule()
        {
            Assert.False(SizeStages.IsTooBig(1, 2, 3));
            Assert.True(SizeStages.IsTooBig(2, 2, 3));
            Assert.True(SizeStages.IsTooBig(3, 2, 3));
            Assert.False(SizeStages.IsTooBig(3, -1, 3)); // disabled
            Assert.False(SizeStages.IsTooBig(3, 4, 3));  // above the top stage
        }

        [Fact]
        public void DefaultConfigReachesTooBigByFeedingAlone()
        {
            int limit = SizeStages.DefaultDoorLimit;
            int max = SizeStages.MaxStage(Extra);
            Assert.True(limit >= 1 && limit <= max);
            int fed = (int)SizeStages.Threshold(limit, 100, Extra);
            Assert.True(SizeStages.IsTooBig(SizeStages.StageFor(fed, 100, Extra), limit, max));
            Assert.False(SizeStages.IsTooBig(SizeStages.StageFor(fed - 1, 100, Extra), limit, max));
            // The default stage table has an entry for every stage, strictly growing.
            var scales = SizeStages.ParseScales(SizeStages.DefaultScales);
            Assert.Equal(max + 1, scales.Length);
            for (int i = 1; i < scales.Length; i++) Assert.True(scales[i] > scales[i - 1]);
        }

        [Fact]
        public void ScaleForClampsToTable()
        {
            var t = new[] { 4f, 6f };
            Assert.Equal(4f, SizeStages.ScaleFor(t, -1));
            Assert.Equal(6f, SizeStages.ScaleFor(t, 1));
            Assert.Equal(6f, SizeStages.ScaleFor(t, 9));
        }

        [Fact]
        public void DoorWidth()
        {
            Assert.Equal(2f, SizeStages.DoorWidthFromHits(-1f, 1f), 3);
            Assert.Equal(2f, SizeStages.DoorWidthFromHits(1f, -1f), 3);
            Assert.Equal(0f, SizeStages.DoorWidthFromHits(float.NaN, 1f));
        }

        [Fact]
        public void EffectiveKeepsAValidTable()
        {
            Assert.Equal(new[] { 2f, 3f, 4.5f, 6f }, SizeStages.Effective(new[] { 2f, 3f, 4.5f, 6f }, 3));
        }

        [Theory]
        [InlineData("2,3,3,6")]
        [InlineData("6,4.5,3,2")]
        [InlineData("2,3")]
        [InlineData("5,5,5,5")]
        public void EffectiveRisesForAnyList(string text)
        {
            var t = SizeStages.Effective(SizeStages.ParseScales(text), 3);
            Assert.Equal(4, t.Length);
            for (int i = 1; i < t.Length; i++) Assert.True(t[i] > t[i - 1]);
        }

        [Fact]
        public void IsIncreasingFindsFlatAndFalling()
        {
            Assert.True(SizeStages.IsIncreasing("2,3,4.5,6"));
            Assert.False(SizeStages.IsIncreasing("2,3,3,6"));
            Assert.False(SizeStages.IsIncreasing("6,4,2"));
        }
    }
}
