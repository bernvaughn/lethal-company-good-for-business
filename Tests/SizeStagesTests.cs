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
            Assert.Equal(new[] { 300, 500, 800 }, Extra);
            Assert.Equal(new[] { 5, 7 }, SizeStages.ParseCosts("5, x, 0, 7, -2"));
            Assert.Equal(Extra, SizeStages.ParseCosts("junk"));
            Assert.Equal(Extra, SizeStages.ParseCosts(null));
            Assert.True(SizeStages.IsValid("1,2"));
            Assert.False(SizeStages.IsValid("1,x"));
        }

        [Fact]
        public void ParseScales()
        {
            Assert.Equal(new[] { 4f, 6f, 9f, 12f }, SizeStages.ParseScales(SizeStages.DefaultScales));
            Assert.Equal(new[] { 2.5f }, SizeStages.ParseScales("2.5,0.5,x"));
            Assert.False(SizeStages.IsValidScales("2,x"));
            Assert.True(SizeStages.IsValidScales("2,3.5"));
        }

        [Fact]
        public void ThresholdAndStageRoundTrip()
        {
            Assert.Equal(300, SizeStages.Threshold(0, 300, Extra));
            Assert.Equal(600, SizeStages.Threshold(1, 300, Extra));
            Assert.Equal(1100, SizeStages.Threshold(2, 300, Extra));
            Assert.Equal(1900, SizeStages.Threshold(3, 300, Extra));
            Assert.Equal(1900, SizeStages.Threshold(9, 300, Extra));
            for (int s = 0; s <= 3; s++)
            {
                int fed = (int)SizeStages.Threshold(s, 300, Extra);
                Assert.Equal(s, SizeStages.StageFor(fed, 300, Extra));
                if (s > 0) Assert.Equal(s - 1, SizeStages.StageFor(fed - 1, 300, Extra));
            }
            Assert.Equal(3, SizeStages.StageFor(int.MaxValue, 300, Extra));
            Assert.Equal(0, SizeStages.StageFor(0, 300, Extra));
        }

        [Fact]
        public void BecomesTooBig_AtLimitTwo()
        {
            Assert.True(SizeStages.BecomesTooBig(1, true, 700, 400, 300, Extra, 2));
            Assert.False(SizeStages.BecomesTooBig(0, true, 350, 300, 300, Extra, 2));
            Assert.False(SizeStages.BecomesTooBig(2, true, 1200, 50, 300, Extra, 2));
            Assert.True(SizeStages.BecomesTooBig(0, false, 100, 1200, 300, Extra, 2));
            Assert.False(SizeStages.BecomesTooBig(0, false, 100, 50, 300, Extra, 2));
            Assert.False(SizeStages.BecomesTooBig(1, true, 700, 0, 300, Extra, 2));
        }

        [Fact]
        public void BecomesTooBig_NeverWithoutLimit()
        {
            Assert.False(SizeStages.BecomesTooBig(1, true, 700, 5000, 300, Extra, -1));
            Assert.False(SizeStages.BecomesTooBig(1, true, 700, 5000, 300, Extra, 9));
        }

        [Fact]
        public void ScanText_WarnsOneStageBeforeLimit()
        {
            Assert.EndsWith("next size: too big for the ship", SizeStages.ScanText(700, 1, 300, Extra, 2));
            Assert.DoesNotContain("too big", SizeStages.ScanText(350, 0, 300, Extra, 2));
            Assert.DoesNotContain("too big", SizeStages.ScanText(1200, 2, 300, Extra, 2));
            Assert.DoesNotContain("too big", SizeStages.ScanText(700, 1, 300, Extra, -1));
        }

        [Fact]
        public void MaxAndNext()
        {
            Assert.Equal(3, SizeStages.MaxStage(Extra));
            Assert.True(SizeStages.IsMaxStage(3, Extra));
            Assert.False(SizeStages.IsMaxStage(2, Extra));
            Assert.Equal(600, SizeStages.NextThreshold(0, 300, Extra));
            Assert.Equal(1900, SizeStages.NextThreshold(3, 300, Extra));
            Assert.Equal("fully grown", SizeStages.ScanText(2000, 3, 300, Extra));
            Assert.Equal("size 1 of 4, fed 350 / 600", SizeStages.ScanText(350, 0, 300, Extra));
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
            int fed = (int)SizeStages.Threshold(limit, 300, Extra);
            Assert.True(SizeStages.IsTooBig(SizeStages.StageFor(fed, 300, Extra), limit, max));
            Assert.False(SizeStages.IsTooBig(SizeStages.StageFor(fed - 1, 300, Extra), limit, max));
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
        public void MedicBiteDropsOneStage()
        {
            Assert.Equal(1100, SizeStages.FedAfterBite(3, 300, Extra));
            Assert.Equal(600, SizeStages.FedAfterBite(2, 300, Extra));
            Assert.Equal(300, SizeStages.FedAfterBite(1, 300, Extra));
            Assert.Equal(2, SizeStages.StageFor(SizeStages.FedAfterBite(3, 300, Extra), 300, Extra));
            Assert.False(SizeStages.IsTooBig(1, 2, 3));
        }

        [Fact]
        public void DoorWidth()
        {
            Assert.Equal(2f, SizeStages.DoorWidthFromHits(-1f, 1f), 3);
            Assert.Equal(2f, SizeStages.DoorWidthFromHits(1f, -1f), 3);
            Assert.Equal(0f, SizeStages.DoorWidthFromHits(float.NaN, 1f));
        }

        [Theory]
        [InlineData(1.2f)]
        [InlineData(2f)]
        [InlineData(3.7f)]
        public void ClampBothSides(float door)
        {
            // Too big: even a tiny drawing is lifted to 1.2 times the door.
            float big = SizeStages.ClampedScale(1f, true, door) * SizeStages.BabyWidth;
            Assert.True(big >= door * 1.2f - 0.0001f);
            // A big drawing stays big.
            float huge = SizeStages.ClampedScale(100f, true, door) * SizeStages.BabyWidth;
            Assert.True(huge >= big);
            // Fits: even a huge drawing is cut below the door.
            float small = SizeStages.ClampedScale(100f, false, door) * SizeStages.BabyWidth;
            Assert.True(small <= door * 0.95f + 0.0001f);
            Assert.Equal(1f, SizeStages.ClampedScale(1f, false, 100f), 3);
        }

        [Fact]
        public void ClampWithUnknownDoorKeepsScale()
        {
            Assert.Equal(9f, SizeStages.ClampedScale(9f, true, 0f), 3);
            Assert.Equal(4f, SizeStages.ClampedScale(4f, false, 0f), 3);
        }
    }
}
