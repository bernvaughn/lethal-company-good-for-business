using System;
using GoodForBusiness.Logic;
using Xunit;

namespace GoodForBusiness.Tests
{
    public class EjectSoundsTests
    {
        [Fact]
        public void TheLengthsAreRight()
        {
            Assert.Equal((int)(EjectSounds.SampleRate * EjectSounds.StretchSeconds), EjectSounds.StretchCreak().Length);
            Assert.Equal((int)(EjectSounds.SampleRate * EjectSounds.PopSeconds), EjectSounds.CorkPop().Length);
        }

        [Fact]
        public void ThePeaksAreLoudAndNeverClip()
        {
            foreach (var clip in new[] { EjectSounds.StretchCreak(), EjectSounds.CorkPop() })
            {
                float max = 0f;
                foreach (var v in clip) { Assert.False(float.IsNaN(v) || float.IsInfinity(v)); max = Math.Max(max, Math.Abs(v)); }
                Assert.InRange(max, 0.8f, 1f);
            }
        }

        [Fact]
        public void TheCreakPitchRises()
        {
            var c = EjectSounds.StretchCreak();
            int q = c.Length / 4;
            Assert.True(Crossings(c, 3 * q, 4 * q - 300) > Crossings(c, 300, q) * 1.5);
        }

        private static int Crossings(float[] d, int from, int to)
        {
            int n = 0;
            for (int i = from + 1; i < to; i++) if ((d[i - 1] < 0) != (d[i] < 0)) n++;
            return n;
        }
    }
}
