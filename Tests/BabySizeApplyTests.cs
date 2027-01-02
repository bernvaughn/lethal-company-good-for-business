using GoodForBusiness.Logic;
using System;
using Xunit;

namespace GoodForBusiness.Tests
{
    public class BabySizeApplyTests
    {
        private static int Run(float lossy, float jitter, int frames, bool tolerant)
        {
            var rng = new Random(7);
            float last = float.NaN;
            int applies = 0;
            for (int i = 0; i < frames; i++)
            {
                float l = lossy * (1f + ((float)rng.NextDouble() * 2f - 1f) * jitter);
                float k = 0.67f * (1f / l);
                bool same = tolerant ? SizeStep.SameBox(float.IsNaN(last) ? 0f : last, k) : k == last;
                if (same) continue;
                last = k;
                applies++;
            }
            return applies;
        }

        [Fact]
        public void HeldBabyAppliesOnce()
        {
            Assert.Equal(1, Run(0.5f, 1e-6f, 3600, true));
            Assert.True(Run(0.5f, 1e-6f, 3600, false) > 10);
        }

        [Fact]
        public void ConstantBabyAppliesOnce() => Assert.Equal(1, Run(0.5f, 0f, 3600, true));

        [Fact]
        public void RealChangeAppliesAgain()
        {
            Assert.True(SizeStep.SameBox(1f, 1.0005f));
            Assert.False(SizeStep.SameBox(1f, 2f));
            Assert.False(SizeStep.SameBox(0f, 1f));
        }
    }
}
