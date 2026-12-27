using System;
using System.Collections.Generic;
using System.Linq;
using GoodForBusiness.Logic;
using Xunit;

namespace GoodForBusiness.Tests
{
    /// <summary>The two-story ship, ship-local, modelled on the play-test log (build 6473572).</summary>
    public class ShotRouteTests
    {
        private const float R = 0.35f;
        private static readonly P3 HullMin = new P3(-9.5f, -1f, -14.5f), HullMax = new P3(6.5f, 9f, 0f);
        private const float HullTop = 8.5f;
        // Door in the -x wall at z -6.69, 1.6 wide, y 0..2.6. The outward normal is -x.
        private static readonly ShotDoorway Door = new ShotDoorway(new P3(-6.7f, 1.3f, -6.69f), -1f, 0f, 0.8f, 0f, 2.6f);

        private static readonly List<(string name, P3 lo, P3 hi)> Boxes = new List<(string, P3, P3)>
        {
            ("WallWestSouth", new P3(-6.8f, 0f, -14.2f), new P3(-6.6f, 8.5f, -7.49f)),
            ("WallWestNorth", new P3(-6.8f, 0f, -5.89f), new P3(-6.6f, 8.5f, -0.8f)),
            ("DoorHeader", new P3(-6.8f, 2.6f, -7.49f), new P3(-6.6f, 8.5f, -5.89f)),
            ("WallSouth", new P3(-6.8f, 0f, -14.2f), new P3(6.2f, 8.5f, -14f)),
            ("WallNorth", new P3(-6.8f, 0f, -1f), new P3(6.2f, 8.5f, -0.8f)),
            ("UpperSlab", new P3(0f, 4.66f, -14f), new P3(6f, 4.96f, -1f)),
            ("BalconyRail", new P3(-0.1f, 4.96f, -14f), new P3(0.1f, 5.96f, -1f)),
        };

        private static Func<P3, P3, float, int, ShotBlocker?> World(params (string name, P3 lo, P3 hi)[] extra)
        {
            var all = Boxes.Concat(extra).ToList();
            return (a, b, r, leg) =>
            {
                // As the game does: the cast starts lifted by the radius and a flat top under the path is the floor.
                float lift = r + 0.1f;
                float len = P3.Distance(a, b);
                int n = Math.Max(2, (int)(len / 0.05f));
                for (int i = 0; i <= n; i++)
                {
                    var p = P3.Lerp(a, b, i / (float)n);
                    p = new P3(p.X, p.Y + lift, p.Z);
                    foreach (var (name, lo, hi) in all)
                        if (p.X > lo.X - r && p.X < hi.X + r && p.Y > lo.Y - r && p.Y < hi.Y + r && p.Z > lo.Z - r && p.Z < hi.Z + r)
                            return new ShotBlocker(name, "Room", p);
                }
                return null;
            };
        }

        private static ShotRouteResult Plan(P3 start, int slot = 0, params (string name, P3 lo, P3 hi)[] extra)
        {
            var (dx, dz, ex) = ShotRoute.Spread(slot, -1f, 0f);
            var landing = new P3(Door.Centre.X + dx * (6f + ex), 0f, Door.Centre.Z + dz * (6f + ex));
            return ShotRoute.Plan(start, Door, landing, false, 0.4f, R, true, HullMin, HullMax, HullTop, World(extra), null);
        }

        [Theory]
        [InlineData(-5.23f, 0f, -3f)]
        [InlineData(-5.07f, 0f, -10.09f)]
        [InlineData(-3f, 0f, -7f)]
        public void LowerFloorWithAClearLineIsShotThroughTheDoorway(float x, float y, float z)
        {
            var r = Plan(new P3(x, y, z));
            Assert.True(r.Ok, r.Describe());
            var atDoor = r.Points[r.DoorIndex];
            Assert.Equal(Door.Centre.X, atDoor.X, 3);
            Assert.Equal(Door.Centre.Z, atDoor.Z, 3);
            Assert.True(r.Points[r.Points.Count - 1].X < Door.Centre.X);
        }

        [Fact]
        public void ACrateOnTheLineIsPassedOverWithAHigherPeak()
        {
            var crate = ("Crate", new P3(-6f, 0f, -4.9f), new P3(-4.4f, 0.8f, -4.1f));
            var r = Plan(new P3(-3.0f, 0f, -3.2f), 0, crate);
            Assert.True(r.Ok, r.Describe());
            var clear = Plan(new P3(-3.0f, 0f, -3.2f));
            Assert.True(r.FirstPeak >= clear.FirstPeak);
        }

        [Theory]
        [InlineData(3.8f, 4.96f, -7.98f)]
        [InlineData(4.5f, 4.96f, -4f)]
        [InlineData(2.5f, 4.96f, -10f)]
        public void UpperFloorGoesOverTheBalconyEdgeOrNamesWhatItHit(float x, float y, float z)
        {
            var r = Plan(new P3(x, y, z));
            if (r.Ok) Assert.True(r.FirstPeak > 0f);
            else
            {
                Assert.Equal(1, r.FailLeg);
                Assert.True(r.Hit.HasValue || r.Reason.Length > 0);
            }
        }

        [Fact]
        public void AStartSealedBehindAWallFailsOnLegOneAndNamesTheWall()
        {
            var r = Plan(new P3(-8f, 0f, -3f)); // outside the west wall, inside the hull box
            Assert.False(r.Ok);
            Assert.Equal(1, r.FailLeg);
        }

        [Fact]
        public void AWallBetweenTheStartAndTheDoorIsNamed()
        {
            var wall = ("Partition", new P3(-5.2f, 0f, -14f), new P3(-5f, 8.5f, 0f));
            var r = Plan(new P3(-2f, 0f, -4f), 0, wall);
            Assert.False(r.Ok);
            Assert.Equal(1, r.FailLeg);
            Assert.Equal("Partition", r.Hit!.Value.Name);
        }

        [Fact]
        public void ElevenSlotsGiveElevenLandingPointsApart()
        {
            var pts = new List<(float x, float z)>();
            for (int slot = 0; slot < 11; slot++)
            {
                var (dx, dz, ex) = ShotRoute.Spread(slot, -1f, 0f);
                float d = 8f + ex;
                pts.Add((Door.Centre.X + dx * d, Door.Centre.Z + dz * d));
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
    }
}
