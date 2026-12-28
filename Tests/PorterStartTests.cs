using GoodForBusiness.Logic;
using Xunit;

namespace GoodForBusiness.Tests
{
    public class PorterStartTests
    {
        private static PorterStartInput Base() => new PorterStartInput
        {
            Open = true, WanderOn = true, Home = true, Aboard = true, LaunchOn = true, LaunchBusy = "",
            PileCount = 3, NotedCount = 3, CanWalkOut = false,
        };

        [Fact]
        public void IdleTurnBackThenDeliveryStartsByLaunch()
        {
            var i = Base();
            i.GaveUp = true; i.Home = false; i.PileCount = 0; i.NotedCount = 0;
            Assert.Equal(PorterStartStep.Blocked, PorterStart.Decide(i).Step); // away, gave up
            i.Home = true; // it flew home
            var home = PorterStart.Decide(i);
            Assert.True(home.ClearGaveUp);
            i.GaveUp = false; i.PileCount = 3; i.NotedCount = 3; // the delivery is noted
            Assert.Equal(PorterStartStep.Launch, PorterStart.Decide(i).Step);
        }

        [Fact]
        public void GaveUpAtHomeDoesNotBlock()
        {
            var i = Base(); i.GaveUp = true;
            var r = PorterStart.Decide(i);
            Assert.Equal(PorterStartStep.Launch, r.Step);
            Assert.True(r.ClearGaveUp);
        }

        [Fact]
        public void WalkRouteBegins()
        {
            var i = Base(); i.CanWalkOut = true;
            Assert.Equal(PorterStartStep.Begin, PorterStart.Decide(i).Step);
        }

        [Fact]
        public void BraveIgnoresMonsterNotAfterIt()
        {
            var i = Base(); i.Brave = true; i.MonsterNear = true; i.Targeted = false;
            Assert.Equal(PorterStartStep.Launch, PorterStart.Decide(i).Step);
        }

        [Fact]
        public void BraveTargetedBlocksWithReason()
        {
            var i = Base(); i.Brave = true; i.MonsterNear = true; i.Targeted = true;
            var r = PorterStart.Decide(i);
            Assert.Equal(PorterStartStep.Blocked, r.Step);
            Assert.NotEmpty(r.Reason);
        }

        [Fact]
        public void NotBraveMonsterNearBlocks()
        {
            var i = Base(); i.MonsterNear = true;
            Assert.Equal(PorterStartStep.Blocked, PorterStart.Decide(i).Step);
        }

        [Fact]
        public void LaunchBusyBlocksWithThatReason()
        {
            var i = Base(); i.LaunchBusy = "hopping";
            var r = PorterStart.Decide(i);
            Assert.Equal(PorterStartStep.Blocked, r.Step);
            Assert.Contains("hopping", r.Reason);
        }

        [Fact]
        public void EmptyPileBlocksWithCount()
        {
            var i = Base(); i.PileCount = 0; i.NotedCount = 4;
            var r = PorterStart.Decide(i);
            Assert.Equal(PorterStartStep.Blocked, r.Step);
            Assert.Contains("4 noted", r.Reason);
        }

        [Fact]
        public void EveryBlockHasAReason()
        {
            bool[] b = { false, true };
            foreach (var gave in b) foreach (var home in b) foreach (var brave in b) foreach (var tar in b) foreach (var near in b)
            foreach (var aboard in b) foreach (var walk in b) foreach (var on in b) foreach (var big in b)
            foreach (var pile in new[] { 0, 2 }) foreach (var busy in new[] { "", "floating" })
            {
                var r = PorterStart.Decide(new PorterStartInput
                {
                    Open = true, WanderOn = true, GaveUp = gave, Home = home, Brave = brave, Targeted = tar, MonsterNear = near,
                    Aboard = aboard, CanWalkOut = walk, LaunchOn = on, TooBig = big, PileCount = pile, LaunchBusy = busy,
                });
                if (r.Step == PorterStartStep.Blocked) Assert.False(string.IsNullOrEmpty(r.Reason));
            }
        }
    
        [Fact]
        public void TooBigOpensTheDropshipWithAnEmptyPile()
        {
            var i = Base(); i.Aboard = false; i.TooBig = true; i.PileCount = 0; i.NotedCount = 0; i.OpenDropship = true;
            Assert.Equal(PorterStartStep.OpenDropship, PorterStart.Decide(i).Step);
        }

        [Fact]
        public void GrownPorterOpensTheDropshipToo()
        {
            var i = Base(); i.Aboard = false; i.TooBig = false; i.PileCount = 0; i.NotedCount = 0; i.OpenDropship = true;
            Assert.Equal(PorterStartStep.OpenDropship, PorterStart.Decide(i).Step);
        }

        [Fact]
        public void GrownPorterAboardLaunchesFirst()
        {
            var i = Base(); i.Aboard = true; i.CanWalkOut = false; i.LaunchOn = true; i.TooBig = false; i.PileCount = 0; i.OpenDropship = true;
            Assert.Equal(PorterStartStep.Launch, PorterStart.Decide(i).Step);
        }

        [Fact]
        public void AMonsterStillBlocksTheOpening()
        {
            var i = Base(); i.Aboard = false; i.TooBig = true; i.OpenDropship = true; i.MonsterNear = true;
            Assert.Equal(PorterStartStep.Blocked, PorterStart.Decide(i).Step);
        }
}
}
