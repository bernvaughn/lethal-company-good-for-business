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
            var d = HurtNote.Samples(HurtNote.StartHz(1, 3));
            Assert.Equal((int)(HurtNote.SampleRate * HurtNote.Seconds), d.Length);
            float peak = d.Max(System.Math.Abs);
            Assert.InRange(peak, 0.5f, HurtNote.Peak);
            Assert.Equal(0f, d[0]);
            Assert.Equal(0f, d[d.Length - 1]);
        }

        [Fact]
        public void NoteFalls()
        {
            var d = HurtNote.Samples(HurtNote.StartHz(0, 3));
            int h = d.Length / 2;
            Assert.True(Crossings(d, 0, h) > Crossings(d, h, d.Length));
        }

        [Fact]
        public void PitchByStage()
        {
            Assert.Equal(900f, HurtNote.StartHz(0, 3), 0.5f);
            Assert.Equal(500f, HurtNote.StartHz(3, 3), 0.5f);
            Assert.True(HurtNote.StartHz(0, 3) > HurtNote.StartHz(1, 3));
            Assert.True(HurtNote.StartHz(1, 3) > HurtNote.StartHz(2, 3));
            Assert.True(HurtNote.StartHz(2, 3) > HurtNote.StartHz(3, 3));
            Assert.Equal(HurtNote.StartHz(3, 3), HurtNote.StartHz(9, 3));
            Assert.Equal(HurtNote.StartHz(0, 3), HurtNote.StartHz(-4, 3));
            Assert.Equal(900f, HurtNote.StartHz(2, 0));
        }

        [Fact]
        public void Reach()
        {
            Assert.Equal(25f, HurtNote.MaxDistance);
            Assert.Equal(3f, HurtNote.MinDistance);
            Assert.Equal(0.1f, HurtNote.DelaySeconds);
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
            Assert.Equal(0.8f, HurtNote.VolumeDefault);
            Assert.Equal(0f, HurtNote.VolumeMin);
            Assert.Equal(1f, HurtNote.VolumeMax);
        }
    }
}
