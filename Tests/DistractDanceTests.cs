using GoodForBusiness.Logic;
using Xunit;

namespace GoodForBusiness.Tests
{
    public class DistractDanceTests
    {
        [Fact]
        public void StartAndEndLogOnceEach()
        {
            var d = new DistractDance();
            Assert.Null(d.End(1f, "x"));
            Assert.Equal("Distraction Slime dance: start (Raptor, 12 m)", d.Start(10f, "Raptor", 12.2f));
            Assert.True(d.On);
            Assert.Null(d.Start(11f, "Raptor", 5f));
            Assert.Equal("Distraction Slime dance: end (the monster is dead, 5 seconds)", d.End(15f, "the monster is dead"));
            Assert.False(d.On);
            Assert.Null(d.End(16f, "x"));
            Assert.NotNull(d.Start(20f, "MouthDog", 3f));
        }

        [Theory]
        [InlineData("the monster is dead")]
        [InlineData("the monster is gone")]
        [InlineData("too far")]
        [InlineData("the slime flees")]
        [InlineData("the slime is hit")]
        [InlineData("joins the chain")]
        [InlineData("in orbit")]
        [InlineData("boards the ship")]
        [InlineData("new landing")]
        [InlineData("ship leaving")]
        public void EveryEndReasonIsLogged(string why)
        {
            var d = new DistractDance();
            d.Start(0f, "Raptor", 1f);
            Assert.Contains(why, d.End(2f, why));
            Assert.False(d.On);
        }

        [Fact]
        public void ShowOffIsBiggerAndFasterThanHappyDance()
        {
            Assert.True(SlimeDance.ShowOffHz > SlimeDance.Hz);
            Assert.True(SlimeDance.ShowOffStretch > SlimeDance.StretchAmount);
            Assert.True(SlimeDance.ShowOffWiggle > SlimeDance.WiggleAmount);
            Assert.Equal(1f, SlimeDance.StretchShowOff(0.3f, 0f));
            Assert.Equal(0f, SlimeDance.WiggleShowOff(0.3f, 0f));
        }

        [Fact]
        public void LandedOnMoonIsAppendedAsTwelve()
        {
            Assert.Equal(12, (int)DanceReason.LandedOnMoon);
            Assert.Equal(12, (int)GoodForBusinessAPI.DanceReason.LandedOnMoon);
        }

        [Fact]
        public void DistractingReasonIsAppendedAsEleven()
        {
            Assert.Equal(11, (int)DanceReason.Distracting);
            Assert.Equal(10, (int)DanceReason.AteFromMedic);
            Assert.Equal(11, (int)GoodForBusinessAPI.DanceReason.Distracting);
        }

        [Theory]
        [InlineData(0, false, true, true, null)]
        [InlineData(1, false, false, true, "not in help-call mode")]
        [InlineData(2, false, false, true, "not in help-call mode")]
        [InlineData(3, false, false, true, "not in help-call mode")]
        [InlineData(5, false, false, true, "not in help-call mode")]
        [InlineData(6, false, false, true, "not in help-call mode")]
        [InlineData(4, false, true, true, "pouncing")]
        [InlineData(0, true, true, true, "has a player target")]
        [InlineData(0, false, false, true, "not answering the call")]
        [InlineData(0, false, true, false, "the lure hold ended")]
        public void RaptorTakenRule(int state, bool player, bool responding, bool held, string? why)
            => Assert.Equal(why, RaptorDraw.WhyNotTaken(state, player, responding, held));

        [Fact]
        public void OnlyAPounceCannotBeSteered()
        {
            for (int s = 0; s <= 6; s++) Assert.Equal(s == 4, RaptorDraw.WhyNotSettable(s) != null);
        }

        [Theory]
        [InlineData(LureEndReason.Gone)]
        [InlineData(LureEndReason.Dead)]
        [InlineData(LureEndReason.Eaten)]
        [InlineData(LureEndReason.Dormant)]
        [InlineData(LureEndReason.NotDrawn)]
        [InlineData(LureEndReason.Calm)]
        [InlineData(LureEndReason.NoProgress)]
        public void EveryLureEndReasonGivesOneEndLine(LureEndReason r)
        {
            var d = new DistractDance();
            Assert.NotNull(d.Start(0f, "Trapdoor Spider", 30f));
            var end = d.End(5f, r.Text());
            Assert.Contains("dance: end (" + r.Text(), end);
            Assert.Null(d.End(6f, r.Text()));
        }
    }
}
