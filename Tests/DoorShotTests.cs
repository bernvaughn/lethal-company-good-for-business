using System;
using System.Collections.Generic;
using GoodForBusiness.Logic;
using Xunit;

namespace GoodForBusiness.Tests
{
    public class DoorShotTests
    {
        // A room 10 x 4 x 8 (x, y, z). The door is in the +x wall at x = 10, 2 m wide, y 0..2.5.
        private static readonly P3 Lo = new P3(0, 0, 0), Hi = new P3(10, 4, 8);
        private static readonly P3 Door = new P3(10, 1.25f, 4);

        private static bool Crosses(params P3[] pts) =>
            DoorShot.CrossesOnlyAtDoor(pts, pts.Length, Lo, Hi, Door, (1f, 0f), 1f, 0f, 2.5f, 0.4f);

        [Fact]
        public void TheSwellLastsOneSecondAndTheShotEndsAtRest()
        {
            Assert.Equal(ShotPhase.Swell, DoorShot.Pose(0.99f, 10f).Phase);
            Assert.Equal(ShotPhase.Fly, DoorShot.Pose(1.01f, 10f).Phase);
            Assert.Equal(ShotPhase.Wobble, DoorShot.Pose(2.1f, 10f).Phase);
            Assert.Equal(10f, DoorShot.Pose(2.1f, 10f).Along, 3);
            Assert.Equal(ShotPhase.Done, DoorShot.Pose(DoorShot.Total + 0.01f, 10f).Phase);
        }

        [Fact]
        public void TheProgressNeverGoesBackAndTheSpeedIsHighestAtTheStart()
        {
            float last = -1f, firstStep = 0f, lastStep = 0f;
            for (int i = 0; i <= 100; i++)
            {
                float f = DoorShot.Pose(1f + i * 0.01f, 12f).Fraction;
                Assert.True(f >= last);
                if (i == 1) firstStep = f - last;
                if (i == 100) lastStep = f - last;
                last = f;
            }
            Assert.Equal(1f, last, 3);
            Assert.True(firstStep > lastStep * 3f);
        }

        [Fact]
        public void TimeAtFractionMatchesThePose()
        {
            float t = DoorShot.TimeAtFraction(0.4f);
            Assert.Equal(0.4f, DoorShot.Pose(t, 1f).Fraction, 3);
        }

        [Fact]
        public void TheSquashIsFullAtTheDoorPlaneAndGoneFarAway()
        {
            Assert.Equal(1f, DoorShot.SquashWeight(0f), 3);
            Assert.Equal(0f, DoorShot.SquashWeight(DoorShot.SquashReach), 3);
            Assert.Equal(0f, DoorShot.SquashWeight(-2f), 3);
            var full = DoorSqueeze.Scale(2.5f, 1.5f, DoorSqueeze.Margin);
            float t = DoorShot.TimeAtFraction(0.4f);
            var look = DoorShot.Look(t, 10f, 4f, full, 1.3f);
            Assert.True(look.lateral < 0.7f);
        }

        [Fact]
        public void TheSwellRisesAndStaysUnderTheCap()
        {
            Assert.True(DoorShot.SwellScale(0.9f, 1.3f) > DoorShot.SwellScale(0.3f, 1.3f));
            for (float t = 0f; t < 1f; t += 0.01f) Assert.InRange(DoorShot.SwellScale(t, 1.3f), 1f, 1.35f);
            Assert.Equal(1f, DoorShot.SwellScale(1.5f, 1.3f), 3);
            Assert.Equal(1.1f, DoorShot.StrainFor(2.2f, 2f), 3);
            Assert.Equal(DoorShot.StrainFactor, DoorShot.StrainFor(10f, 2f), 3);
        }

        [Fact]
        public void TheWobbleDecaysToOne()
        {
            Assert.Equal(1f, DoorShot.Wobble(DoorShot.WobbleSeconds), 3);
            Assert.True(Math.Abs(DoorShot.Wobble(0.04f) - 1f) > Math.Abs(DoorShot.Wobble(0.55f) - 1f));
        }

        [Fact]
        public void AStraightPathThroughTheDoorPasses()
            => Assert.True(Crosses(new P3(5, 0, 4), new P3(9, 0, 4), new P3(10, 1.25f, 4), new P3(14, 0, 4)));

        [Fact]
        public void APathThroughASideWallTheFloorOrTheCeilingFails()
        {
            Assert.False(Crosses(new P3(5, 1, 4), new P3(5, 1, 12)));
            Assert.False(Crosses(new P3(5, 1, 4), new P3(5, -3, 4)));
            Assert.False(Crosses(new P3(5, 1, 4), new P3(5, 8, 4)));
            Assert.False(Crosses(new P3(5, 1, 4), new P3(12, 3.5f, 4))); // the door top is 2.5
            Assert.False(Crosses(new P3(5, 1, 7.5f), new P3(12, 1, 7.5f))); // beside the door
        }

        [Fact]
        public void AnUpstairsPathThroughTheStairsPassesButNotThroughTheCeiling()
        {
            // Upstairs at y 6, above the room. The stairs come down at the side wall (x = 0).
            Assert.True(Crosses(new P3(-3, 6, 4), new P3(-1, 1, 4), new P3(9, 1, 4), new P3(10, 1.25f, 4), new P3(14, 0, 4)));
            Assert.False(Crosses(new P3(5, 6, 4), new P3(9, 1, 4), new P3(10, 1.25f, 4), new P3(14, 0, 4)));
        }

        [Fact]
        public void TheArcClearsTheHullOnTheDoorSideOnly()
        {
            var hullMin = new P3(0, 0, 0);
            var hullMax = new P3(10.5f, 4, 8);
            var door = new P3(10, 0, 4);
            var exempt = new List<P3> { door };
            var good = DoorShot.ArcPoints(door, new P3(20, 0, 4), 2f, 12);
            Assert.True(DoorShot.ClearsHull(good, hullMin, hullMax, 4f, exempt, 1f));
            var behind = DoorShot.ArcPoints(door, new P3(-8, 0, 4), 2f, 12);
            Assert.False(DoorShot.ClearsHull(behind, hullMin, hullMax, 4f, exempt, 1f));
        }
    }
}
