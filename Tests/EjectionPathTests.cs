using System;
using GoodForBusiness.Logic;
using Xunit;

namespace GoodForBusiness.Tests
{
    public class EjectionPathTests
    {
        private static readonly (float x, float y, float z) Start = (0f, 1f, 0f);
        private static readonly (float x, float y, float z) Door = (5f, 1f, 0f);
        private static readonly (float x, float y, float z) Space = (60f, 1f, 0f);

        private static float Dist((float x, float y, float z) a, (float x, float y, float z) b) =>
            (float)Math.Sqrt((a.x - b.x) * (a.x - b.x) + (a.y - b.y) * (a.y - b.y) + (a.z - b.z) * (a.z - b.z));

        [Fact]
        public void StartsAtStartPoint()
        {
            Assert.Equal(0f, Dist(Start, EjectionPath.Position(Start, Door, Space, true, 0f, 7)), 3);
            Assert.Equal(0f, Dist(Start, EjectionPath.Position(Start, Door, Space, false, 0f, 7)), 3);
        }

        [Fact]
        public void PassesTheDoorPoint()
        {
            var gate = EjectionPath.DoorPoint(Door, 7, 0.6f);
            var p = EjectionPath.Position(Start, Door, Space, true, EjectionPath.ToDoorSeconds, 7);
            Assert.Equal(0f, Dist(gate, p), 3);
            Assert.True(Dist(gate, Door) <= 0.6f * 1.5f);
        }

        [Fact]
        public void EndsPastTheDoorTowardSpace()
        {
            var p = EjectionPath.Position(Start, Door, Space, true, 8f, 7);
            Assert.True(p.x > Door.x + 5f);
        }

        [Fact]
        public void DeckStartNeverGoesBackToTheDoor()
        {
            var deck = (x: 8f, y: 1f, z: 0f); // beyond the door, toward space
            float prev = deck.x;
            for (float t = 0f; t <= 6f; t += 0.25f)
            {
                var p = EjectionPath.Position(deck, Door, Space, false, t, 3);
                Assert.True(p.x >= prev - 1e-4f);
                prev = p.x;
            }
        }

        [Fact]
        public void SameSeedSameResult()
        {
            Assert.Equal(EjectionPath.Position(Start, Door, Space, true, 3.3f, 42), EjectionPath.Position(Start, Door, Space, true, 3.3f, 42));
            Assert.Equal(EjectionPath.Tumble(2f, 42), EjectionPath.Tumble(2f, 42));
        }

        [Fact]
        public void DifferentSeedsSpreadAtTheDoor()
        {
            Assert.NotEqual(EjectionPath.DoorOffset(1, 0.6f), EjectionPath.DoorOffset(2, 0.6f));
            Assert.NotEqual(EjectionPath.Tumble(2f, 1), EjectionPath.Tumble(2f, 2));
        }

        [Theory]
        [InlineData(0f)]
        [InlineData(1f)]
        [InlineData(20f)]
        public void NoNaN(float t)
        {
            foreach (bool inside in new[] { true, false })
            {
                var p = EjectionPath.Position(Start, Start, Start, inside, t, 5);
                Assert.False(float.IsNaN(p.x) || float.IsNaN(p.y) || float.IsNaN(p.z));
                var r = EjectionPath.Tumble(t, 5);
                Assert.False(float.IsNaN(r.x) || float.IsNaN(r.y) || float.IsNaN(r.z));
            }
        }
    }
}
