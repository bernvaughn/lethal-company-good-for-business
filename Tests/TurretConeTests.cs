using System.Collections.Generic;
using GoodForBusiness.Logic;
using Xunit;

namespace GoodForBusiness.Tests
{
    public class TurretConeTests
    {
        private static readonly (float x, float z) Origin = (0f, 0f);
        private static readonly (float x, float z) North = (0f, 1f);

        [Theory]
        [InlineData(true, true, false, 0, 31, true)]
        [InlineData(true, true, true, 0, 5, false)]
        [InlineData(false, true, false, 0, 5, false)]
        [InlineData(true, false, false, 0, 5, false)]
        [InlineData(true, true, false, 0, 40, false)]
        [InlineData(true, true, false, 0, 85, false)]
        [InlineData(true, true, false, 0, -10, false)]
        public void JobFireNeedsALiveTurretAndAPointInItsSweep(bool spawned, bool enabled, bool held, int x, int z, bool expected)
        {
            var zone = TurretCone.JobZone((0f, 0f), (0f, 1f), 45f, false);
            Assert.Equal(expected, TurretCone.Active(spawned, enabled, held) && DangerZones.Inside(zone, (x, z), 0f));
        }

        [Fact]
        public void ViewHalfAngleCoversSweepAndRayOffset() => Assert.Equal(70f, TurretCone.ViewHalfAngle(45f), 3);

        [Fact]
        public void DetectionIsShorterThanFiring()
        {
            var d = TurretCone.Zone(Origin, North, 45f, TurretState.Detection);
            var f = TurretCone.Zone(Origin, North, 45f, TurretState.Firing);
            Assert.Equal(17f, d.Range);
            Assert.Equal(32f, f.Range);
            Assert.True(DangerZones.Inside(f, (0f, 25f), 0.5f));
            Assert.False(DangerZones.Inside(d, (0f, 25f), 0.5f));
        }

        [Fact]
        public void BerserkCoversAllRound()
        {
            var z = TurretCone.Zone(Origin, North, 45f, TurretState.Berserk);
            Assert.True(DangerZones.Inside(z, (0f, -20f), 0.5f));
            var firing = TurretCone.Zone(Origin, North, 45f, TurretState.Firing);
            Assert.False(DangerZones.Inside(firing, (0f, -20f), 0.5f));
        }

        [Fact]
        public void CoverCountsOnlyBeyondDetectionRange()
        {
            var z = TurretCone.Zone(Origin, North, 45f, TurretState.Firing);
            System.Func<DangerZone, (float x, float z), bool> hidden = (_, _) => true;
            Assert.True(DangerZones.Inside(z, (0f, 10f), 0.5f, hidden));  // rays pass through walls up close
            Assert.False(DangerZones.Inside(z, (0f, 25f), 0.5f, hidden)); // far and covered
            Assert.True(DangerZones.Inside(z, (0f, 25f), 0.5f, (_, _) => false));
        }

        [Fact]
        public void OutsideTheViewConeIsSafe()
        {
            var z = TurretCone.Zone(Origin, North, 45f, TurretState.Firing);
            Assert.False(DangerZones.Inside(z, (20f, 0f), 0.5f));
            Assert.True(DangerZones.Inside(z, (10f, 10f), 0.5f));
        }

        [Fact]
        public void TargetedRule()
        {
            var fire = (0f, 1f);
            Assert.False(TurretCone.Targeted(Origin, North, fire, 45f, (0f, 40f), 0.5f, false)); // beyond fire range
            Assert.False(TurretCone.Targeted(Origin, North, fire, 45f, (0f, 25f), 0.5f, true));  // far and hidden
            Assert.True(TurretCone.Targeted(Origin, North, fire, 45f, (0f, 10f), 0.5f, true));   // close: walls do not help
            Assert.False(TurretCone.Targeted(Origin, North, fire, 45f, (20f, 0f), 0.5f, false)); // beside, off the ray
            Assert.True(TurretCone.Targeted(Origin, North, (1f, 0f), 45f, (20f, 0f), 0.5f, false)); // on the fire ray
        }

        [Fact]
        public void LegThatLeavesOnly()
        {
            var z = new List<DangerZone> { TurretCone.Zone(Origin, North, 45f, TurretState.Firing) };
            Assert.True(TurretCone.LegLeavesOnly((0f, 10f), (40f, 10f), z, 0.5f));  // out the side
            Assert.False(TurretCone.LegLeavesOnly((35f, 10f), (-35f, 10f), z, 0.5f)); // across the cone
            Assert.True(TurretCone.LegLeavesOnly((0f, 10f), (0f, 60f), z, 0.5f));  // straight out ahead
        }

        [Fact]
        public void PicksNearestSafeSpot()
        {
            var z = new List<DangerZone> { TurretCone.Zone(Origin, North, 45f, TurretState.Firing) };
            var cands = new List<(float x, float z)> { (0f, 20f), (40f, 10f), (15f, -5f), (-50f, 0f) };
            Assert.True(TurretCone.PickEscape((0f, 10f), cands, z, 0.5f, null, out var spot));
            Assert.Equal((15f, -5f), spot);
        }

        [Fact]
        public void PrefersSideExitOverNearerSpotAcrossTheCone()
        {
            var z = new List<DangerZone> { TurretCone.Zone(Origin, North, 45f, TurretState.Firing) };
            // The slime is at the right edge. (-35, 8) is behind a crossing through the cone; (36, 8) is out the side.
            var cands = new List<(float x, float z)> { (-35f, 8f), (36f, 8f) };
            Assert.True(TurretCone.PickEscape((8f, 8f), cands, z, 0.5f, null, out var spot));
            Assert.Equal((36f, 8f), spot);
        }

        [Fact]
        public void NoSafeSpotMeansFalse()
        {
            var z = new List<DangerZone> { TurretCone.Zone(Origin, North, 45f, TurretState.Berserk) };
            Assert.False(TurretCone.PickEscape((0f, 10f), new List<(float x, float z)> { (5f, 5f), (-10f, 0f) }, z, 0.5f, null, out _));
        }

        [Fact]
        public void JobZone_CoversTheWholeSweep_WhateverTheCurrentAim()
        {
            var z = TurretCone.JobZone((0f, 0f), (0f, 1f), 45f, false);
            var zones = new[] { z };
            // Straight ahead, and at the edge of the sweep on each side, 25 m away.
            Assert.Equal(0, TurretCone.CoveringIndex(zones, (0f, 25f), 0f));
            Assert.Equal(0, TurretCone.CoveringIndex(zones, (25f * (float)System.Math.Sin(0.9), 25f * (float)System.Math.Cos(0.9)), 0f));
            Assert.Equal(0, TurretCone.CoveringIndex(zones, (-25f * (float)System.Math.Sin(0.9), 25f * (float)System.Math.Cos(0.9)), 0f));
            // Behind the turret is out of the sweep.
            Assert.Equal(-1, TurretCone.CoveringIndex(zones, (0f, -25f), 0f));
        }

        [Fact]
        public void JobZone_Covers360InBerserk_AndNothingBeyond32m()
        {
            var berserk = new[] { TurretCone.JobZone((0f, 0f), (0f, 1f), 45f, true) };
            Assert.Equal(0, TurretCone.CoveringIndex(berserk, (0f, -25f), 0f));
            Assert.Equal(0, TurretCone.CoveringIndex(berserk, (-25f, 0f), 0f));
            Assert.Equal(-1, TurretCone.CoveringIndex(berserk, (0f, 33f), 0f));
            var calm = new[] { TurretCone.JobZone((0f, 0f), (0f, 1f), 45f, false) };
            Assert.Equal(-1, TurretCone.CoveringIndex(calm, (0f, 33f), 0f));
        }

        [Fact]
        public void CoveringIndex_IsMinusOneWhenNoTurretIsListed()
        {
            Assert.Equal(-1, TurretCone.CoveringIndex(new DangerZone[0], (0f, 5f), 0f));
        }
    }
}
