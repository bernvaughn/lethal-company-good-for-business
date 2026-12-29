using System;
using System.Collections.Generic;
using System.Linq;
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

        private static float GateTime(EjectionPath.Lane lane) => lane.Delay + EjectionPath.ToDoorSeconds;

        private static EjectionPath.Lane Lane(int rank = 0, int count = 1, int seed = 7, bool outside = false) =>
            EjectionPath.Plan(rank, count, seed, 0.3f, outside);

        [Fact]
        public void StartsAtStartPoint()
        {
            Assert.Equal(0f, Dist(Start, EjectionPath.Position(Start, Door, Space, true, 0f, Lane())), 3);
            Assert.Equal(0f, Dist(Start, EjectionPath.Position(Start, Door, Space, false, 0f, Lane(outside: true))), 3);
        }

        [Fact]
        public void HoldsTheStartUntilItsLaunch()
        {
            var lane = Lane(5, 10);
            Assert.True(lane.Delay > 0f);
            Assert.Equal(0f, Dist(Start, EjectionPath.Position(Start, Door, Space, true, lane.Delay * 0.9f, lane)), 3);
        }

        [Fact]
        public void PassesItsGateNearTheDoor()
        {
            var lane = Lane(3, 10);
            var p = EjectionPath.Position(Start, Door, Space, true, GateTime(lane), lane);
            Assert.True(Dist(p, Door) <= EjectionPath.GateSpacing * 0.3f * (float)Math.Sqrt(10) + 0.01f);
        }

        [Fact]
        public void EndsPastTheDoorTowardSpace()
        {
            var p = EjectionPath.Position(Start, Door, Space, true, 8f, Lane());
            Assert.True(p.x > Door.x + 5f);
        }

        [Fact]
        public void DeckStartNeverGoesBackToTheDoor()
        {
            var deck = (x: 8f, y: 1f, z: 0f);
            var lane = Lane(outside: true);
            float prev = deck.x;
            for (float t = 0f; t <= 6f; t += 0.25f)
            {
                var p = EjectionPath.Position(deck, Door, Space, false, t, lane);
                Assert.True(p.x >= prev - 1e-4f);
                prev = p.x;
            }
        }

        [Fact]
        public void SameInputsSameResult()
        {
            Assert.Equal(EjectionPath.Plan(4, 20, 42, 0.3f, false), EjectionPath.Plan(4, 20, 42, 0.3f, false));
            var lane = Lane(4, 20, 42);
            Assert.Equal(EjectionPath.Position(Start, Door, Space, true, 3.3f, lane), EjectionPath.Position(Start, Door, Space, true, 3.3f, lane));
            Assert.Equal(EjectionPath.Tumble(2f, lane), EjectionPath.Tumble(2f, lane));
        }

        [Fact]
        public void RanksGetOwnDirectionsAndDelays()
        {
            var lanes = Enumerable.Range(0, 60).Select(i => EjectionPath.Plan(i, 60, 100 + i, 0.3f, false)).ToArray();
            Assert.Equal(60, lanes.Select(l => (l.DirU, l.DirV)).Distinct().Count());
            Assert.Equal(60, lanes.Select(l => l.Delay).Distinct().Count());
            Assert.True(lanes.Max(l => l.Delay) <= EjectionPath.MaxStaggerSeconds + 1e-4f);
        }

        [Fact]
        public void TumbleIsSlowAndConstant()
        {
            var lane = Lane(0, 5, 9);
            Assert.True(Math.Abs(lane.Spin.x) <= 60f && Math.Abs(lane.Spin.y) <= 60f && Math.Abs(lane.Spin.z) <= 60f);
            var a = EjectionPath.Tumble(lane.Delay + 1f, lane);
            var b = EjectionPath.Tumble(lane.Delay + 2f, lane);
            Assert.Equal(a.x * 2f, b.x, 3);
        }

        [Theory]
        [InlineData(0f)]
        [InlineData(1f)]
        [InlineData(20f)]
        public void NoNaN(float t)
        {
            foreach (bool inside in new[] { true, false })
            {
                var lane = Lane(2, 5, 5, !inside);
                var p = EjectionPath.Position(Start, Start, Start, inside, t, lane);
                Assert.False(float.IsNaN(p.x) || float.IsNaN(p.y) || float.IsNaN(p.z));
                var r = EjectionPath.Tumble(t, lane);
                Assert.False(float.IsNaN(r.x) || float.IsNaN(r.y) || float.IsNaN(r.z));
            }
        }

        [Theory]
        [InlineData(1)]
        [InlineData(5)]
        [InlineData(60)]
        public void NoBall(int count)
        {
            var rng = new Random(count * 31 + 5);
            float[] grownRadii = SizeStages.ParseScales(SizeStages.DefaultScales).Select(s => SlimeBody.WorldRadius(s, 1f)).ToArray();
            var radii = new float[count];
            var inside = new bool[count];
            var starts = new (float x, float y, float z)[count];
            float maxR = 0f;
            for (int i = 0; i < count; i++)
            {
                radii[i] = i % 3 == 0 ? 0.12f + (float)rng.NextDouble() * 0.18f : grownRadii[rng.Next(grownRadii.Length)];
                maxR = Math.Max(maxR, radii[i]);
                inside[i] = i % 6 != 5;
            }
            int deckIndex = 0;
            for (int i = 0; i < count; i++)
            {
                // Room starts sit apart on a grid (6 x 3 m room and up). Deck starts sit apart beyond the door.
                starts[i] = inside[i]
                    ? ((i % 10) * 0.6f - 3f, 1f, ((i / 10) % 6) * 0.5f - 1.5f)
                    : (9f + (deckIndex / 5) * 5.2f, 1f, 25f + (deckIndex++ % 5) * 5.2f);
            }
            var lanes = new EjectionPath.Lane[count];
            for (int i = 0; i < count; i++)
                lanes[i] = EjectionPath.Plan(i, count, 1000 + i, maxR, !inside[i]);

            for (float t = 0f; t <= 8f; t += 0.05f)
            {
                var pos = new (float x, float y, float z)[count];
                for (int i = 0; i < count; i++) pos[i] = EjectionPath.Position(starts[i], Door, Space, inside[i], t, lanes[i]);
                for (int i = 0; i < count; i++)
                    for (int j = i + 1; j < count; j++)
                    {
                        if (inside[i] && t < GateTime(lanes[i])) continue;
                        if (inside[j] && t < GateTime(lanes[j])) continue;
                        if (!inside[i] && t < lanes[i].Delay) continue;
                        if (!inside[j] && t < lanes[j].Delay) continue;
                        Assert.True(Dist(pos[i], pos[j]) >= radii[i] + radii[j] - 1e-3f,
                            $"count {count}: slimes {i} and {j} overlap at t={t:0.00} (distance {Dist(pos[i], pos[j]):0.00}, radii {radii[i] + radii[j]:0.00})");
                    }
            }

            if (count >= 5)
            {
                var end = Enumerable.Range(0, count).Select(i => EjectionPath.Position(starts[i], Door, Space, inside[i], 6f, lanes[i])).ToArray();
                var c = (x: end.Average(p => p.x), y: end.Average(p => p.y), z: end.Average(p => p.z));
                Assert.True(end.Max(p => Dist(p, c)) > 3f);
            }
        }
    }
}
