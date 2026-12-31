using System;
using GoodForBusiness.Logic;
using Xunit;

namespace GoodForBusiness.Tests
{
    public class ClearSpotsTests
    {
        private static float D((float x, float z) a, (float x, float z) b) => (float)Math.Sqrt((a.x - b.x) * (a.x - b.x) + (a.z - b.z) * (a.z - b.z));

        [Fact]
        public void StartsAtTheStartAndGoesOutward()
        {
            var c = ClearSpots.Candidates((0, 0), 0.35f, 3f, (-10, -10), (10, 10), 0.2f, null, 0f);
            Assert.Equal((0f, 0f), c[0]);
            float last = 0f;
            foreach (var p in c)
            {
                float d = D((0, 0), p);
                Assert.True(d >= last - 0.001f);
                last = d;
            }
        }

        [Fact]
        public void StaysInsideBoxByRadius()
        {
            var c = ClearSpots.Candidates((0, 0), 0.35f, 5f, (-2, -2), (2, 2), 0.5f, null, 0f);
            Assert.NotEmpty(c);
            foreach (var p in c) Assert.True(Math.Abs(p.x) <= 1.5f + 0.001f && Math.Abs(p.z) <= 1.5f + 0.001f);
        }

        [Fact]
        public void SkipsTheDoorKeepOut()
        {
            var c = ClearSpots.Candidates((0, 0), 0.35f, 4f, (-10, -10), (10, 10), 0.2f, (0, 0), 1.5f);
            Assert.NotEmpty(c);
            foreach (var p in c) Assert.True(D((0, 0), p) > 1.5f);
        }

        [Fact]
        public void ClaimsBlockOverlap()
        {
            var claims = new SpotClaims();
            Assert.True(claims.IsFree(0, 0, 0.3f));
            claims.Claim(0, 0, 0.3f);
            Assert.False(claims.IsFree(0.4f, 0, 0.3f));
            Assert.True(claims.IsFree(0.7f, 0, 0.3f));
            claims.Clear();
            Assert.True(claims.IsFree(0, 0, 0.3f));
        }

        [Fact]
        public void NoStepGivesNoSpots() =>
            Assert.Empty(ClearSpots.Candidates((0, 0), 0f, 3f, (-1, -1), (1, 1), 0.1f, null, 0f));

        [Fact]
        public void ArrivalAnchorsSpreadFarthestFirst()
        {
            var door = (5f, 0f);
            var a = ArrivalSpread.Anchors((-5, -3), (5, 3), door, 0.5f, 2f);
            Assert.NotEmpty(a);
            float last = float.MaxValue;
            foreach (var p in a)
            {
                Assert.InRange(p.x, -4.5f - 0.001f, 4.5f + 0.001f);
                Assert.InRange(p.z, -2.5f - 0.001f, 2.5f + 0.001f);
                Assert.True(D(p, door) > 2f);
                float d = D(p, door);
                Assert.True(d <= last + 0.001f);
                last = d;
            }
            for (int i = 0; i < a.Count; i++)
                for (int j = i + 1; j < a.Count; j++)
                    Assert.True(D(a[i], a[j]) >= 1.3f - 0.001f);
        }

        [Fact]
        public void PickCountsOnlyCostlyChecksAgainstTheLimit()
        {
            var list = new System.Collections.Generic.List<(float x, float z)>();
            for (int i = 0; i < 500; i++) list.Add((i, 0));
            int costlyCalls = 0;
            int idx = ClearSpots.Pick(list, c => c.x >= 400, c => { costlyCalls++; return c.x == 450; }, 100);
            Assert.Equal(450, idx);
            Assert.Equal(51, costlyCalls);
            Assert.Equal(-1, ClearSpots.Pick(list, c => c.x >= 400, c => c.x == 450, 10));
        }
    }
}
