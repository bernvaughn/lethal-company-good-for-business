using System;
using System.Linq;
using GoodForBusiness.Logic;
using Xunit;

namespace GoodForBusiness.Tests
{
    public class SlimeHopTests
    {
        private static HopSettings S() => new HopSettings { IdleMin = 6, IdleMax = 15, HopsMin = 2, HopsMax = 5, Enabled = true };

        private static (float idle, int hops) Cycle(int seed)
        {
            var rng = new Random(seed);
            var sch = new HopSchedule();
            float t = 0;
            while (sch.Tick(0.1f, true, S(), rng) == HopEvent.None) t += 0.1f;
            int hops = 1;
            while (true)
            {
                sch.Landed();
                HopEvent e;
                do { e = sch.Tick(0.1f, true, S(), rng); } while (e == HopEvent.None && sch.IsHopping);
                if (e == HopEvent.StartHop) hops++; else break;
            }
            return (t, hops);
        }

        [Fact]
        public void IdleAndHopCountStayInRange()
        {
            for (int i = 0; i < 200; i++)
            {
                var (idle, hops) = Cycle(i);
                Assert.InRange(idle, 5.8f, 15.2f);
                Assert.InRange(hops, 2, 5);
            }
        }

        [Fact]
        public void BothEndsOfHopRangeAreReached()
        {
            var set = Enumerable.Range(0, 300).Select(i => Cycle(i).hops).ToHashSet();
            Assert.Contains(2, set);
            Assert.Contains(5, set);
        }

        [Fact]
        public void CannotHopKeepsIdle()
        {
            var rng = new Random(1);
            var sch = new HopSchedule();
            for (int i = 0; i < 1000; i++)
                Assert.Equal(HopEvent.None, sch.Tick(0.1f, false, S(), rng));
            Assert.False(sch.IsHopping);
        }

        [Fact]
        public void DisabledNeverHops()
        {
            var s = S(); s.Enabled = false;
            var rng = new Random(1);
            var sch = new HopSchedule();
            for (int i = 0; i < 1000; i++)
                Assert.Equal(HopEvent.None, sch.Tick(1f, true, s, rng));
        }

        [Fact]
        public void NoTargetEndsHopping()
        {
            var rng = new Random(2);
            var sch = new HopSchedule();
            while (sch.Tick(0.1f, true, S(), rng) == HopEvent.None) { }
            Assert.True(sch.IsHopping);
            sch.NoTarget();
            Assert.False(sch.IsHopping);
        }

        [Fact]
        public void NormalizeSwapsAndClamps()
        {
            var n = new HopSettings { IdleMin = 20, IdleMax = 5, HopsMin = 9, HopsMax = 0, Enabled = true }.Normalize();
            Assert.Equal(5f, n.IdleMin); Assert.Equal(20f, n.IdleMax);
            Assert.Equal(1, n.HopsMin); Assert.Equal(9, n.HopsMax);
            var big = new HopSettings { IdleMin = 1, IdleMax = 9999, HopsMin = 1, HopsMax = 99 }.Normalize();
            Assert.Equal(ConfigRules.IdleSecondsMax, big.IdleMax);
            Assert.Equal(ConfigRules.HopsCountMax, big.HopsMax);
        }

        [Fact]
        public void ArcIsZeroAtEndsAndPeaksInMiddle()
        {
            Assert.Equal(0f, HopArc.Height(0f, 0.25f));
            Assert.Equal(0f, HopArc.Height(1f, 0.25f));
            Assert.Equal(0.25f, HopArc.Height(0.5f, 0.25f), 4);
        }

        [Fact]
        public void CandidatesKeepDistanceAndFaceHeading()
        {
            var c = HopTargets.Candidates((1f, 1f), 0f, 0.5f, 0.9f, new Random(3));
            Assert.Equal(HopTargets.CandidateCount, c.Count);
            foreach (var p in c)
            {
                float d = (float)Math.Sqrt((p.x - 1) * (p.x - 1) + (p.z - 1) * (p.z - 1));
                Assert.InRange(d, 0.49f, 0.91f);
                Assert.True(p.z >= 1f - 0.001f);
            }
        }

        [Fact]
        public void ClearanceRejectsOverlaps()
        {
            var others = new[] { (0f, 0f, 0.4f) };
            Assert.False(HopTargets.IsClear((0.3f, 0f), 0.12f, others));
            Assert.True(HopTargets.IsClear((1f, 0f), 0.12f, others));
        }

        [Fact]
        public void BoxAndKeepOut()
        {
            Assert.True(HopTargets.InBox((1, 1), (0, 0), (2, 2), 0.2f));
            Assert.False(HopTargets.InBox((0.1f, 1), (0, 0), (2, 2), 0.2f));
            Assert.False(HopTargets.OutsideKeepOut((1, 0), (0, 0), 1.5f));
            Assert.True(HopTargets.OutsideKeepOut((2, 0), (0, 0), 1.5f));
        }

        [Theory]
        [InlineData(true, false, false, true)]
        [InlineData(false, true, false, true)]
        [InlineData(false, false, false, false)]
        [InlineData(true, true, true, false)]
        public void ShipIsStillTable(bool phase, bool landed, bool leaving, bool want) =>
            Assert.Equal(want, HopTargets.ShipIsStill(phase, landed, leaving));

        [Theory]
        [InlineData(9.8f, 9.0f, 1.5f, true)]   // far point: must get closer
        [InlineData(9.8f, 9.75f, 1.5f, false)] // far point: too little progress
        [InlineData(1.3f, 0.4f, 1.5f, true)]   // near point: a hop that lands close counts
        [InlineData(1.3f, 2.5f, 1.5f, true)]   // near point: a small overshoot counts
        [InlineData(1.3f, 4.0f, 1.5f, false)]  // near point: a hop away does not
        public void MakesProgressTable(float now, float after, float minHop, bool want) =>
            Assert.Equal(want, HopTargets.MakesProgress(now, after, minHop));
    }
}
