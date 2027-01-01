using System.Collections.Generic;
using System.Linq;
using GoodForBusiness.Logic;
using Xunit;

namespace GoodForBusiness.Tests
{
    public class SuperJumpTests
    {
        private static SuperJumpInput Far() => new SuperJumpInput
        {
            Enabled = true, Size = SuperJumpSize.Grown, RouteMeters = 40f, StraightMeters = 35f, MinMeters = 25f, MaxMeters = 80f,
        };

        [Fact]
        public void BeamPointsUpAtZeroAndDownAtHalfTurn()
        {
            var up = SuperJumpPose.BeamDirection(0f);
            Assert.Equal(0f, up.X, 4); Assert.Equal(1f, up.Y, 4); Assert.Equal(0f, up.Z, 4);
            var down = SuperJumpPose.BeamDirection(180f);
            Assert.Equal(-1f, down.Y, 4); Assert.Equal(0f, down.Z, 3);
            var side = SuperJumpPose.BeamDirection(90f);
            Assert.Equal(0f, side.Y, 4); Assert.Equal(1f, side.Z, 4);
        }

        [Fact]
        public void BeamRightingReachesZeroTheShortWay()
        {
            Assert.Equal(40f, SuperJumpPose.RightingDegrees(40f, 0f), 3);
            Assert.Equal(0f, SuperJumpPose.RightingDegrees(40f, SuperJumpPose.RightingSeconds), 3);
            Assert.Equal(0f, SuperJumpPose.RightingDegrees(170f, 5f), 3);
            float mid = SuperJumpPose.RightingDegrees(170f, 0.1f);
            Assert.InRange(mid, 0f, 170f);
            Assert.Equal(-10f, SuperJumpPose.RightingDegrees(350f, 0f), 3);
            Assert.InRange(SuperJumpPose.RightingDegrees(350f, 0.1f), -10f, 0f);
        }

        private static float AngleBetweenBodyAndBeam(float degrees)
        {
            var body = System.Numerics.Vector3.Transform(new System.Numerics.Vector3(0, 1, 0),
                System.Numerics.Quaternion.CreateFromAxisAngle(System.Numerics.Vector3.UnitX, degrees * (float)System.Math.PI / 180f));
            var b = SuperJumpPose.BeamDirection(degrees);
            var beam = new System.Numerics.Vector3(b.X, b.Y, b.Z);
            float d = System.Math.Max(-1f, System.Math.Min(1f, System.Numerics.Vector3.Dot(body, beam)));
            return (float)(System.Math.Acos(d) * 180.0 / System.Math.PI);
        }

        [Fact]
        public void BeamFollowsBodyThroughTakeOffFlightTouchdownAndSquash()
        {
            var tilt = new SuperJumpTilt();
            float dt = 1f / 60f, now = 0f;
            for (int i = 0; i < 90; i++, now += dt) { tilt.Fly(SuperJumpPose.TumbleDegrees(now)); Assert.True(AngleBetweenBodyAndBeam(tilt.Degrees) < 1f); }
            tilt.Land(now);
            float landAt = now;
            for (; now - landAt < SuperJumpPose.WobbleSeconds + dt; now += dt)
            {
                float deg = tilt.Tick(now);
                Assert.True(AngleBetweenBodyAndBeam(deg) < 1f);
                Assert.Equal(deg, tilt.Degrees);
            }
            Assert.Equal(0f, tilt.Degrees);
        }

        [Fact]
        public void BeamIsUprightOnTheFrameTheBodyIs()
        {
            var tilt = new SuperJumpTilt();
            tilt.Fly(120f); tilt.Land(1f);
            float t = 1f;
            while (tilt.Tick(t) != 0f) t += 1f / 60f;
            Assert.True(t - 1f <= SuperJumpPose.RightingSeconds + 1f / 60f);
            var d = SuperJumpPose.BeamDirection(tilt.Degrees);
            Assert.Equal(1f, d.Y, 4); Assert.Equal(0f, d.Z, 4);
            tilt.Fly(80f); tilt.Snap();
            Assert.Equal(0f, tilt.Degrees);
            Assert.Equal(1f, SuperJumpPose.BeamDirection(tilt.Degrees).Y, 4);
        }

        [Fact]
        public void FarRouteGoes() => Assert.Equal(SuperJumpGo.Go, SuperJumpRules.Decide(Far()));

        [Fact]
        public void ShortRouteWalks()
        {
            var i = Far(); i.RouteMeters = 20f; i.StraightMeters = 18f;
            Assert.Equal(SuperJumpGo.Near, SuperJumpRules.Decide(i));
        }

        [Fact]
        public void BlockedRouteOrStuckGoesEvenWhenNear()
        {
            var i = Far(); i.RouteMeters = 10f; i.StraightMeters = 10f; i.RouteBlocked = true;
            Assert.Equal(SuperJumpGo.Go, SuperJumpRules.Decide(i));
            i.RouteBlocked = false; i.StuckSeconds = 3f;
            Assert.Equal(SuperJumpGo.Go, SuperJumpRules.Decide(i));
            i.StuckSeconds = 2f;
            Assert.Equal(SuperJumpGo.Near, SuperJumpRules.Decide(i));
        }

        [Fact]
        public void BabyFacilityAndOffNeverJump()
        {
            var i = Far(); i.Size = SuperJumpSize.Baby;
            Assert.Equal(SuperJumpGo.Baby, SuperJumpRules.Decide(i));
            i = Far(); i.InFacility = true;
            Assert.Equal(SuperJumpGo.Facility, SuperJumpRules.Decide(i));
            i = Far(); i.Enabled = false;
            Assert.Equal(SuperJumpGo.Off, SuperJumpRules.Decide(i));
        }

        [Fact]
        public void UnderAttackAndCooldownRefuse()
        {
            var i = Far(); i.UnderAttack = true;
            Assert.Equal(SuperJumpGo.UnderAttack, SuperJumpRules.Decide(i));
            i = Far(); i.CooldownLeft = 2f;
            Assert.Equal(SuperJumpGo.Cooldown, SuperJumpRules.Decide(i));
        }

        [Fact]
        public void MaxDistanceSplitsGrownAndTooBig()
        {
            var i = Far(); i.StraightMeters = 100f; i.RouteMeters = 120f;
            Assert.Equal(SuperJumpGo.TooFar, SuperJumpRules.Decide(i));
            i.Size = SuperJumpSize.TooBig; i.MaxMeters = 150f;
            Assert.Equal(SuperJumpGo.Go, SuperJumpRules.Decide(i));
        }

        [Fact]
        public void ForcedFlightSkipsDistanceAndCooldownButNotFacilityOrOff()
        {
            var i = Far(); i.Forced = true; i.RouteMeters = 1f; i.CooldownLeft = 5f; i.UnderAttack = true;
            Assert.Equal(SuperJumpGo.Go, SuperJumpRules.Decide(i));
            i.InFacility = true;
            Assert.Equal(SuperJumpGo.Facility, SuperJumpRules.Decide(i));
        }

        [Fact]
        public void CooldownWaitHasJitterUpToQuarter()
        {
            Assert.Equal(8f, SuperJumpCooldown.Wait(8f, 0f), 3);
            Assert.Equal(10f, SuperJumpCooldown.Wait(8f, 1f), 3);
            Assert.Equal(3f, SuperJumpCooldown.Left(5f, 8f), 3);
            Assert.Equal(0f, SuperJumpCooldown.Left(9f, 8f), 3);
        }

        [Fact]
        public void GateAllowsTwoStartsPerSecond()
        {
            var starts = new List<float>();
            int ok = 0;
            for (int k = 0; k < 10; k++) if (SuperJumpCooldown.GateAllow(starts, 5f + k * 0.01f)) ok++;
            Assert.Equal(2, ok);
            Assert.True(SuperJumpCooldown.GateAllow(starts, 6.5f));
        }

        [Fact]
        public void GateOpenTakesNoSlot()
        {
            var starts = new List<float>();
            for (int k = 0; k < 10; k++) Assert.True(SuperJumpCooldown.GateOpen(starts, 5f));
            Assert.Empty(starts);
        }

        [Fact]
        public void PeakGrowsWithDistanceAndClearsClimbAndCap()
        {
            Assert.True(SuperJumpArc.Peak(60f, 0f, 0f) > SuperJumpArc.Peak(20f, 0f, 0f));
            Assert.Equal(SuperJumpArc.MinPeak, SuperJumpArc.Peak(2f, 0f, 0f), 3);
            Assert.Equal(SuperJumpArc.Peak(40f, 0f, 0f) + 5f, SuperJumpArc.Peak(40f, 0f, 5f), 3);
            Assert.Equal(45f, SuperJumpArc.Peak(400f, 0f, 0f), 3);
            var peaks = SuperJumpArc.Peaks(40f, 0f, 0f);
            Assert.Equal(SuperJumpArc.Peak(40f, 0f, 0f), peaks[0], 3);
            for (int k = 1; k < peaks.Length; k++) Assert.True(peaks[k] > peaks[k - 1]);
            Assert.All(peaks, p => Assert.True(p <= SuperJumpArc.PeakCap + 0.001f));
        }

        [Fact]
        public void DurationGrowsAndIsClamped()
        {
            Assert.Equal(1.2f, SuperJumpArc.Duration(0f), 3);
            Assert.True(SuperJumpArc.Duration(80f) > SuperJumpArc.Duration(30f));
            float last = SuperJumpArc.Duration(80f);
            foreach (float meters in new[] { 300f, 1000f, 2000f })
            {
                Assert.InRange(SuperJumpArc.Duration(meters), last, 6f);
                last = SuperJumpArc.Duration(meters);
                Assert.InRange(SuperJumpArc.Peak(meters, 0f, 0f), 30f, 60f);
            }
            Assert.Equal(6f, last, 3);
            Assert.Equal(18f, Assert.Single(SuperJumpArc.Peaks(1000f, 0f, 5f, 18f)));
            Assert.Empty(SuperJumpArc.Peaks(1000f, 0f, 5f, 2f));
        }

        [Theory]
        [InlineData(0, 0.6)]
        [InlineData(25, 0.6)]
        [InlineData(162.5, 2.3)]
        [InlineData(300, 4)]
        [InlineData(1000, 4)]
        [InlineData(2000, 4)]
        [InlineData(float.NaN, 0.6)]
        public void ChargeFollowsDistance(float meters, float seconds)
        {
            Assert.Equal(seconds, new SuperJumpCharge(meters, 25, 300, 1000, 0.6f, 4, false).Seconds, 3);
        }

        [Fact]
        public void ChargeNeverPassesTheMax()
        {
            Assert.Equal(1f, new SuperJumpCharge(500, 25, 300, 1000, 2, 1, false).Seconds);
        }

        [Fact]
        public void ChargeUsesShorterLimitAndUrgency()
        {
            var full = new SuperJumpCharge(150, 25, 300, 150, 0.6f, 4, false);
            Assert.Equal(4f, full.Seconds);
            Assert.True(SuperJumpPose.WindUp(1, full.Strength) < SuperJumpPose.WindUp(1));
            Assert.Equal(0.6f, new SuperJumpCharge(1000, 25, 300, 1000, 0.6f, 4, true).Seconds);
            Assert.Equal(1f, new SuperJumpCharge(30, 25, 300, 1000, 2, 1, true).Seconds);
        }

        private static readonly (float x, float z, float r)[] Empty = System.Array.Empty<(float, float, float)>();

        [Fact]
        public void RescueTakesNearestReachableLaneEvenAmongSlimes()
        {
            var ring = HelperJump.RescueRing((0f, 0f), 2f);
            var slime = new[] { (ring[0].x, ring[0].z, 1f) };
            var pick = SuperJumpSpots.Pick(ring, 2f, Empty, _ => (0f, SpotReject.DoorLane),
                rescueSlimes: slime, clearArc: _ => true);
            Assert.Equal((ring[0].x, 0f, ring[0].z), Assert.Single(pick.Spots));
            Assert.Equal(SpotWaiver.DoorLane | SpotWaiver.Slime, pick.Waived);
            var line = SuperJumpLog.RescueSpotLine(pick.Spots[0], 3f, pick.Waived, false);
            Assert.Contains("door lane and slime", line);
            Assert.Contains("(3.0, 0.0, 0.0)", line);
            Assert.Contains("3.0 m", line);
            Assert.DoesNotContain("widened", line);
            Assert.False(SuperJumpSpots.Pick(ring, 2f, Empty, _ => (0f, SpotReject.DoorLane)).Found);
            Assert.False(SuperJumpSpots.Pick(ring, 2f, Empty, _ => (null, SpotReject.DoorLane), rescueSlimes: slime).Found);
        }

        [Fact]
        public void SlimeAloneIsWaivedOnlyForRescue()
        {
            var slimes = new[] { (1f, 0f, 0.6f) };
            var spots = new[] { (1f, 0f) };
            Assert.False(SuperJumpSpots.Pick(spots, 1f, slimes, Ok).Found);
            var rescue = SuperJumpSpots.Pick(spots, 1f, Empty, Ok, rescueSlimes: slimes);
            Assert.True(rescue.Found);
            Assert.Equal(SpotWaiver.Slime, rescue.Waived);
        }

        [Fact]
        public void PlayerStillBlocksRescueEvenOnSlimeInLane()
        {
            var player = new[] { (0f, 0f, 0.6f) };
            var pick = SuperJumpSpots.Pick(new[] { (1f, 0f) }, 1f, player, _ => (0f, SpotReject.DoorLane),
                rescueSlimes: new[] { (1f, 0f, 1f) });
            Assert.False(pick.Found);
        }

        [Theory]
        [InlineData(SpotReject.Body)]
        [InlineData(SpotReject.Water)]
        [InlineData(SpotReject.Wander)]
        [InlineData(SpotReject.NoFloor)]
        public void SlimeCannotHideUnsafeRescueFloor(SpotReject refusal)
        {
            var pick = SuperJumpSpots.Pick(new[] { (1f, 0f) }, 1f, Empty, _ => (null, refusal),
                rescueSlimes: new[] { (1f, 0f, 1f) });
            Assert.False(pick.Found);
        }

        [Theory]
        [InlineData(true)]
        [InlineData(false)]
        public void RescueWidensWhenNearFloorsOrArcsFail(bool blockedFloor)
        {
            var ring = HelperJump.RescueRing((0f, 0f), 1f);
            var distances = ring.Select(p => DistractRoute.Dist(p, (0f, 0f))).ToArray();
            Assert.Equal(15f, distances.Last(), 3);
            for (int i = 1; i < distances.Length; i++) Assert.True(distances[i] >= distances[i - 1] - 0.001f);
            int wide = HelperJump.BesideCount;
            Assert.True(distances[wide] > 2.75f);
            var pick = SuperJumpSpots.Pick(ring, 1f, Empty,
                p => blockedFloor && DistractRoute.Dist(p, (0f, 0f)) < 3f ? (null, SpotReject.Body) : Ok(p),
                rescueSlimes: Empty, clearArc: s => blockedFloor || s.x == ring[wide].x);
            Assert.Equal((ring[wide].x, 0f, ring[wide].z), Assert.Single(pick.Spots));
            Assert.Equal(SpotWaiver.None, pick.Waived);
            Assert.Contains("widened ring", SuperJumpLog.RescueSpotLine(pick.Spots[0], distances[wide], pick.Waived, true));
        }

        private static (float? y, SpotReject why) Ok((float x, float z) _) => (0f, SpotReject.None);

        [Fact]
        public void SpotsAreNearestFirstAndCapped()
        {
            var c = SuperJumpSpots.Candidates((10f, 10f), 0.5f);
            Assert.Equal((10f, 10f), c[0]);
            var pick = SuperJumpSpots.Pick(c, 0.5f, new List<(float, float, float)>(), Ok);
            Assert.True(pick.Found);
            Assert.Equal(SuperJumpSpots.MaxPicks, pick.Spots.Count);
            Assert.Equal(10f, pick.Spots[0].x);
        }

        [Theory]
        [InlineData(SpotReject.NoFloor, "no floor")]
        [InlineData(SpotReject.Body, "no room")]
        [InlineData(SpotReject.Water, "water")]
        [InlineData(SpotReject.Roof, "roof")]
        [InlineData(SpotReject.Building, "inside a building")]
        [InlineData(SpotReject.Turret, "turret fire")]
        [InlineData(SpotReject.Mine, "mine")]
        [InlineData(SpotReject.DoorLane, "door lane")]
        [InlineData(SpotReject.Wander, "wander-blocked")]
        public void EveryRejectRefusesTheSpot(SpotReject why, string word)
        {
            var c = SuperJumpSpots.Candidates((0f, 0f), 0.5f);
            var pick = SuperJumpSpots.Pick(c, 0.5f, new List<(float, float, float)>(), p => (null, why));
            Assert.False(pick.Found);
            Assert.Equal(c.Count, pick.Tried);
            Assert.Contains(word, pick.Counts());
        }

        [Fact]
        public void AnotherSlimeBlocksItsSpot()
        {
            var c = new List<(float x, float z)> { (0f, 0f), (5f, 0f) };
            var pick = SuperJumpSpots.Pick(c, 0.5f, new List<(float, float, float)> { (0f, 0f, 1f) }, Ok);
            Assert.Single(pick.Spots);
            Assert.Equal(5f, pick.Spots[0].x);
            Assert.Equal(1, pick.Slime);
            Assert.Contains("1 slime", pick.Counts());
        }

        [Fact]
        public void PoseWindUpSinksAndLandSquashesThenSettles()
        {
            Assert.Equal(1f, SuperJumpPose.WindUp(0f), 2);
            Assert.InRange(SuperJumpPose.WindUp(1f), 0.5f, 0.6f);
            Assert.True(SuperJumpPose.Flight(0.1f) > 1.2f);
            Assert.Equal(1f, SuperJumpPose.Flight(0.5f), 3);
            Assert.True(SuperJumpPose.Land(0f) < 0.7f);
            Assert.Equal(1f, SuperJumpPose.Land(0.5f), 3);
        }

        [Fact]
        public void BoingIsLowerForBiggerSlimeAndBounded()
        {
            Assert.True(SuperJumpBoing.BaseHz(6, 6) < SuperJumpBoing.BaseHz(0, 6));
            var d = SuperJumpBoing.Samples(SuperJumpBoing.BaseHz(2, 6));
            Assert.Equal((int)(SuperJumpBoing.SampleRate * SuperJumpBoing.Seconds), d.Length);
            Assert.Equal(0f, d[0]);
            Assert.InRange(d.Max(System.Math.Abs), 0.2f, SuperJumpBoing.Peak);
            Assert.NotEmpty(SuperJumpBoing.ThudSamples(100f));
        }

        [Fact]
        public void LogLinesHaveTheSpecFormat()
        {
            Assert.Equal("Slime super jump (Rescue, stage 2): to a wrapped player, from (1.0, 2.0, 3.0) to (4.0, 5.0, 6.0), 40.5 m, charge 0.8 s, flight 2.3 s",
                SuperJumpLog.Line("Rescue", 2, "to a wrapped player", (1f, 2f, 3f), (4f, 5f, 6f), 40.5f, 2.3f, 0.8f));
            Assert.Equal("Slime super jump refused (Porter): no clear spot (3 tried, 3 water)", SuperJumpLog.RefusedLine("Porter", "no clear spot", "3 tried, 3 water"));
        }

        // ---- Aboard trips ----

        [Fact]
        public void AboardToAboard_HopsEvenWhenStuckOrBlocked()
        {
            // The outdoor rules (stuck 5 s, blocked route) would start a jump. Aboard they never do.
            var i = Far(); i.RouteMeters = 12f; i.StraightMeters = 12f; i.RouteBlocked = true; i.StuckSeconds = 5f;
            Assert.Equal(SuperJumpGo.Go, SuperJumpRules.Decide(i));
            Assert.Equal(AboardVerdict.Hop, AboardJump.Decide(true, true, false));
        }

        [Fact]
        public void AboardToOutside_UsesTheOutdoorRules()
        {
            Assert.Equal(AboardVerdict.NotAboard, AboardJump.Decide(true, false, false));
            Assert.Equal(AboardVerdict.NotAboard, AboardJump.Decide(false, true, false));
            Assert.Equal(AboardVerdict.NotAboard, AboardJump.Decide(false, false, true));
        }

        [Fact]
        public void UrgentPlayerInNeed_IsAllowedAboardWithAClearArc()
        {
            Assert.Equal(AboardVerdict.Allowed, AboardJump.Decide(true, true, true));
            var peaks = AboardJump.Peaks(10.8f, 0.1f, 0.1f, 4.8f);
            Assert.NotEmpty(peaks);
            // Body top plus margin stays under a deck at 4.8 m on every sample of the arc.
            var samples = LadderJump.ArcSamples((0f, 0.1f, 0f), (10.8f, 0.1f, 0f), peaks[0], 12).Select(q => (q.y, 0.1f + 4.8f)).ToList();
            Assert.True(AboardJump.UnderCeiling(samples));
        }

        [Fact]
        public void ArcThroughTheDeckAbove_IsRefused()
        {
            // The old arc peak of 3.6 m puts the body top through a deck 4.9 m up.
            float old = SuperJumpArc.Peak(12f, 0.1f, 0.1f);
            var samples = LadderJump.ArcSamples((0f, 0.1f, 0f), (12f, 0.1f, 0f), old, 12).Select(q => (q.y, 5.0f)).ToList();
            Assert.False(AboardJump.UnderCeiling(samples));
        }

        [Fact]
        public void LowCeiling_LeavesNoPeak()
        {
            Assert.Empty(AboardJump.Peaks(12f, 0.1f, 0.1f, 2.0f));
            Assert.All(AboardJump.Peaks(12f, 0.1f, 0.1f, 4.9f), p => Assert.True(p + AboardJump.BodyHeight + AboardJump.CeilingMargin <= 4.9f + 0.001f));
        }

        [Fact]
        public void AboardLines_SayWhy()
        {
            Assert.Equal("Slime aboard super jump allowed (Rescue): player in need, arc under the deck above (to a player in need), ceiling clearance 0.8 m",
                SuperJumpLog.AboardAllowedLine("Rescue", AboardJump.AllowedReason("to a player in need"), 0.8f));
            Assert.Equal("Slime aboard super jump refused (Casino): both ends aboard, it hops", SuperJumpLog.AboardRefusedLine("Casino", AboardJump.HopReason));
        }
    }
}
