using System.Linq;
using GoodForBusiness.Logic;
using Xunit;

namespace GoodForBusiness.Tests
{
    public class HurtNoteTests
    {
        private static int Crossings(float[] d, int from, int to)
        {
            int c = 0;
            for (int i = from + 1; i < to; i++) if ((d[i - 1] < 0) != (d[i] < 0)) c++;
            return c;
        }

        [Fact]
        public void NoteShape()
        {
            var d = HurtNote.Samples(HurtNote.StartHz(1));
            Assert.Equal((int)(HurtNote.SampleRate * HurtNote.Seconds), d.Length);
            float peak = d.Max(System.Math.Abs);
            Assert.InRange(peak, 0.05f, HurtNote.Peak);
            Assert.Equal(0f, d[0]);
            Assert.Equal(0f, d[d.Length - 1]);
        }

        [Fact]
        public void NoteFalls()
        {
            var d = HurtNote.Samples(HurtNote.StartHz(0));
            int h = d.Length / 2;
            Assert.True(Crossings(d, 0, h) > Crossings(d, h, d.Length));
        }

        [Fact]
        public void BiggerSlimeIsLower()
        {
            Assert.True(HurtNote.StartHz(0) > HurtNote.StartHz(1));
            Assert.True(HurtNote.StartHz(1) > HurtNote.StartHz(2));
            Assert.True(HurtNote.StartHz(2) > HurtNote.StartHz(3));
            Assert.Equal(HurtNote.MinHz, HurtNote.StartHz(500));
            Assert.Equal(HurtNote.StartHz(0), HurtNote.StartHz(-4));
        }

        [Fact]
        public void GateLimitsOnePerSlime()
        {
            var g = new HurtSoundGate();
            Assert.True(g.TryStart(1, 10f));
            Assert.False(g.TryStart(1, 10.3f));
            Assert.True(g.TryStart(1, 10.5f));
        }

        [Fact]
        public void GateLimitsThreeInWindow()
        {
            var g = new HurtSoundGate();
            Assert.True(g.TryStart(1, 10f));
            Assert.True(g.TryStart(2, 10.1f));
            Assert.True(g.TryStart(3, 10.2f));
            Assert.False(g.TryStart(4, 10.3f));
            Assert.True(g.TryStart(4, 10.55f));
        }

        [Fact]
        public void GateResetClears()
        {
            var g = new HurtSoundGate();
            g.TryStart(1, 5f);
            g.Reset();
            Assert.True(g.TryStart(1, 5.1f));
        }

        [Fact]
        public void VolumeSetting()
        {
            Assert.Equal(0.3f, HurtNote.VolumeDefault);
            Assert.Equal(0f, HurtNote.VolumeMin);
            Assert.Equal(1f, HurtNote.VolumeMax);
        }
    }
}
