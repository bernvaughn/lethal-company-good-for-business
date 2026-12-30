using GoodForBusiness.Logic;
using Xunit;
using static GoodForBusiness.Logic.ScavengerDeathRules;

namespace GoodForBusiness.Tests
{
    public class ScavengerDeathRulesTests
    {
        private static DeathInputs In(bool inside, string? problem = null, int items = 0, bool big = false, bool door = false,
            bool grown = false, bool enters = true, int ents = 0, int reach = 0, bool waiting = false) => new DeathInputs
        {
            Inside = inside, Problem = problem, Items = items, FreeBig = big, MainDoorReachable = door, FreeGrown = grown,
            EntersFacility = enters, EntranceCount = ents, ReachableEntrances = reach, BigWaiting = waiting,
            NearestEntrance = "fire exit 1", NearestWhy = "no walking route and 400 m is beyond the 350 m super jump",
        };

        [Fact]
        public void InsideBodyWinsEvenWhenPlayerAndFlagSayOutside()
        {
            var side = Decide(body: true, cocoon: null, player: false);
            Assert.Equal((true, "body position"), side);
            var pick = Pick(In(side.inside, big: true, door: true, grown: true, ents: 1, reach: 1));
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
            Assert.Equal(DeathTrip.Walk, Pick(In(side.inside, big: true, grown: true, ents: 1, reach: 1)).trip);
            Assert.Equal(DeathTrip.None, Pick(In(side.inside, grown: true, ents: 1, reach: 1)).trip);
        }

        [Fact]
        public void HungCocoonLocatesDeathButCannotReplaceAMissingBody()
        {
            var side = Decide(null, true, false);
            Assert.Equal((true, "cocoon position"), side);
            var pick = Pick(In(side.inside, BodyProblem(false, false, false), big: true, door: true, grown: true, ents: 1, reach: 1));
            Assert.Equal(DeathTrip.None, pick.trip);
            string line = Line(1, side.inside, side.source, false, true, true, 0, pick.reason);
            Assert.Contains("wrapped and hung", line);
            Assert.Contains("no body to take", line);
            Assert.DoesNotContain("no route", line);
            // The game may spawn a normal body after the first poll.
            Assert.Equal(DeathTrip.Enter, Pick(In(true, BodyProblem(true, false, false), door: true, grown: true, ents: 1, reach: 1)).trip);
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
            Assert.Equal(DeathTrip.Enter, Pick(In(true, door: true, grown: true, ents: 1, reach: 1)).trip);
            Assert.Equal(DeathTrip.Enter, Pick(In(true, big: true, grown: true, ents: 1, reach: 1)).trip);
            Assert.Equal((DeathTrip.None, "EntersFacility is off"), Pick(In(true, door: true, grown: true, enters: false, ents: 1, reach: 1)));
            Assert.Equal((DeathTrip.None, "no entrance in the list (0 known)"), Pick(In(true, grown: true)));
        }

        [Fact]
        public void HeldOrGoneBodyLeavesOnlyAnItemTripForTheBigOne()
        {
            foreach (var problem in new[] { BodyProblem(true, true, false), BodyProblem(true, false, true) })
            {
                Assert.Equal(DeathTrip.None, Pick(In(true, problem, big: true, door: true, grown: true, ents: 1, reach: 1)).trip);
                Assert.Equal(DeathTrip.None, Pick(In(true, problem, 1, door: true, grown: true, ents: 1, reach: 1)).trip);
                Assert.Equal(DeathTrip.Reach, Pick(In(true, problem, 1, big: true, door: true, grown: true, ents: 1, reach: 1)).trip);
            }
        }

        [Fact]
        public void GrownFreeWithEntrancesEnters() =>
            Assert.Equal(DeathTrip.Enter, Pick(In(true, grown: true, ents: 3, reach: 2)).trip);

        [Fact]
        public void EntrancesKnownButNoneReachableNamesTheNearest()
        {
            var pick = Pick(In(true, grown: true, ents: 2));
            Assert.Equal(DeathTrip.None, pick.trip);
            Assert.Contains("2 entrance(s) known but none reachable", pick.reason);
            Assert.Contains("fire exit 1", pick.reason);
            Assert.Contains("super jump", pick.reason);
        }

        [Fact]
        public void OnlyTooBigFreeAndNotLandedIsNotFree()
        {
            var pick = Pick(In(true, grown: false, waiting: true, ents: 2, reach: 2));
            Assert.Equal(DeathTrip.None, pick.trip);
            Assert.Contains("has not landed", pick.reason);
            Assert.Contains("no grown Scavenger is free", pick.reason);
            Assert.Equal("no grown Scavenger is free", Pick(In(true)).reason);
        }

        [Fact]
        public void TooBigLandedWithMainDoorReaches() =>
            Assert.Equal(DeathTrip.Reach, Pick(In(true, big: true, door: true)).trip);

        [Fact]
        public void TooBigLandedWithoutMainDoorSaysSo() =>
            Assert.Contains("no main entrance", Pick(In(true, big: true)).reason);

        [Fact]
        public void EntersFacilityOffIsNamed() =>
            Assert.Equal("EntersFacility is off", Pick(In(true, grown: true, enters: false, ents: 2, reach: 2)).reason);

        [Fact]
        public void InputsLineListsEveryInput()
        {
            string line = InputsLine(0, In(true, big: true, grown: true, waiting: true, ents: 4, reach: 3, door: true));
            Assert.Contains("inside yes", line);
            Assert.Contains("free grown yes", line);
            Assert.Contains("free too-big yes", line);
            Assert.Contains("too-big waiting yes", line);
            Assert.Contains("entrances known 4", line);
            Assert.Contains("entrances reachable 3", line);
            Assert.Contains("main door reachable yes", line);
            Assert.Contains("EntersFacility yes", line);
        }
    }
}
