using System.Collections.Generic;
using GoodForBusiness.Logic;
using Xunit;

namespace GoodForBusiness.Tests
{
    public class LastResortSpotsTests
    {
        private static List<(float x, float z)> Line(int n) { var l = new List<(float, float)>(); for (int i = 0; i < n; i++) l.Add((i, 0f)); return l; }

        [Fact]
        public void TakesTheNearestAcceptedCandidate()
        {
            var r = LastResortSpots.Assign(new[] { 1f }, Line(50), 1f, (i, k) => k >= 30);
            Assert.Equal(30, r[0]);
        }

        [Fact]
        public void TwoSlimesStayApart()
        {
            var r = LastResortSpots.Assign(new[] { 2f, 2f }, Line(50), 1f, (i, k) => true);
            Assert.Equal(0, r[0]);
            Assert.True(r[1] >= 5); // 2 + 2 + 1 metres
        }

        [Fact]
        public void NoGroundGivesMinusOne()
        {
            var r = LastResortSpots.Assign(new[] { 1f }, Line(10), 1f, (i, k) => false);
            Assert.Equal(-1, r[0]);
            Assert.Equal(-1, LastResortSpots.Assign(new[] { 1f }, new List<(float, float)>(), 1f, (i, k) => true)[0]);
        }

        [Fact]
        public void TestsAtMostTheCapPerSlime()
        {
            int calls = 0;
            LastResortSpots.Assign(new[] { 1f }, Line(500), 1f, (i, k) => { calls++; return false; });
            Assert.Equal(LastResortSpots.MaxTested, calls);
        }

        [Fact]
        public void DueAtLimitOrAfterTheWait()
        {
            Assert.False(LastResortSpots.Due(false, 10f));
            Assert.True(LastResortSpots.Due(true, 0f));
            Assert.True(LastResortSpots.Due(false, LastResortSpots.WaitSeconds));
        }

        [Fact]
        public void GroundWithinIsNearestFirst()
        {
            var g = ProbeGrid.Build(10, 1f, 0f, 0f, 0f, 0f, (ix, iz) => new ProbeCell { Hit = true, Y = 0f, NormalY = 1f });
            var l = g.GroundWithin(0f, 0f, 3f);
            Assert.NotEmpty(l);
            float prev = 0f;
            foreach (var c in l) { float d = c.x * c.x + c.z * c.z; Assert.True(d >= prev); Assert.True(d <= 9f); prev = d; }
        }
    }
}

namespace GoodForBusiness.Tests
{
    public class RestWidenTests
    {
        [Fact]
        public void WidensByStepAndCaps()
        {
            Assert.Equal(30f, System.Math.Min(RestWiden.MaxMeters, 3 * RestWiden.StepMeters));
            Assert.Equal(RestWiden.MaxMeters, System.Math.Min(RestWiden.MaxMeters, 100 * RestWiden.StepMeters));
        }
    }
}
