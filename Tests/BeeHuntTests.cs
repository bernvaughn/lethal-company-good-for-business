using System.Collections.Generic;
using GoodForBusiness.Logic;
using Xunit;

namespace GoodForBusiness.Tests
{
    public class BeeHuntTests
    {
        private static HiveView Free(int id = 1) => new HiveView { Id = id, Exists = true, BeesAlive = true };
        private static List<HiveView> One(HiveView h) => new List<HiveView> { h };

        [Fact]
        public void TwoSlimesOneHive_OnlyFirstClaims()
        {
            var c = new BeeHuntClaims();
            var hives = One(Free());
            Assert.Equal(1, c.TryClaim(10, false, hives));
            Assert.Null(c.TryClaim(11, false, hives));
        }

        [Fact]
        public void SecondSlimeDayNotSpent_AndGetsHiveAfterFirstFails()
        {
            var c = new BeeHuntClaims();
            var hives = One(Free());
            c.TryClaim(10, false, hives);
            Assert.Null(c.TryClaim(11, false, hives));
            var taken = new HiveView { Id = 1, Exists = true, BeesAlive = true, Held = true };
            Assert.False(c.Finish(10, taken)); // first slime's day is not spent
            Assert.Equal(1, c.TryClaim(10, false, hives)); // and it may try again
        }

        [Fact]
        public void UsedToday_GetsNothing() => Assert.Null(new BeeHuntClaims().TryClaim(1, true, One(Free())));

        [Fact]
        public void HeldHive_NotClaimed() =>
            Assert.Null(new BeeHuntClaims().TryClaim(1, false, One(new HiveView { Id = 1, Exists = true, BeesAlive = true, Held = true })));

        [Fact]
        public void HiveInShip_NotClaimed() =>
            Assert.Null(new BeeHuntClaims().TryClaim(1, false, One(new HiveView { Id = 1, Exists = true, BeesAlive = true, InShip = true })));

        [Fact]
        public void NoBees_NotClaimed() =>
            Assert.Null(new BeeHuntClaims().TryClaim(1, false, One(new HiveView { Id = 1, Exists = true, BeesAlive = false })));

        [Fact]
        public void NoHive_NotClaimed()
        {
            Assert.Null(new BeeHuntClaims().TryClaim(1, false, One(new HiveView { Id = 1 })));
            Assert.Null(new BeeHuntClaims().TryClaim(1, false, new List<HiveView>()));
        }

        [Fact]
        public void FinishWithHiveStillFree_SpendsDay()
        {
            var c = new BeeHuntClaims();
            c.TryClaim(1, false, One(Free()));
            Assert.True(c.Finish(1, Free()));
        }

        [Fact]
        public void FinishWithHiveGone_DoesNotSpendDay()
        {
            var c = new BeeHuntClaims();
            c.TryClaim(1, false, One(Free()));
            Assert.False(c.Finish(1, new HiveView { Id = 1 }));
        }

        [Fact]
        public void FinishWithoutClaim_False() => Assert.False(new BeeHuntClaims().Finish(1, Free()));

        [Fact]
        public void Release_FreesHiveForOtherSlime()
        {
            var c = new BeeHuntClaims();
            var hives = One(Free());
            c.TryClaim(1, false, hives);
            c.Release(1);
            Assert.Equal(1, c.TryClaim(2, false, hives));
        }

        [Fact]
        public void Reset_ClearsClaims()
        {
            var c = new BeeHuntClaims();
            var hives = One(Free());
            c.TryClaim(1, false, hives);
            c.Reset();
            Assert.Equal(1, c.TryClaim(2, false, hives));
        }

        [Fact]
        public void SecondHiveGoesToSecondSlime()
        {
            var c = new BeeHuntClaims();
            var hives = new List<HiveView> { Free(1), Free(2) };
            Assert.Equal(1, c.TryClaim(10, false, hives));
            Assert.Equal(2, c.TryClaim(11, false, hives));
        }

        [Fact]
        public void TryClaimAll_TakesAllFreeSkipsBad()
        {
            var c = new BeeHuntClaims();
            var hives = new List<HiveView>
            {
                Free(1), Free(2),
                new HiveView { Id = 3, Exists = true, BeesAlive = true, Held = true },
                new HiveView { Id = 4, Exists = true, BeesAlive = true, InShip = true },
            };
            c.TryClaim(10, false, new List<HiveView> { Free(2) });
            var got = c.TryClaimAll(11, false, hives)!;
            Assert.Equal(new List<int> { 1 }, got);
        }

        [Fact]
        public void TryClaimAll_UsedTodayOrNone_Null()
        {
            var c = new BeeHuntClaims();
            Assert.Null(c.TryClaimAll(1, true, One(Free())));
            Assert.Null(c.TryClaimAll(1, false, new List<HiveView>()));
        }

        [Fact]
        public void TryClaimAll_TwoSlimesNeverShare()
        {
            var c = new BeeHuntClaims();
            var hives = new List<HiveView> { Free(1), Free(2) };
            Assert.Equal(2, c.TryClaimAll(10, false, hives)!.Count);
            Assert.Null(c.TryClaimAll(11, false, hives));
            Assert.Null(c.TryClaim(12, false, hives));
        }

        [Fact]
        public void FinishAll_ReturnsOnlyStillFree()
        {
            var c = new BeeHuntClaims();
            c.TryClaimAll(10, false, new List<HiveView> { Free(1), Free(2), Free(3) });
            var now = new List<HiveView> { Free(1), new HiveView { Id = 2, Exists = true, BeesAlive = true, Held = true } };
            Assert.Equal(new List<int> { 1 }, c.FinishAll(10, now));
            Assert.False(c.IsClaimed(1));
            Assert.Empty(c.FinishAll(10, now));
        }

        [Fact]
        public void ReleaseAndReset_ClearManyClaims()
        {
            var c = new BeeHuntClaims();
            c.TryClaimAll(10, false, One(Free()));
            c.Release(10);
            Assert.NotNull(c.TryClaimAll(11, false, One(Free())));
            c.Reset();
            Assert.False(c.IsClaimed(1));
        }
    }
}
