using GoodForBusiness.Logic;
using Xunit;

namespace GoodForBusiness.Tests
{
    public class FloorSearchGateTests
    {
        [Fact]
        public void BackoffGrowsThenCaps()
        {
            var b = new FloorSearchBackoff();
            Assert.Equal(1f, b.Failed());
            Assert.Equal(2f, b.Failed());
            Assert.Equal(4f, b.Failed());
            Assert.Equal(8f, b.Failed());
            Assert.Equal(FloorSearchBackoff.Cap, b.Failed());
            Assert.Equal(FloorSearchBackoff.Cap, b.Failed());
        }

        [Fact]
        public void ResetStartsOver()
        {
            var b = new FloorSearchBackoff();
            b.Failed(); b.Failed(); b.Failed();
            b.Reset();
            Assert.Equal(0, b.Failures);
            Assert.Equal(1f, b.Failed());
        }

        [Fact]
        public void OnlyAFewSearchesStartInOneFrame()
        {
            var g = new FloorSearchGate();
            int started = 0;
            for (int i = 0; i < 48; i++) if (g.TryBegin(10)) started++;
            Assert.Equal(FloorSearchGate.PerFrame, started);
            Assert.True(g.TryBegin(11)); // the next frame starts again
        }

        [Fact]
        public void FortyEightIdleSlimesCostFewSearchesPerSecond()
        {
            // Every slime has a target it cannot jump to. Count the searches over a minute of 60 fps frames.
            var gate = new FloorSearchGate();
            var back = new FloorSearchBackoff[48];
            var next = new float[48];
            for (int i = 0; i < 48; i++) back[i] = new FloorSearchBackoff();
            int searches = 0;
            for (int f = 0; f < 3600; f++)
            {
                float t = f / 60f;
                for (int i = 0; i < 48; i++)
                {
                    if (t < next[i]) continue;
                    if (!gate.TryBegin(f)) { next[i] = t + FloorSearchGate.RetrySeconds; continue; }
                    searches++;
                    next[i] = t + back[i].Failed();
                }
            }
            // With the old fixed 1 s retry this was 48 per second (2880). With the growing wait it is under a fifth of that.
            Assert.True(searches < 600, "searches in a minute: " + searches);
        }
    }
}
