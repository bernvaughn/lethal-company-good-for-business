using System.Collections.Generic;
using GoodForBusiness.Logic;
using Xunit;

namespace GoodForBusiness.Tests
{
    public class ParadeRulesTests
    {
        private static ParadeFacts Idle(ulong id, float size = 1f) => new ParadeFacts
        {
            Grown = true, ShipLanded = true, Resting = true, Id = id, Size = size, Radius = size * 0.5f,
        };

        [Theory]
        [InlineData("Out, grown, Resting")]
        [InlineData("Idle, giant, Walking")]
        [InlineData("?")]
        [InlineData("")]
        public void AHopOfTheLeaderKeepsTheParade(string cause) =>
            Assert.False(ParadeRules.LeavesParade(ParadeRules.HopReasonFor(cause)));

        [Fact]
        public void APlainHopReasonKeepsTheParade() => Assert.False(ParadeRules.LeavesParade(ParadeRules.HopReason));

        [Theory]
        [InlineData("base launches")]
        [InlineData("base grabbed")]
        [InlineData("base floats")]
        [InlineData("base teleported")]
        [InlineData("base super jump")]
        [InlineData("base joins the chain")]
        [InlineData("base held")]
        [InlineData("BaseJob")]
        [InlineData("base hopsicle")]
        public void EveryOtherReasonTakesASlimeOutOfTheParade(string why) => Assert.True(ParadeRules.LeavesParade(why));

        [Fact]
        public void AnAbsentReasonLeavesTheParade() => Assert.True(ParadeRules.LeavesParade(null));

        [Fact]
        public void AnIdleGrownSlimeMayJoin() => Assert.True(ParadeRules.MayJoin(Idle(1)));

        [Fact]
        public void EachBusyFlagRefusesJoining()
        {
            var bad = new List<ParadeFacts>();
            var b = Idle(1);
            b.Grown = false; bad.Add(b);
            b = Idle(1); b.Dead = true; bad.Add(b);
            b = Idle(1); b.HasJob = true; bad.Add(b);
            b = Idle(1); b.MonsterNear = true; bad.Add(b);
            b = Idle(1); b.InFacility = true; bad.Add(b);
            b = Idle(1); b.Aboard = true; bad.Add(b);
            b = Idle(1); b.InHull = true; bad.Add(b);
            b = Idle(1); b.ShipLanded = false; bad.Add(b);
            b = Idle(1); b.Recall = true; bad.Add(b);
            b = Idle(1); b.Resting = false; bad.Add(b);
            b = Idle(1); b.Hopping = true; bad.Add(b);
            b = Idle(1); b.Floating = true; bad.Add(b);
            b = Idle(1); b.InChain = true; bad.Add(b);
            b = Idle(1); b.Launching = true; bad.Add(b);
            b = Idle(1); b.Held = true; bad.Add(b);
            b = Idle(1); b.Scared = true; bad.Add(b);
            b = Idle(1); b.HurtRecent = true; bad.Add(b);
            b = Idle(1); b.Fed = true; bad.Add(b);
            b = Idle(1); b.Napping = true; bad.Add(b);
            b = Idle(1); b.Stacked = true; bad.Add(b);
            foreach (var f in bad) Assert.False(ParadeRules.MayJoin(f));
        }

        [Fact]
        public void OrderPutsTheLargestFirstThenTheLowerId()
        {
            var list = new List<ParadeMember>
            {
                new ParadeMember(1f, 0.5f, 9), new ParadeMember(2f, 1f, 7), new ParadeMember(1f, 0.5f, 3), new ParadeMember(3f, 1.5f, 8),
            };
            ParadeRules.Order(list);
            Assert.Equal(new ulong[] { 8, 7, 3, 9 }, new[] { list[0].Id, list[1].Id, list[2].Id, list[3].Id });
        }

        [Fact]
        public void PickTakesTheNearestUpToFiveAndNeedsThreeInAll()
        {
            var cands = new List<ParadeCandidate>();
            for (int i = 0; i < 8; i++) cands.Add(new ParadeCandidate(Idle((ulong)(10 + i)), 1f + i));
            var picked = new List<int>();
            int n = ParadeRules.Pick(Idle(1), cands, picked);
            Assert.Equal(ParadeRules.MaxMembers, n);
            Assert.Equal(new[] { 0, 1, 2, 3, 4 }, picked);
            var two = new List<ParadeCandidate> { cands[0] };
            Assert.Equal(0, ParadeRules.Pick(Idle(1), two, picked));
            Assert.Empty(picked);
        }

        [Fact]
        public void PickIgnoresFarAndBusySlimes()
        {
            var busy = Idle(11); busy.HasJob = true;
            var cands = new List<ParadeCandidate>
            {
                new ParadeCandidate(Idle(10), 2f), new ParadeCandidate(busy, 1f), new ParadeCandidate(Idle(12), ParadeRules.GatherMeters + 0.1f),
            };
            Assert.Equal(0, ParadeRules.Pick(Idle(1), cands, new List<int>()));
        }

        [Fact]
        public void EveryLeaveReasonHasAFact()
        {
            Assert.Equal(ParadeLeave.None, ParadeRules.BreakReason(Idle(1)));
            var f = Idle(1); f.Held = true; Assert.Equal(ParadeLeave.Held, ParadeRules.BreakReason(f));
            f = Idle(1); f.Recall = true; Assert.Equal(ParadeLeave.Recall, ParadeRules.BreakReason(f));
            f = Idle(1); f.ShipLanded = false; Assert.Equal(ParadeLeave.TakeOff, ParadeRules.BreakReason(f));
            f = Idle(1); f.Dead = true; Assert.Equal(ParadeLeave.Despawn, ParadeRules.BreakReason(f));
            f = Idle(1); f.Scared = true; Assert.Equal(ParadeLeave.Scared, ParadeRules.BreakReason(f));
            f = Idle(1); f.HurtRecent = true; Assert.Equal(ParadeLeave.Hurt, ParadeRules.BreakReason(f));
            f = Idle(1); f.Fed = true; Assert.Equal(ParadeLeave.Fed, ParadeRules.BreakReason(f));
            f = Idle(1); f.MonsterNear = true; Assert.Equal(ParadeLeave.Danger, ParadeRules.BreakReason(f));
            f = Idle(1); f.HasJob = true; Assert.Equal(ParadeLeave.Job, ParadeRules.BreakReason(f));
            f = Idle(1); f.Aboard = true; Assert.Equal(ParadeLeave.BadPlace, ParadeRules.BreakReason(f));
            f = Idle(1); f.InHull = true; Assert.Equal(ParadeLeave.BadPlace, ParadeRules.BreakReason(f));
            f = Idle(1); f.InFacility = true; Assert.Equal(ParadeLeave.BadPlace, ParadeRules.BreakReason(f));
        }

        [Fact]
        public void TheFirstMatchingReasonWins()
        {
            var f = Idle(1); f.HasJob = true; f.MonsterNear = true; f.Scared = true;
            Assert.Equal(ParadeLeave.Scared, ParadeRules.BreakReason(f));
            f.Recall = true;
            Assert.Equal(ParadeLeave.Recall, ParadeRules.BreakReason(f));
        }

        [Fact]
        public void RoomOkRefusesEachBadPlace()
        {
            const float r = 0.8f;
            Assert.True(ParadeRules.RoomOk(5f, r, false, 10f, 20f, false, false, false));
            Assert.False(ParadeRules.RoomOk(r + ParadeRules.RoomMargin - 0.01f, r, false, 10f, 20f, false, false, false)); // too narrow for the largest
            Assert.False(ParadeRules.RoomOk(5f, r, true, 10f, 20f, false, false, false)); // bridge
            Assert.False(ParadeRules.RoomOk(5f, r, false, ParadeRules.HullClear - 0.1f, 20f, false, false, false)); // the ship hull
            Assert.False(ParadeRules.RoomOk(5f, r, false, 10f, ParadeRules.DoorClear - 0.1f, false, false, false)); // a doorway
            Assert.False(ParadeRules.RoomOk(5f, r, false, 10f, 20f, true, false, false)); // the ship below
            Assert.False(ParadeRules.RoomOk(5f, r, false, 10f, 20f, false, true, false)); // a keep-clear circle
            Assert.False(ParadeRules.RoomOk(5f, r, false, 10f, 20f, false, false, true)); // blocked by another mod
        }

        [Fact]
        public void RoomGrowsWithTheLargestMember()
        {
            Assert.True(ParadeRules.RoomOk(2f, 1f, false, 10f, 20f, false, false, false));
            Assert.False(ParadeRules.RoomOk(2f, 1.6f, false, 10f, 20f, false, false, false));
        }

        [Fact]
        public void SpacingIsAboutOneBodyLength()
        {
            Assert.Equal(1.3f, ParadeRules.Spacing(0.5f, 0.5f), 3);
            Assert.Equal(0f, ParadeRules.DistanceBehind(new[] { 0.5f, 0.5f }, 0));
            Assert.Equal(1.3f + 1.3f, ParadeRules.DistanceBehind(new[] { 0.5f, 0.5f, 0.5f }, 2), 3);
        }

        [Fact]
        public void AFollowerRipplesAfterTheOneAheadLanded()
        {
            Assert.False(ParadeRules.MayStep(true, 5f));
            Assert.False(ParadeRules.MayStep(false, ParadeRules.RippleSeconds - 0.01f));
            Assert.True(ParadeRules.MayStep(false, ParadeRules.RippleSeconds));
        }

        [Fact]
        public void AStepIsClampedToTheMaxHopAndSkipsTinyGaps()
        {
            Assert.False(ParadeRules.StepPoint((0, 0), (0.2f, 0), 3f, out _));
            Assert.True(ParadeRules.StepPoint((0, 0), (10, 0), 3f, out var p));
            Assert.Equal(3f, p.x, 3);
            Assert.True(ParadeRules.StepPoint((0, 0), (2, 0), 3f, out p));
            Assert.Equal(2f, p.x, 3);
        }

        [Fact]
        public void LeaderWaitsForALaggingTail()
        {
            Assert.False(ParadeRules.LeaderWaits(ParadeRules.LeaderWaitMeters));
            Assert.True(ParadeRules.LeaderWaits(ParadeRules.LeaderWaitMeters + 0.1f));
        }

        [Fact]
        public void AFollowerIsLostWhenFarOrAfterThreeMisses()
        {
            Assert.False(ParadeRules.IsLost(3f, 2));
            Assert.True(ParadeRules.IsLost(3f, ParadeRules.MaxFailedSteps));
            Assert.True(ParadeRules.IsLost(ParadeRules.LostMeters + 0.1f, 0));
        }

        [Fact]
        public void TheLargestRemainingSlimeLeadsAfterTheLeaderLeaves()
        {
            var line = new List<ParadeMember>
            {
                new ParadeMember(3f, 1.5f, 1), new ParadeMember(2f, 1f, 2), new ParadeMember(2f, 1f, 3), new ParadeMember(1f, 0.5f, 4),
            };
            ParadeRules.Order(line);
            line.RemoveAt(ParadeRules.NextLeader(line)); // the old leader leaves
            Assert.Equal(0, ParadeRules.NextLeader(line));
            Assert.Equal(2UL, line[0].Id);
            Assert.False(ParadeRules.Ends(line.Count));
            line.RemoveAt(0);
            Assert.False(ParadeRules.Ends(line.Count));
            line.RemoveAt(0);
            Assert.True(ParadeRules.Ends(line.Count));
            Assert.Equal(-1, ParadeRules.NextLeader(new List<ParadeMember>()));
        }

        [Fact]
        public void TheLeaderArrivesWhenRestingNearTheGoal()
        {
            Assert.True(ParadeRules.Arrived(1f, true));
            Assert.False(ParadeRules.Arrived(1f, false));
            Assert.False(ParadeRules.Arrived(ParadeRules.ArriveMeters + 0.1f, true));
        }

        [Fact]
        public void TheGoalMustLieInsideEveryWanderCircle()
        {
            var anchors = new List<(float, float)> { (0, 0), (10, 0) };
            Assert.True(ParadeRules.InsideAll((5, 0), anchors, new List<float> { 20f, 20f }));
            Assert.False(ParadeRules.InsideAll((25, 0), anchors, new List<float> { 20f, 40f }));
            Assert.True(ParadeRules.GoalBand(20f));
            Assert.False(ParadeRules.GoalBand(5f));
            Assert.False(ParadeRules.GoalBand(45f));
        }

        [Fact]
        public void ANewLeaderInTheMiddleStartsAtTheRightCorner()
        {
            var corners = new List<(float, float)> { (0, 0), (10, 0), (10, 10), (20, 10) };
            Assert.Equal(1, ParadeRules.NextCorner((8, 0), corners));
            Assert.Equal(2, ParadeRules.NextCorner((10, 8), corners));
            Assert.Equal(-1, ParadeRules.NextCorner((0, 0), new List<(float, float)>()));
        }

        [Fact]
        public void FormRollAndRetryAreInBand()
        {
            Assert.True(ParadeRules.Forms(0f));
            Assert.False(ParadeRules.Forms(0.99f));
            Assert.Equal(ParadeRules.TryMin, ParadeRules.NextTry(0f));
            Assert.Equal(ParadeRules.TryMax, ParadeRules.NextTry(2f));
            Assert.True(ParadeRules.TimedOut(ParadeRules.MaxSeconds));
        }
    }
}
