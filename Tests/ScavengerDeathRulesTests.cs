using GoodForBusiness.Logic;
using Xunit;
using static GoodForBusiness.Logic.ScavengerDeathRules;

namespace GoodForBusiness.Tests
{
    public class ScavengerDeathRulesTests
    {
        [Fact]
        public void InsideBodyWinsEvenWhenPlayerAndFlagSayOutside()
        {
            var side = Decide(body: true, cocoon: null, player: false);
            Assert.Equal((true, "body position"), side);
            var pick = Pick(side.inside, null, 0, true, true, true, true, true);
            Assert.Equal(DeathTrip.Reach, pick.trip);
            string line = Line(0, side.inside, side.source, false, false, false, 0, pick.reason);
            Assert.Contains("died inside by body position", line);
            Assert.Contains("game flag said outside", line);
            Assert.Contains("main entrance", line);
        }

        [Fact]
        public void OutsideBodyWinsOverAnOldCocoonAndOnlyTooBigWalks()
        {
            var side = Decide(false, true, true);
            Assert.Equal((false, "body position"), side);
            Assert.Equal(DeathTrip.Walk, Pick(side.inside, null, 0, true, false, true, true, true).trip);
            Assert.Equal(DeathTrip.None, Pick(side.inside, null, 0, false, false, true, true, true).trip);
        }

        [Fact]
        public void HungCocoonLocatesDeathButCannotReplaceAMissingBody()
        {
            var side = Decide(null, true, false);
            Assert.Equal((true, "cocoon position"), side);
            var pick = Pick(side.inside, BodyProblem(false, false, false), 0, true, true, true, true, true);
            Assert.Equal(DeathTrip.None, pick.trip);
            string line = Line(1, side.inside, side.source, false, true, true, 0, pick.reason);
            Assert.Contains("wrapped and hung", line);
            Assert.Contains("no body to take", line);
            Assert.DoesNotContain("no route", line);
            // The game may spawn a normal body after the first poll.
            Assert.Equal(DeathTrip.Enter, Pick(true, BodyProblem(true, false, false), 0, false, true, true, true, true).trip);
        }

        [Fact]
        public void WithoutHungToDryThePlayerThenTheBodySupplyPositions()
        {
            Assert.Equal((false, "player position"), Decide(null, null, false));
            var side = Decide(true, null, false);
            Assert.True(side.inside);
            Assert.DoesNotContain("Hung to Dry", Line(0, side.inside, side.source, false, false, false, 0, "no free Scavenger"));
        }

        [Fact]
        public void GrownNeedsPermissionAndAnEntranceWhenTheBigOneIsBusy()
        {
            Assert.Equal(DeathTrip.Enter, Pick(true, null, 0, false, true, true, true, true).trip);
            Assert.Equal(DeathTrip.Enter, Pick(true, null, 0, true, false, true, true, true).trip);
            Assert.Equal((DeathTrip.None, "EntersFacility is off"), Pick(true, null, 0, false, true, true, false, true));
            Assert.Equal((DeathTrip.None, "no entrance found"), Pick(true, null, 0, false, false, true, true, false));
        }

        [Fact]
        public void HeldOrGoneBodyLeavesOnlyAnItemTripForTheBigOne()
        {
            foreach (var problem in new[] { BodyProblem(true, true, false), BodyProblem(true, false, true) })
            {
                Assert.Equal(DeathTrip.None, Pick(true, problem, 0, true, true, true, true, true).trip);
                Assert.Equal(DeathTrip.None, Pick(true, problem, 1, false, true, true, true, true).trip);
                Assert.Equal(DeathTrip.Reach, Pick(true, problem, 1, true, true, true, true, true).trip);
            }
        }
    }
}
