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
            CrossesOnlyAtDoor(pts, pts.Length, Lo, Hi, Door, (1f, 0f), 1f, 0f, 2.5f, 0.4f);

        /// <summary>
        /// True when no segment leaves the room box except through the door rectangle, and none enters through the ceiling.
        /// The box is ship-local. The door is a rectangle on the door plane: centre, flat outward normal, half width, bottom and top y.
        /// A start outside the box (the upper floor) may enter it from the side, as the stairs do. The physical check is a sphere cast.
        /// </summary>
        private static bool CrossesOnlyAtDoor(IList<P3> points, int count, P3 roomMin, P3 roomMax, P3 doorCentre, (float x, float z) doorNormal,
            float doorHalfWidth, float doorBottom, float doorTop, float radius)
        {
            float nl = (float)Math.Sqrt(doorNormal.x * doorNormal.x + doorNormal.z * doorNormal.z);
            if (nl < 1e-4f) return false;
            float nx = doorNormal.x / nl, nz = doorNormal.z / nl;
            float lx = -nz, lz = nx;
            for (int i = 1; i < count; i++)
            {
                var a = points[i - 1];
                var b = points[i];
                bool ina = Inside(a, roomMin, roomMax), inb = Inside(b, roomMin, roomMax);
                if (ina && inb) continue;
                if (!ina && !inb)
                {
                    // Both outside: only a segment cutting through the box would matter, and that is a wall crossing.
                    if (SegmentHitsBox(a, b, roomMin, roomMax)) return false;
                    continue;
                }
                if (ina)
                {
                    var exit = ExitPoint(a, b, roomMin, roomMax);
                    float ox = exit.X - doorCentre.X, oz = exit.Z - doorCentre.Z;
                    float along = ox * nx + oz * nz;
                    float side = ox * lx + oz * lz;
                    bool atDoor = Math.Abs(along) <= 0.6f + radius && Math.Abs(side) <= doorHalfWidth + 0.05f
                        && exit.Y >= doorBottom - 0.05f && exit.Y <= doorTop + 0.05f;
                    if (!atDoor) return false;
                }
                else
                {
                    var entry = ExitPoint(b, a, roomMin, roomMax);
                    if (entry.Y >= roomMax.Y - 0.05f) return false; // never through the ceiling
                }
            }
            return true;
        }

        private static bool Inside(P3 p, P3 lo, P3 hi) => p.X >= lo.X && p.X <= hi.X && p.Y >= lo.Y && p.Y <= hi.Y && p.Z >= lo.Z && p.Z <= hi.Z;

        private static bool SegmentHitsBox(P3 a, P3 b, P3 lo, P3 hi)
        {
            float t0 = 0f, t1 = 1f;
            return Clip(a.X, b.X - a.X, lo.X, hi.X, ref t0, ref t1) && Clip(a.Y, b.Y - a.Y, lo.Y, hi.Y, ref t0, ref t1)
                && Clip(a.Z, b.Z - a.Z, lo.Z, hi.Z, ref t0, ref t1);
        }

        /// <summary>The point where the segment from the inside point <paramref name="a"/> to <paramref name="b"/> leaves the box.</summary>
        private static P3 ExitPoint(P3 a, P3 b, P3 lo, P3 hi)
        {
            float t0 = 0f, t1 = 1f;
            Clip(a.X, b.X - a.X, lo.X, hi.X, ref t0, ref t1);
            Clip(a.Y, b.Y - a.Y, lo.Y, hi.Y, ref t0, ref t1);
            Clip(a.Z, b.Z - a.Z, lo.Z, hi.Z, ref t0, ref t1);
            return P3.Lerp(a, b, t1);
        }

        private static bool Clip(float p, float d, float lo, float hi, ref float t0, ref float t1)
        {
            if (Math.Abs(d) < 1e-6f) return p >= lo && p <= hi;
            float ta = (lo - p) / d, tb = (hi - p) / d;
            if (ta > tb) { float s = ta; ta = tb; tb = s; }
            if (ta > t0) t0 = ta;
            if (tb < t1) t1 = tb;
            return t0 <= t1;
        }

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
        public void TheLookNarrowsWhileTheBodyIsSquashed()
        {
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
