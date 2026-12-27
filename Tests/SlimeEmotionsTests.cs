using GoodForBusiness.Logic;
using Xunit;

namespace GoodForBusiness.Tests
{
    public class SlimeEmotionsTests
    {
        private static readonly SlimeEmotion[] Others =
            { SlimeEmotion.Excited, SlimeEmotion.Sad, SlimeEmotion.Scared, SlimeEmotion.Hurt };

        [Fact]
        public void DefaultIsHappy()
        {
            Assert.Equal(SlimeEmotion.Happy, new SlimeEmotionState().Current(0f));
            Assert.Equal(0, (int)SlimeEmotion.Happy);
        }

        [Fact]
        public void AllSubsetsPickHighestPriority()
        {
            var order = new[] { SlimeEmotion.Hurt, SlimeEmotion.Scared, SlimeEmotion.Sad, SlimeEmotion.Excited };
            for (int mask = 0; mask < 16; mask++)
            {
                var s = new SlimeEmotionState();
                for (int i = 0; i < 4; i++) if ((mask & (1 << i)) != 0) s.Set(Others[i], 0f);
                var want = SlimeEmotion.Happy;
                foreach (var e in order)
                {
                    int idx = System.Array.IndexOf(Others, e);
                    if ((mask & (1 << idx)) != 0) { want = e; break; }
                }
                Assert.Equal(want, s.Current(1f));
            }
        }

        [Fact]
        public void TimedExpiresUntimedStays()
        {
            var s = new SlimeEmotionState();
            s.Set(SlimeEmotion.Hurt, 10f, 3f);
            s.Set(SlimeEmotion.Sad, 10f);
            Assert.Equal(SlimeEmotion.Hurt, s.Current(12.9f));
            Assert.Equal(SlimeEmotion.Sad, s.Current(13f));
            Assert.Equal(SlimeEmotion.Sad, s.Current(1000f));
            s.Clear(SlimeEmotion.Sad);
            Assert.Equal(SlimeEmotion.Happy, s.Current(1000f));
        }

        [Fact]
        public void ResetKeepsLaterExpiry()
        {
            var s = new SlimeEmotionState();
            s.Set(SlimeEmotion.Scared, 0f, 10f);
            s.Set(SlimeEmotion.Scared, 1f, 2f);
            Assert.Equal(SlimeEmotion.Scared, s.Current(9f));
            s.Set(SlimeEmotion.Scared, 2f);
            Assert.Equal(SlimeEmotion.Scared, s.Current(500f));
            s.Set(SlimeEmotion.Scared, 3f, 1f);
            Assert.Equal(SlimeEmotion.Scared, s.Current(500f));
        }

        [Fact]
        public void HappyIsNoOp()
        {
            var s = new SlimeEmotionState();
            s.Set(SlimeEmotion.Happy, 0f);
            s.Clear(SlimeEmotion.Happy);
            Assert.Equal(SlimeEmotion.Happy, s.Current(0f));
        }

        [Theory]
        [InlineData(true, 10, false, false, true)]
        [InlineData(true, 0, false, false, false)]
        [InlineData(false, 10, false, false, false)]
        [InlineData(true, 10, true, false, false)]
        [InlineData(true, 10, false, true, false)]
        public void ExcitedByTruthTable(bool scrap, int value, bool egg, bool body, bool want)
        {
            Assert.Equal(want, SlimeEmotions.ExcitedBy(scrap, value, egg, body));
        }

        [Theory]
        [InlineData(false, false, 99f, false)]
        [InlineData(true, false, 4.9f, false)]
        [InlineData(true, false, 5f, true)]
        [InlineData(true, false, 8f, true)]
        [InlineData(true, true, 0f, true)]
        [InlineData(false, true, 0f, true)]
        public void FiredScaredRule(bool running, bool sucking, float t, bool want)
        {
            Assert.Equal(want, SlimeEmotions.FiredScared(running, sucking, t));
        }

        [Fact]
        public void RefreshedScaredStaysAndReturnsAfterClear()
        {
            var s = new SlimeEmotionState();
            float r = SlimeEmotions.FiredScaredRefreshSeconds;
            for (int i = 0; i < 6; i++)
            {
                float now = i * 0.25f;
                s.Set(SlimeEmotion.Scared, now, r);
                Assert.Equal(SlimeEmotion.Scared, s.Current(now));
            }
            s.Clear(SlimeEmotion.Scared);
            Assert.Equal(SlimeEmotion.Happy, s.Current(1.6f));
            s.Set(SlimeEmotion.Scared, 1.75f, r);
            Assert.Equal(SlimeEmotion.Scared, s.Current(1.75f));
        }

        [Theory]
        [InlineData(false, true, null, true)]
        [InlineData(true, false, null, false)]
        [InlineData(true, true, null, false)]
        [InlineData(false, false, 4.9f, true)]
        [InlineData(false, false, 5f, true)]
        [InlineData(false, false, 5.1f, false)]
        [InlineData(false, false, null, false)]
        public void BugScaredRule(bool player, bool bug, float? dist, bool want)
        {
            Assert.Equal(want, SlimeEmotions.BugScared(player, bug, dist));
        }

        [Fact]
        public void BugScaredLapsAfterBugLeaves()
        {
            var s = new SlimeEmotionState();
            s.Set(SlimeEmotion.Scared, 0f, SlimeEmotions.BugScaredRefreshSeconds);
            Assert.Equal(SlimeEmotion.Scared, s.Current(0.25f));
            Assert.Equal(SlimeEmotion.Happy, s.Current(0.6f));
        }
    }
}

namespace GoodForBusiness.Tests
{
    public class WatchingEmotionTests
    {
        [Fact]
        public void WatchingIsBelowScaredAndSadAndAboveExcited()
        {
            Assert.True(SlimeEmotions.Priority(SlimeEmotion.Watching) < SlimeEmotions.Priority(SlimeEmotion.Sad));
            Assert.True(SlimeEmotions.Priority(SlimeEmotion.Watching) < SlimeEmotions.Priority(SlimeEmotion.Scared));
            Assert.True(SlimeEmotions.Priority(SlimeEmotion.Watching) > SlimeEmotions.Priority(SlimeEmotion.Excited));
        }

        [Fact]
        public void ScaredBeatsWatchingInTheState()
        {
            var s = new SlimeEmotionState();
            s.Set(SlimeEmotion.Watching, 0f, 5f);
            Assert.Equal(SlimeEmotion.Watching, s.Current(1f));
            s.Set(SlimeEmotion.Scared, 1f, 3f);
            Assert.Equal(SlimeEmotion.Scared, s.Current(2f));
            Assert.Equal(SlimeEmotion.Watching, s.Current(4.5f));
        }

        [Fact]
        public void DanceHidesWatching() => Assert.Equal(SlimeEmotion.Happy, SlimeEmotions.Shown(SlimeEmotion.Watching, true));

        [Fact]
        public void WatchingFaceHasWideEyesAndAMouth()
        {
            bool eye = false, mouth = false;
            for (float v = 0f; v <= 1f; v += 0.01f)
                for (float u = 0f; u <= 1f; u += 0.01f)
                {
                    eye |= SlimeShape.IsEye(u, v, SlimeEmotion.Watching);
                    mouth |= SlimeShape.IsMouth(u, v, SlimeEmotion.Watching);
                }
            Assert.True(eye);
            Assert.True(mouth);
        }
    }
}
