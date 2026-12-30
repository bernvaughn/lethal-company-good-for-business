using GoodForBusiness.Logic;
using Xunit;

namespace GoodForBusiness.Tests
{
    public class LureEndTests
    {
        private static LureFacts Ok() => new LureFacts { Exists = true, Spawned = true, AiEnabled = true, Active = true, Drawn = true };

        [Fact]
        public void LiveMonsterKeepsTheLure() => Assert.Equal(LureEndReason.None, LureEnd.Check(Ok()));

        [Fact]
        public void EachReasonEndsTheLure()
        {
            var f = Ok(); f.Exists = false; Assert.Equal(LureEndReason.Gone, LureEnd.Check(f));
            f = Ok(); f.Spawned = false; Assert.Equal(LureEndReason.Gone, LureEnd.Check(f));
            f = Ok(); f.Dead = true; Assert.Equal(LureEndReason.Dead, LureEnd.Check(f));
            f = Ok(); f.AiEnabled = false; Assert.Equal(LureEndReason.Eaten, LureEnd.Check(f));
            f = Ok(); f.Active = false; Assert.Equal(LureEndReason.Dormant, LureEnd.Check(f));
            f = Ok(); f.Drawn = false; Assert.Equal(LureEndReason.NotDrawn, LureEnd.Check(f));
            f = Ok(); f.Angry = false; Assert.Equal(LureEndReason.Calm, LureEnd.Check(f));
            f = Ok(); f.Angry = true; Assert.Equal(LureEndReason.None, LureEnd.Check(f));
        }

        [Fact]
        public void DestroyedMonsterWinsOverOtherFacts()
        {
            var f = new LureFacts { Exists = false, Dead = true };
            Assert.Equal(LureEndReason.Gone, LureEnd.Check(f));
            f = Ok(); f.Dead = true; f.AiEnabled = false;
            Assert.Equal(LureEndReason.Dead, LureEnd.Check(f));
        }

        [Theory]
        [InlineData(LureEndReason.Gone, "the monster is gone (despawned)")]
        [InlineData(LureEndReason.Dead, "the monster is dead")]
        [InlineData(LureEndReason.Eaten, "the monster is disabled or eaten")]
        [InlineData(LureEndReason.Dormant, "the monster is dormant (hidden)")]
        [InlineData(LureEndReason.NotDrawn, "the monster is no longer a target")]
        [InlineData(LureEndReason.Calm, "the monster is calm")]
        [InlineData(LureEndReason.NoProgress, "no progress for 30 s")]
        public void ReasonText(LureEndReason r, string text) => Assert.Equal(text, r.Text());

        [Fact]
        public void NoProgressEndsOnceAfter30Seconds()
        {
            var p = new LureProgress();
            p.Begin(0f, 30f);
            Assert.False(p.Feed(29f, 30f, false));
            Assert.True(p.Feed(30f, 30f, false));
            Assert.False(p.Feed(31f, 30f, false));
        }

        [Fact]
        public void NearFollowAndContactResetTheTimer()
        {
            var p = new LureProgress();
            p.Begin(0f, 30f);
            Assert.False(p.Feed(25f, 12f, false)); // near
            Assert.False(p.Feed(50f, 30f, false)); // 25 s since near
            Assert.True(p.Feed(55f, 30f, false));

            p.Begin(0f, 30f);
            Assert.False(p.Feed(25f, 26f, false)); // follows by 4 m
            Assert.False(p.Feed(54f, 26f, false));
            Assert.True(p.Feed(55f, 26f, false));

            p.Begin(0f, 30f);
            Assert.False(p.Feed(29f, 30f, true)); // contact
            Assert.False(p.Feed(58f, 30f, false));
            Assert.True(p.Feed(59f, 30f, false));
        }

        [Fact]
        public void SmallJitterIsNotProgress()
        {
            var p = new LureProgress();
            p.Begin(0f, 30f);
            Assert.False(p.Feed(10f, 28f, false));
            Assert.False(p.Feed(20f, 29f, false));
            Assert.True(p.Feed(30f, 28.5f, false));
        }
    }
}
