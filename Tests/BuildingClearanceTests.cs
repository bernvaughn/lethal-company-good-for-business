using System;
using GoodForBusiness.Logic;
using Xunit;

namespace GoodForBusiness.Tests
{
    public class BuildingClearanceTests
    {
        // A wall box: x from 10 to 11, wide in z, 8 m high.
        private static readonly (float, float, float) Min = (10f, 0f, -50f), Max = (11f, 8f, 50f);
        private static bool Overlaps((float x, float y, float z) c, float r) => SphereOverlapsBox(c, r, Min, Max);

        private static bool SphereOverlapsBox((float x, float y, float z) c, float r, (float x, float y, float z) min, (float x, float y, float z) max)
        {
            float dx = Math.Max(Math.Max(min.x - c.x, 0f), c.x - max.x);
            float dy = Math.Max(Math.Max(min.y - c.y, 0f), c.y - max.y);
            float dz = Math.Max(Math.Max(min.z - c.z, 0f), c.z - max.z);
            return dx * dx + dy * dy + dz * dz < r * r;
        }

        [Fact]
        public void CenterClearButBodyOverlapping_IsRefused()
        {
            float r = BuildingClearance.TestRadius(2.4f, 1f);
            Assert.False(BuildingClearance.IsSpotClear(7f, 0f, 0f, r, Overlaps)); // centre 3 m from the wall, body reaches 3.4 m
            Assert.False(Overlaps((7f, 0f, 0f), 0.1f)); // the centre itself is clear
        }

        [Fact]
        public void FarEnoughSpot_IsAccepted() =>
            Assert.True(BuildingClearance.IsSpotClear(5f, 0f, 0f, BuildingClearance.TestRadius(2.4f, 1f), Overlaps));

        [Fact]
        public void GroundBelowTheBodyNeverCounts()
        {
            // A flat slab of ground under the spot.
            bool Ground((float x, float y, float z) c, float r) => SphereOverlapsBox(c, r, (-99f, -5f, -99f), (99f, 0f, 99f));
            Assert.True(BuildingClearance.IsSpotClear(0f, 0f, 0f, 3.4f, Ground));
        }

        [Fact]
        public void NearestClear_FindsTheNearestSpot()
        {
            float r = BuildingClearance.TestRadius(1f, 1f); // 2
            Assert.True(BuildingClearance.NearestClear((9f, 0f), r, 12f, p => (true, 0f), Overlaps, null, out var spot));
            Assert.True(spot.x <= 10f - r + 0.001f);
            float d = (float)Math.Sqrt((spot.x - 9f) * (spot.x - 9f) + spot.z * spot.z);
            Assert.True(d < 4f, "the spot is near: " + d);
        }

        [Fact]
        public void NearestClear_FalseWhenNoClearSpot()
        {
            bool All((float x, float y, float z) c, float r) => true;
            Assert.False(BuildingClearance.NearestClear((0f, 0f), 2f, 12f, p => (true, 0f), All, null, out _));
        }

        [Fact]
        public void NearestClear_SkipsSpotsWithoutGroundOrNotAllowed()
        {
            Assert.True(BuildingClearance.NearestClear((0f, 0f), 2f, 12f, p => (p.x < -3f, 0f), (c, r) => false, null, out var s1));
            Assert.True(s1.x < -3f);
            Assert.True(BuildingClearance.NearestClear((0f, 0f), 2f, 12f, p => (true, 0f), (c, r) => false, p => p.z > 4f, out var s2));
            Assert.True(s2.z > 4f);
        }

        [Fact]
        public void TestRadiusFollowsScale()
        {
            float small = BuildingClearance.TestRadius(SlimeBody.Radius(2f), 1f);
            float big = BuildingClearance.TestRadius(SlimeBody.Radius(4f), 1f);
            Assert.True(big > small);
            Assert.Equal(SlimeBody.Radius(4f) + 1f, big, 3);
            Assert.Equal(SlimeBody.Radius(2f), BuildingClearance.TestRadius(SlimeBody.Radius(2f), -3f), 3);
        }

        [Fact]
        public void Counts_DropsTheNoise_KeepsALargeWall()
        {
            var wall = new ColliderFacts { LargestExtent = 20f };
            Assert.True(BuildingClearance.Counts(wall));
            Assert.False(BuildingClearance.Counts(new ColliderFacts { LargestExtent = 20f, IsTrigger = true }));
            Assert.False(BuildingClearance.Counts(new ColliderFacts { LargestExtent = 20f, IsOwn = true }));
            Assert.False(BuildingClearance.Counts(new ColliderFacts { LargestExtent = 20f, IsShip = true }));
            Assert.False(BuildingClearance.Counts(new ColliderFacts { LargestExtent = 20f, IsItem = true }));
            Assert.False(BuildingClearance.Counts(new ColliderFacts { LargestExtent = 20f, IsCreature = true }));
            Assert.False(BuildingClearance.Counts(new ColliderFacts { LargestExtent = 20f, IsSlime = true }));
            Assert.False(BuildingClearance.Counts(new ColliderFacts { LargestExtent = 0.3f }));
        }

        [Fact]
        public void MoveFor_Thresholds()
        {
            Assert.Equal(ClearMove.Hop, BuildingClearance.MoveFor(4f, 5f, 2f));
            Assert.Equal(ClearMove.Drift, BuildingClearance.MoveFor(6f, 5f, 5f));
            Assert.Equal(ClearMove.Teleport, BuildingClearance.MoveFor(20f, 5f, 2f));
        }

        [Fact]
        public void MovedLine_Text() =>
            Assert.Equal("Slime moved clear of Wall (layer Default), 3.5 m", BuildingClearance.MovedLine("Wall", "Default", 3.5f, 0));

        [Fact]
        public void MovedLine_ShowsCargoKept() =>
            Assert.Equal("Slime moved clear of Wall (layer Default), 3.5 m (keeps 2 cargo)", BuildingClearance.MovedLine("Wall", "Default", 3.5f, 2));

        [Fact]
        public void LowTerrainDoesNotCountButATerrainWallDoes()
        {
            Assert.False(BuildingClearance.Counts(new ColliderFacts { IsTerrain = true, RiseAboveFloor = 0.4f, LargestExtent = 500f }));
            Assert.True(BuildingClearance.Counts(new ColliderFacts { IsTerrain = true, RiseAboveFloor = 3f, LargestExtent = 500f }));
            Assert.True(BuildingClearance.Counts(new ColliderFacts { LargestExtent = 5f }));
        }

        [Fact]
        public void CasinoCounts_IgnoresNarrowPropsButKeepsTables()
        {
            Assert.False(BuildingClearance.CasinoCounts(new ColliderFacts { LargestExtent = 1f, LargestFlatExtent = 0.5f })); // a stool
            Assert.True(BuildingClearance.CasinoCounts(new ColliderFacts { LargestExtent = 2f, LargestFlatExtent = 2f })); // a table
            Assert.False(BuildingClearance.CasinoCounts(new ColliderFacts { LargestExtent = 2f, LargestFlatExtent = 2f, IsSlime = true }));
        }
    }
}
