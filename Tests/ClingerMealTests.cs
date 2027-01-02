using System.Collections.Generic;
using GoodForBusiness.Logic;
using Xunit;

namespace GoodForBusiness.Tests
{
    public class ClingerMealTests
    {
        [Fact] public void Roll_ExcludesMax()
        {
            Assert.Equal(25, ClingerMeal.Roll(25, 40, 0f));
            Assert.Equal(39, ClingerMeal.Roll(25, 40, 1f));
            Assert.Equal(39, ClingerMeal.Roll(25, 40, 0.999999f));
        }

        [Fact] public void Roll_EmptyRange_GivesMin()
        {
            Assert.Equal(30, ClingerMeal.Roll(30, 30, 0.7f));
            Assert.Equal(30, ClingerMeal.Roll(30, 10, 0.7f));
        }

        [Fact] public void Roll_StaysInsideRange()
        {
            for (float r = 0f; r <= 1f; r += 0.01f)
            {
                int n = ClingerMeal.Roll(45, 70, r);
                Assert.InRange(n, 45, 69);
            }
        }

        [Fact] public void Multiplier_PowerTenAndScrap04_IsOne()
            => Assert.Equal(1f, ClingerMeal.Multiplier(true, 1f, true, 5, 5, true, 0.4f), 3);

        [Fact] public void Multiplier_Disabled_IsOne()
            => Assert.Equal(1f, ClingerMeal.Multiplier(false, 3f, true, 50, 50, true, 2f));

        [Fact] public void Multiplier_EnemyOff_UsesVanillaOnly()
            => Assert.Equal(2.5f, ClingerMeal.Multiplier(true, 1f, false, 50, 50, true, 1f), 3);

        [Fact] public void Multiplier_AllParts()
            // enemy 1 + (12 + 8 - 10) / 100 = 1.1; vanilla 0.8 * 2.5 = 2; value 1.5
            => Assert.Equal(3.3f, ClingerMeal.Multiplier(true, 1.5f, true, 12, 8, true, 0.8f), 3);

        [Fact] public void Multiplier_BothOff_IsValue()
            => Assert.Equal(1.5f, ClingerMeal.Multiplier(true, 1.5f, false, 12, 8, false, 0.8f), 3);

        [Fact] public void Value_CutsToWholeAndNeverNegative()
        {
            Assert.Equal(40, ClingerMeal.Value(37, 1.1f));
            Assert.Equal(0, ClingerMeal.Value(10, -2f));
            Assert.Equal(30, ClingerMeal.Value(30, 1f));
        }

        [Fact] public void Fallback_Defaults()
        {
            Assert.Equal((25, 40), ClingerMeal.DefaultRange(Clinger.TulipSnake));
            Assert.Equal((45, 70), ClingerMeal.DefaultRange(Clinger.SnareFlea));
        }

        [Fact] public void Range_SwapsReversedAndClamps()
        {
            Assert.Equal((10, 20), ClingerMeal.Range(20, 10));
            Assert.Equal((0, ClingerMeal.PriceMax), ClingerMeal.Range(-5, 999999));
        }

        [Fact] public void Names()
        {
            Assert.Equal("Tulip Snake", ClingerMeal.SellBodiesName(Clinger.TulipSnake));
            Assert.Equal("Centipede", ClingerMeal.SellBodiesName(Clinger.SnareFlea));
            Assert.Equal("Snare Flea", ClingerMeal.Label(Clinger.SnareFlea));
        }

        [Fact] public void Tips()
        {
            Assert.Equal("Feed the Tulip Snake to the slime", ClingerMeal.Tip(Clinger.TulipSnake));
            Assert.Equal("Feed the Snare Flea to the slime", ClingerMeal.Tip(Clinger.SnareFlea));
        }

        [Fact] public void LogLine_SellBodies()
            => Assert.Equal("Slime ate a clinging Snare Flea off Ana: food 61 (sell-bodies range 45-70, multiplier 1.1)",
                ClingerMeal.LogLine("Snare Flea", "Ana", 61, 45, 70, 1.1f, true));

        [Fact] public void LogLine_Own()
            => Assert.Equal("Slime ate a clinging Tulip Snake off Bo: food 30 (own range 25-40, multiplier 1)",
                ClingerMeal.LogLine("Tulip Snake", "Bo", 30, 25, 40, 2f, false));

        [Fact] public void RescueDue_ZeroIsOff()
        {
            Assert.False(ClingerMeal.RescueDue(100f, 0f));
            Assert.False(ClingerMeal.RescueDue(1.9f, 2f));
            Assert.True(ClingerMeal.RescueDue(2f, 2f));
        }

        [Fact] public void PickSnake_NonMainFirstThenLowestPosition()
        {
            var list = new List<(bool, float)> { (true, 0f), (false, 3f), (false, 1f) };
            Assert.Equal(2, ClingerMeal.PickSnake(list));
            Assert.Equal(-1, ClingerMeal.PickSnake(new List<(bool, float)>()));
            Assert.Equal(0, ClingerMeal.PickSnake(new List<(bool, float)> { (true, 0f), (true, 2f) }));
        }

        [Fact] public void Config_RangesAreSane()
        {
            Assert.True(ClingerMeal.FleaReachMin < ClingerMeal.FleaReachDefault && ClingerMeal.FleaReachDefault < ClingerMeal.FleaReachMax);
            Assert.True(ClingerMeal.AutoRescueDefault > 0f && ClingerMeal.AutoRescueDefault <= ClingerMeal.AutoRescueMax);
        }

        [Fact] public void SizeOk_OnlyGrown()
        {
            Assert.False(ClingerMeal.SizeOk(false));
            Assert.True(ClingerMeal.SizeOk(true));
        }

        [Fact] public void TooSmallText_IsTheSharedRefusal()
            => Assert.Equal("Too small to eat that", FeedRules.TooSmallText);

        [Theory]
        [InlineData(true, true, true, false, ClingerMeal.ClingerPrompt.Feed)]
        [InlineData(true, true, true, true, ClingerMeal.ClingerPrompt.Feed)]
        [InlineData(true, true, false, false, ClingerMeal.ClingerPrompt.TooSmall)]
        [InlineData(true, true, false, true, ClingerMeal.ClingerPrompt.None)]
        [InlineData(false, true, true, false, ClingerMeal.ClingerPrompt.None)]
        [InlineData(false, true, false, false, ClingerMeal.ClingerPrompt.None)]
        [InlineData(true, false, true, false, ClingerMeal.ClingerPrompt.None)]
        [InlineData(true, false, false, false, ClingerMeal.ClingerPrompt.None)]
        public void PromptFor_Table(bool clinger, bool free, bool grown, bool holding, ClingerMeal.ClingerPrompt expect)
            => Assert.Equal(expect, ClingerMeal.PromptFor(clinger, free, grown, holding));

        [Fact] public void PickComer_NeverPicksBaby()
        {
            var baby = Cand(1f, true); baby.Grown = false;
            Assert.Equal(-1, ClingerMeal.PickComer(new List<ClingerMeal.ComeCandidate> { baby }, 20f));
            Assert.Equal(1, ClingerMeal.PickComer(new List<ClingerMeal.ComeCandidate> { baby, Cand(15f) }, 20f));
        }

        private static ClingerMeal.ComeCandidate Cand(float d, bool rescue = false) => new ClingerMeal.ComeCandidate
        { Grown = true, Distance = d, IsRescue = rescue, CanWalk = true, SameSide = true, RouteOk = true };

        [Fact] public void OrEmpty_NullIsEmpty()
        {
            Assert.Empty(ClingerMeal.OrEmpty<int>(null));
            var l = new List<int> { 1, 2 };
            Assert.Same(l, ClingerMeal.OrEmpty(l));
        }

        [Fact] public void WarnOnce_OncePerKey()
        {
            Assert.True(WarnOnce.First("test-key-a"));
            Assert.False(WarnOnce.First("test-key-a"));
            Assert.True(WarnOnce.First("test-key-b"));
        }

        [Fact] public void PickComer_NearestWins()
            => Assert.Equal(1, ClingerMeal.PickComer(new List<ClingerMeal.ComeCandidate> { Cand(9f), Cand(3f), Cand(5f) }, 20f));

        [Fact] public void PickComer_RescueInRangeBeatsNearer()
            => Assert.Equal(0, ClingerMeal.PickComer(new List<ClingerMeal.ComeCandidate> { Cand(15f, true), Cand(2f) }, 20f));

        [Fact] public void PickComer_RescueOutOfRangeLoses()
            => Assert.Equal(1, ClingerMeal.PickComer(new List<ClingerMeal.ComeCandidate> { Cand(25f, true), Cand(2f) }, 20f));

        [Fact] public void PickComer_ZeroIsOffAndEmptyIsNone()
        {
            Assert.Equal(-1, ClingerMeal.PickComer(new List<ClingerMeal.ComeCandidate> { Cand(1f) }, 0f));
            Assert.Equal(-1, ClingerMeal.PickComer(new List<ClingerMeal.ComeCandidate>(), 20f));
        }

        [Fact] public void PickComer_SkipsUnfit()
        {
            var a = Cand(1f); a.CanWalk = false;
            var b = Cand(2f); b.SameSide = false;
            var c = Cand(3f); c.RouteOk = false;
            var d = Cand(4f);
            Assert.Equal(3, ClingerMeal.PickComer(new List<ClingerMeal.ComeCandidate> { a, b, c, d }, 20f));
        }

        [Fact] public void PickComer_TooBigNotInsideButOutside()
        {
            var big = Cand(1f); big.TooBig = true; big.PlayerInside = true;
            Assert.Equal(1, ClingerMeal.PickComer(new List<ClingerMeal.ComeCandidate> { big, Cand(8f) }, 20f));
            big.PlayerInside = false;
            Assert.Equal(0, ClingerMeal.PickComer(new List<ClingerMeal.ComeCandidate> { big, Cand(8f) }, 20f));
        }

        [Fact] public void PickComer_TieTakesLowestIndex()
            => Assert.Equal(0, ClingerMeal.PickComer(new List<ClingerMeal.ComeCandidate> { Cand(4f), Cand(4f) }, 20f));

        [Fact] public void LogLines()
        {
            Assert.Equal("Slime comes for a Snare Flea on Ann: Lantern, 12.3 m", ClingerMeal.ComeLogLine("Ann", "Lantern", 12.34f));
            Assert.Equal("No slime within 20 m can come for the Snare Flea on Ann", ClingerMeal.NoComerLogLine("Ann", 20f));
            Assert.Equal("No slime within 60 m can come for the Snare Flea on Ann", ClingerMeal.NoComerLogLine("Ann", 60f));
        }

        [Fact] public void ComeDefaultAndLimit()
        {
            Assert.Equal(60f, ClingerMeal.FleaComeDefault);
            Assert.True(ClingerMeal.FleaComeMax >= 150f);
        }

        [Fact] public void ComeStuckSeconds_ScalesWithRoute()
        {
            Assert.Equal(15f, ClingerMeal.ComeStuckSeconds(0f));
            Assert.Equal(15f, ClingerMeal.ComeStuckSeconds(20f));
            Assert.Equal(45f, ClingerMeal.ComeStuckSeconds(60f));
            Assert.Equal(60f, ClingerMeal.ComeStuckSeconds(200f));
            Assert.Equal(15f, ClingerMeal.ComeStuckSeconds(float.NaN));
        }
    }
}
