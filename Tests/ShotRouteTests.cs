using System;
using System.Collections.Generic;
using GoodForBusiness.Logic;
using Xunit;

namespace GoodForBusiness.Tests
{
    public class ShotRouteTests
    {
        [Fact]
        public void ElevenSlotsGiveElevenLandingPointsApart()
        {
            var pts = new List<(float x, float z)>();
            for (int slot = 0; slot < 11; slot++)
            {
                var (dx, dz, ex) = ShotRoute.Spread(slot, -1f, 0f);
                float d = 8f + ex;
                pts.Add((-7f + dx * d, -6.5f + dz * d));
            }
            for (int i = 0; i < pts.Count; i++)
                for (int j = i + 1; j < pts.Count; j++)
                    Assert.True(Math.Sqrt(Math.Pow(pts[i].x - pts[j].x, 2) + Math.Pow(pts[i].z - pts[j].z, 2)) >= 1f, $"slots {i} and {j}");
        }

        [Fact]
        public void TheFirstPeakRisesOnTheFirstSegmentOnly()
        {
            var pts = new List<P3> { new P3(0, 0, 0), new P3(4, 0, 0), new P3(6, 0, 0), new P3(12, 0, 0) };
            var cum = DoorShot.Cumulative(pts, 4);
            var first = DoorShot.Position(pts, cum, 4, 2f, 0f, 2f);
            Assert.Equal(2f, first.Y, 3);
            var second = DoorShot.Position(pts, cum, 4, 5f, 0f, 2f);
            Assert.Equal(0f, second.Y, 3);
        }

        [Fact]
        public void TheDoorwayRulesRejectTheOldMeasureAndAcceptARealDoor()
        {
            Assert.NotNull(ExitRules.Check(0.5f, 0f, 1f));      // too narrow
            Assert.NotNull(ExitRules.Check(6.24f, 0f, 1f));     // the old 6.24 m box
            Assert.NotNull(ExitRules.Check(1.6f, 5f, 1f));      // 5 m from the walk-map crossing
            Assert.NotNull(ExitRules.Check(1.6f, 0f, 0.3f));    // normal turned away from the route
            Assert.Null(ExitRules.Check(1.6f, 0f, 1f));
            Assert.Null(ExitRules.Check(3.5f, 1.5f, 0.8f));
        }

        [Fact]
        public void TheNarrowestHeightDecidesTheGap()
        {
            Assert.True(ExitRules.Narrowest(new[] { (0.9f, 0.9f), (0.7f, 0.8f), (1.2f, 1.2f) }, out float gap, out float offset));
            Assert.Equal(1.5f, gap, 3);
            Assert.Equal(0.05f, offset, 3);
            Assert.False(ExitRules.Narrowest(new List<(float, float)>(), out _, out _));
        }

        [Fact]
        public void TheSquashRampsInHoldsToTheDoorAndEasesOut()
        {
            Assert.Equal(0f, DoorShot.SquashWeightAlong(0f, 8f), 3);
            Assert.Equal(1f, DoorShot.SquashWeightAlong(DoorShot.SquashReach, 8f), 3);
            Assert.Equal(1f, DoorShot.SquashWeightAlong(5f, 8f), 3);
            Assert.Equal(1f, DoorShot.SquashWeightAlong(8f, 8f), 3);
            Assert.Equal(0f, DoorShot.SquashWeightAlong(8f + DoorShot.SquashReach, 8f), 3);
            Assert.Equal(0f, DoorShot.SquashWeightAlong(12f, 8f), 3);
        }

        [Fact]
        public void TheCheckRadiusFitsTheSqueezedBodyAndTheDoor()
        {
            Assert.Equal(0.35f, ShotPath.Radius(3f, 0.5f, 0.8f), 3);   // 0.75 m half width, capped
            Assert.Equal(0.2f, ShotPath.Radius(1f, 0.3f, 0.8f), 3);    // small body, floor of 0.2
            Assert.Equal(0.6f, ShotPath.Radius(3f, 0.5f, 0.7f) + 0.25f, 3); // door half width 0.7: 0.6 m
        }

        [Fact]
        public void DoorwaysAreRunsOfNarrowFloorBetweenWideFloor()
        {
            Assert.Equal(1, ShotPath.CountDoorways(new float[] { 3f, 3f, 1f, 1f, 3f }));
            Assert.Equal(2, ShotPath.CountDoorways(new float[] { 3f, 1f, 3f, 3f, 1f, 3f }));
            Assert.Equal(1, ShotPath.CountDoorways(new float[] { 3f, 3f }));
            Assert.Equal(1, ShotPath.CountDoorways(new float[0]));
        }

        [Fact]
        public void TheGateLetsOneShotStartPerGapAndFinishesInTime()
        {
            var gate = new DoorShotGate();
            int remaining = 34;
            var starts = new List<float>();
            for (float t = 0f; t < 10f && remaining > 0; t += 0.01f)
                if (gate.TryTake(t, remaining, 0.15f)) { starts.Add(t); remaining--; }
            Assert.Equal(34, starts.Count);
            float gap = LaunchStagger.Gap(34, 0.15f);
            for (int i = 1; i < starts.Count; i++) Assert.True(starts[i] - starts[i - 1] >= gap - 0.011f, $"start {i}");
            Assert.True(starts[starts.Count - 1] <= LaunchStagger.MaxTotalSeconds + 0.5f);
        }
    }
}
