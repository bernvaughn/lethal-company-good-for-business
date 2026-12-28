using GoodForBusiness.Logic;
using Xunit;

namespace GoodForBusiness.Tests
{
    public class CargoSpitTests
    {
        [Fact]
        public void Decide_SpitsOnlyWithOpenDoorClearLineAndSpot()
        {
            Assert.Equal(CargoSpitStep.Spit, CargoSpit.Decide(true, true, true, out var r));
            Assert.Equal("", r);
            Assert.Equal(CargoSpitStep.Deck, CargoSpit.Decide(false, true, true, out r));
            Assert.Equal("door shut", r);
            Assert.Equal(CargoSpitStep.Deck, CargoSpit.Decide(true, false, true, out r));
            Assert.Equal("doorway blocked", r);
            Assert.Equal(CargoSpitStep.Deck, CargoSpit.Decide(true, true, false, out r));
            Assert.Equal("no floor inside", r);
        }

        [Fact]
        public void Candidates_AreInsideClearOfTheLaneAndNearestFirst()
        {
            var c = CargoSpit.Candidates(1.2f);
            Assert.NotEmpty(c);
            float last = 0f;
            foreach (var (along, lateral) in c)
            {
                Assert.True(along >= 1.2f);
                Assert.InRange(lateral, -2.2f - 1e-3f, 2.2f + 1e-3f);
                float d = along * along + lateral * lateral;
                Assert.True(d >= last - 1e-4f);
                last = d;
            }
        }

        [Theory]
        [InlineData(1f, 0f)]
        [InlineData(0f, 1f)]
        [InlineData(-0.6f, 0.8f)]
        [InlineData(0.7f, -0.7f)]
        public void Candidates_LieOnTheInsideOfTheThresholdForAnyNormal(float nx, float nz)
        {
            var door = new ShotDoorway(new P3(0f, 1f, 0f), nx, nz, 1.2f, 0f, 2.5f);
            foreach (var (along, lateral) in CargoSpit.Candidates(door.HalfWidth))
            {
                // Inside is against the outward normal.
                float x = -door.NormalX * along - door.NormalZ * lateral;
                float z = -door.NormalZ * along + door.NormalX * lateral;
                Assert.True(door.Side(new P3(x, 0f, z)) < -1.0f + 1e-3f);
            }
        }

        [Fact]
        public void Gap_IsAboutFourTenthsOfASecond()
        {
            Assert.False(CargoSpit.GapElapsed(10.3f, 10f));
            Assert.True(CargoSpit.GapElapsed(10.5f, 10f));
        }

        [Fact]
        public void LogLines_HaveTheAgreedText()
        {
            Assert.Equal("Porter Slime: spat PotatoSeeds into the ship (1 of 3)", CargoSpit.SpatLine("Porter", "PotatoSeeds", 1, 3));
            Assert.Equal("Scavenger Slime: left monster body on the deck (door shut)", CargoSpit.DeckLine("Scavenger", "monster body", "door shut"));
            Assert.Equal("Porter Slime: put Shovel on the ship at ship-local (1.00, 0.50, -2.25) (ship taking off)", CargoSpit.PutLine("Porter", "Shovel", 1f, 0.5f, -2.25f, "ship taking off"));
        }

        [Fact]
        public void UseSpit_FollowsGrowthStageOnly()
        {
            // A hurt giant at stage 2 stays too big however small its body is: the rule takes no radius.
            bool tooBig = SizeStages.IsTooBig(2, 2, 3);
            Assert.True(CargoSpit.UseSpit(tooBig));
            Assert.False(CargoSpit.UseSpit(SizeStages.IsTooBig(1, 2, 3)));
        }

        [Fact]
        public void ForcedSpitNeverLeavesItOnTheDeck()
        {
            Assert.Equal(CargoSpitStep.Spit, CargoSpit.DecideForced(true, true, true, out string how));
            Assert.Equal("through the doorway", how);
            foreach (var (o, l, f) in new[] { (false, true, true), (true, false, true), (true, true, false) })
            {
                Assert.Equal(CargoSpitStep.Place, CargoSpit.DecideForced(o, l, f, out how));
                Assert.Equal("over the hull", how);
            }
        }

        [Fact]
        public void LandLineNamesTheSpot() =>
            Assert.Equal("Porter Slime: spat Flare over the hull to ship-local (1.00, 2.00, 3.00)", CargoSpit.LandLine("Porter", "Flare", 1f, 2f, 3f, "over the hull"));

        [Fact]
        public void HullArcClearsTheTop() =>
            Assert.True(LaunchPath.PeakClearing(8f, 0f, 0f, 6f) + 0f >= 7f);
    }
}
