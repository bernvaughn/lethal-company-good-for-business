using GoodForBusiness.Logic;
using Xunit;

namespace GoodForBusiness.Tests
{
    public class LastResortRepeatTests
    {
        [Fact]
        public void TwoAreAllowedAndTheThirdIsRefused()
        {
            var r = new LastResortRepeat();
            Assert.True(r.Allowed("main", 1));
            r.Note("main", 1);
            Assert.True(r.Allowed("main", 1));
            r.Note("main", 1);
            Assert.False(r.Allowed("main", 1));
        }

        [Fact]
        public void AnotherGoalIsAllowed()
        {
            var r = new LastResortRepeat();
            r.Note("main", 1); r.Note("main", 1);
            Assert.True(r.Allowed("fire", 1));
        }

        [Fact]
        public void ANewLandingResets()
        {
            var r = new LastResortRepeat();
            r.Note("main", 1); r.Note("main", 1);
            Assert.True(r.Allowed("main", 2));
        }

        [Fact]
        public void ForgetResetsOneGoal()
        {
            var r = new LastResortRepeat();
            r.Note("main", 1); r.Note("main", 1);
            r.Forget("main");
            Assert.True(r.Allowed("main", 1));
        }

        [Fact]
        public void KeyRoundsTo4Metres()
        {
            Assert.Equal(LastResortRepeat.Key("g", 8.5f, 0f, 0f), LastResortRepeat.Key("g", 9.5f, 0f, 0f));
            Assert.NotEqual(LastResortRepeat.Key("g", 0f, 0f, 0f), LastResortRepeat.Key("g", 8f, 0f, 0f));
        }

        [Fact]
        public void DropLineText()
        {
            Assert.Equal("Slime indoor last resort dropped (Scout): 2 last resorts for main entrance already; scouting this level.",
                LastResortRepeat.DropLine("Scout", "main entrance", "scouting this level"));
        }
    }
}
