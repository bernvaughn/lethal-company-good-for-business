using System.Collections.Generic;
using GoodForBusiness.Logic;
using Xunit;

namespace GoodForBusiness.Tests
{
    public class TripRetryTests
    {
        private static TripHoldInput Base() => new TripHoldInput
        {
            MonsterDistance = 40f, GiveUpDistance = 6f, BackOffDistance = 25f, SecondsWaiting = 0f, RetryAfterSeconds = 15f, Retries = 0, RetryMax = 4,
        };

        private static TripHoldStep Step(TripHoldInput i) => TripRetry.Decide(i, out _);

        [Fact] public void NearMonster_BacksOff() { var i = Base(); i.MonsterDistance = 28f; Assert.Equal(TripHoldStep.BackOff, Step(i)); }
        [Fact] public void GiveUp_UsesFleeDistance_NotHalfTheBackOff() { var i = Base(); i.MonsterDistance = 12f; Assert.NotEqual(TripHoldStep.GiveUp, Step(i)); i.MonsterDistance = 5.9f; Assert.Equal(TripHoldStep.GiveUp, Step(i)); }
        [Fact] public void GiveUpDistanceZero_NeverGivesUpForMonsterClose() { var i = Base(); i.GiveUpDistance = 0f; i.MonsterDistance = 0.5f; Assert.NotEqual(TripHoldStep.GiveUp, Step(i)); }
        [Fact] public void BackOff_UsesKeepClearDistance() { var i = Base(); i.BackOffDistance = 10f; i.MonsterDistance = 14f; Assert.Equal(TripHoldStep.BackOff, Step(i)); i.MonsterDistance = 15f; Assert.Equal(TripHoldStep.Wait, Step(i)); }
        [Fact] public void BackOffEdge_IsTurnBackPlusMargin() { var i = Base(); i.MonsterDistance = 30f; Assert.Equal(TripHoldStep.Wait, Step(i)); }
        [Fact] public void OutsideMargin_Waits() { var i = Base(); i.SecondsWaiting = 14f; Assert.Equal(TripHoldStep.Wait, Step(i)); }
        [Fact] public void TimeUp_RouteClear_Retries() { var i = Base(); i.SecondsWaiting = 15f; i.RouteClear = true; Assert.Equal(TripHoldStep.Retry, Step(i)); }
        [Fact] public void TimeUp_OtherDoorClear_SwitchesDoor() { var i = Base(); i.SecondsWaiting = 15f; i.OtherDoorClear = true; Assert.Equal(TripHoldStep.RetryOtherDoor, Step(i)); }
        [Fact] public void TimeUp_RouteClearBeatsOtherDoor() { var i = Base(); i.SecondsWaiting = 15f; i.RouteClear = true; i.OtherDoorClear = true; Assert.Equal(TripHoldStep.Retry, Step(i)); }
        [Fact] public void TimeUp_Blocked_WaitsAgain() { var i = Base(); i.SecondsWaiting = 15f; Assert.Equal(TripHoldStep.WaitAgain, Step(i)); }

        [Fact]
        public void LastRetryBlocked_GivesUp()
        {
            var i = Base(); i.SecondsWaiting = 15f; i.Retries = 3;
            Assert.Equal(TripHoldStep.GiveUp, TripRetry.Decide(i, out var why));
            Assert.Equal(TripGiveUp.RetriesUsed, why);
        }

        [Theory]
        [InlineData(TripGiveUp.Hurt)]
        [InlineData(TripGiveUp.Chased)]
        [InlineData(TripGiveUp.HeadHomeTime)]
        [InlineData(TripGiveUp.Recall)]
        [InlineData(TripGiveUp.MonsterClose)]
        public void GivesUpFor(TripGiveUp reason)
        {
            var i = Base();
            switch (reason)
            {
                case TripGiveUp.Hurt: i.Hurt = true; break;
                case TripGiveUp.Chased: i.Chased = true; break;
                case TripGiveUp.HeadHomeTime: i.HeadHomeTime = true; break;
                case TripGiveUp.Recall: i.RecallActive = true; break;
                default: i.MonsterDistance = 5f; break;
            }
            Assert.Equal(TripHoldStep.GiveUp, TripRetry.Decide(i, out var why));
            Assert.Equal(reason, why);
        }

        [Fact] public void MonsterAtHalfTurnBack_DoesNotGiveUp() { var i = Base(); i.MonsterDistance = 12.5f; Assert.Equal(TripHoldStep.BackOff, Step(i)); }
        [Fact] public void RecallBeatsHurt() { var i = Base(); i.Hurt = true; i.RecallActive = true; TripRetry.Decide(i, out var why); Assert.Equal(TripGiveUp.Recall, why); }
        [Fact] public void RetryMaxZero_GivesUpAtOnce() { var i = Base(); i.RetryMax = 0; Assert.Equal(TripHoldStep.GiveUp, TripRetry.Decide(i, out var why)); Assert.Equal(TripGiveUp.RetriesUsed, why); }

        private static List<(float, float)> Route(params float[] xz)
        {
            var l = new List<(float, float)>();
            for (int k = 0; k + 1 < xz.Length; k += 2) l.Add((xz[k], xz[k + 1]));
            return l;
        }

        [Fact] public void RouteClear_ThreatNearMiddleSegment_Blocked() => Assert.False(TripRetry.RouteClear(Route(0, 0, 50, 0, 100, 0), Route(25, 10), 25f));
        [Fact] public void RouteClear_ThreatBeyondTurnBack_Clear() => Assert.True(TripRetry.RouteClear(Route(0, 0, 50, 0), Route(25, 40), 25f));
        [Fact] public void RouteClear_EmptyRoute_Clear() => Assert.True(TripRetry.RouteClear(Route(), Route(1, 1), 25f));
        [Fact] public void RouteClear_NoThreats_Clear() => Assert.True(TripRetry.RouteClear(Route(0, 0, 50, 0), Route(), 25f));

        [Fact]
        public void PickBackOff_TakesFarthestSafe()
        {
            var cands = Route(-5, 0, -10, 0, -3, 0);
            Assert.True(TripRetry.PickBackOff((0, 0), (10, 0), Route(), cands, 12f, out var spot));
            Assert.Equal((-10f, 0f), spot);
        }

        [Fact]
        public void PickBackOff_NoSafe_FallsBackToFarthest()
        {
            var players = Route(-10, 0);
            var cands = Route(-5, 0, -20, 0);
            Assert.True(TripRetry.PickBackOff((0, 0), (10, 0), players, cands, 12f, out var spot));
            Assert.Equal((-20f, 0f), spot);
        }

        [Fact] public void PickBackOff_NothingAddsDistance_False() => Assert.False(TripRetry.PickBackOff((0, 0), (10, 0), Route(), Route(5, 0, 8, 3), 12f, out _));

        [Fact]
        public void Lines_MatchTheSpec()
        {
            Assert.Equal("Slime waits (Monster, Scout): Trapdoor Spider 24.7 m, retry 1 of 4", TripRetry.WaitLine("Scout", "Trapdoor Spider", 24.7f, 1, 4));
            Assert.Equal("Slime retries (Scout): route clear", TripRetry.RetryLine("Scout"));
            Assert.Equal("Slime retries (Scout): route clear, by the fire exit", TripRetry.RetryLine("Scout", "fire exit"));
            Assert.Equal("Slime gives up (Scout): it was hurt", TripRetry.GiveUpLine("Scout", TripGiveUp.Hurt));
            Assert.Equal("Slime gives up (Scout): retried 4 times", TripRetry.GiveUpLine("Scout", TripGiveUp.RetriesUsed, 4));
        }
    }
}
