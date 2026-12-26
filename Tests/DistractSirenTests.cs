using System;
using System.Linq;
using GoodForBusiness.Logic;
using Xunit;

namespace GoodForBusiness.Tests
{
    public class DistractSirenTests
    {
        [Fact]
        public void SirenDoesNotClipAndIsLouderThanTheChirp()
        {
            var s = DistractSiren.Samples();
            Assert.Equal((int)(DistractSiren.SampleRate * DistractSiren.Seconds), s.Length);
            Assert.All(s, x => Assert.InRange(x, -1f, 1f));
            Assert.True(s.Max(Math.Abs) > ScoutChirp.Samples().Max(Math.Abs));
            Assert.True(DistractSiren.Volume > ScoutChirp.Volume);
            Assert.Equal(0f, s[0], 3);
            Assert.Equal(0f, s[s.Length - 1]);
        }
    }
}
