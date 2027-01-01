using GoodForBusiness.Logic;
using Xunit;

namespace GoodForBusiness.Tests
{
    public class DetailRulesTests
    {
        [Fact]
        public void PlainPastSixtyAndFullUnderFiftyFive()
        {
            Assert.False(DetailRules.WantLow(false, 59f, false, false));
            Assert.True(DetailRules.WantLow(false, 61f, false, false));
            Assert.True(DetailRules.WantLow(true, 56f, false, false));
            Assert.False(DetailRules.WantLow(true, 54f, false, false));
        }

        [Fact]
        public void AboardWithTheViewAboardIsAlwaysFull()
        {
            Assert.False(DetailRules.WantLow(true, 300f, true, true));
            Assert.True(DetailRules.WantLow(false, 300f, true, false));
        }

        [Fact]
        public void TheBlendMovesByAtMostDtOverBlendSecondsPerFrame()
        {
            float w = 1f, prev = w;
            const float dt = 1f / 60f;
            for (int i = 0; i < 20; i++)
            {
                w = DetailRules.Weight(w, true, dt);
                Assert.True(prev - w <= dt / DetailRules.BlendSeconds + 1e-5f);
                prev = w;
            }
            Assert.Equal(0f, w);
            for (int i = 0; i < 20; i++)
            {
                w = DetailRules.Weight(w, false, dt);
                Assert.True(w - prev <= dt / DetailRules.BlendSeconds + 1e-5f);
                prev = w;
            }
            Assert.Equal(1f, w);
        }

        [Fact]
        public void TheBlendTakesBlendSecondsFromPlainToFull()
        {
            float w = 0f;
            int frames = 0;
            while (w < 1f) { w = DetailRules.Weight(w, false, 1f / 60f); frames++; }
            Assert.InRange(frames, 6, 7);
        }

        [Fact]
        public void ACameraJumpOrSwitchForcesACheck()
        {
            Assert.True(DetailRules.CameraJumped(0, 0, 0, 0, 0, 0, true));
            Assert.True(DetailRules.CameraJumped(0, 0, 0, 6, 0, 0, false));
            Assert.False(DetailRules.CameraJumped(0, 0, 0, 1, 0, 0, false));
        }

        [Fact]
        public void EverySlimeIsCheckedOncePerPeriod()
        {
            int due = 0;
            float prev = 0f;
            for (int f = 1; f <= 600; f++)
            {
                float now = f / 60f;
                if (DetailRules.Due(42UL, prev, now)) due++;
                prev = now;
            }
            Assert.InRange(due, 39, 41); // 10 s at 4 checks a second
        }
    }
}
