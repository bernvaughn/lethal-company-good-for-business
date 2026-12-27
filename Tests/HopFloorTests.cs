using System.Collections.Generic;
using GoodForBusiness.Logic;
using Xunit;

namespace GoodForBusiness.Tests
{
    public class HopFloorTests
    {
        private static IReadOnlyList<(float y, bool ship)> At(float y) => new List<(float y, bool ship)> { (y, false) };
        private static IReadOnlyList<(float y, bool ship)> None => new List<(float y, bool ship)>();

        private static List<IReadOnlyList<(float y, bool ship)>> Ring(int good, float y = 0f)
        {
            var r = new List<IReadOnlyList<(float y, bool ship)>>();
            for (int i = 0; i < HopFloor.RingPoints; i++) r.Add(i < good ? At(y) : None);
            return r;
        }

        [Fact]
        public void NavMeshOnlyPointWithNoHopFloorIsRefused()
        {
            Assert.Equal(HopFloorFail.NoStartFloor, HopFloor.Check(1.3f, None, Ring(8), 0.6f, HopFloor.MinRing, out _));
        }

        [Fact]
        public void StartFloorFarBelowIsNoStartFloor()
        {
            Assert.Equal(HopFloorFail.NoStartFloor, HopFloor.Check(1.3f, At(0f), Ring(8), 0.6f, HopFloor.MinRing, out _));
        }

        [Fact]
        public void NoRingFloorIsNoWayOut()
        {
            Assert.Equal(HopFloorFail.NoWayOut, HopFloor.Check(0f, At(0f), Ring(0), 0.6f, HopFloor.MinRing, out _));
            Assert.Equal(HopFloorFail.NoWayOut, HopFloor.Check(0f, At(0f), Ring(1), 0.6f, HopFloor.MinRing, out _));
        }

        [Fact]
        public void TwoRingFloorsPass()
        {
            Assert.Equal(HopFloorFail.Ok, HopFloor.Check(0f, At(0f), Ring(2), 0.6f, HopFloor.MinRing, out float start));
            Assert.Equal(0f, start);
        }

        [Fact]
        public void RingFloorOneMetreDownIsNotCounted()
        {
            Assert.Equal(HopFloorFail.NoWayOut, HopFloor.Check(0f, At(0f), Ring(8, -1f), HopLanding.OutsideStepLimit(1f), HopFloor.MinRing, out _));
        }

        [Fact]
        public void StepLimitScalesWithBody()
        {
            Assert.Equal(0.6f, HopLanding.OutsideStepLimit(1f), 3);
            Assert.Equal(1.8f, HopLanding.OutsideStepLimit(3f), 3);
        }

        [Fact]
        public void RingOffsetsAreOnTheRadius()
        {
            var o = HopFloor.RingOffsets(2f);
            Assert.Equal(HopFloor.RingPoints, o.Length);
            foreach (var p in o) Assert.Equal(2f, System.MathF.Sqrt(p.dx * p.dx + p.dz * p.dz), 3);
        }
    }

    public class NoFloorWatchTests
    {
        [Fact]
        public void DueAtFive()
        {
            var w = new NoFloorWatch();
            for (int i = 0; i < 4; i++) w.Note(HopRefusal.NoFloor, (1f, 1f));
            Assert.False(w.Due);
            w.Note(HopRefusal.NoFloor, (1f, 1f));
            Assert.True(w.Due);
        }

        [Fact]
        public void MoveOrOtherRefusalResets()
        {
            var w = new NoFloorWatch();
            for (int i = 0; i < 4; i++) w.Note(HopRefusal.NoFloor, (0f, 0f));
            w.Note(HopRefusal.NoFloor, (5f, 0f));
            Assert.False(w.Due);
            for (int i = 0; i < 4; i++) w.Note(HopRefusal.NoFloor, (5f, 0f));
            w.Note(HopRefusal.BodyBlocked, (5f, 0f));
            w.Note(HopRefusal.NoFloor, (5f, 0f));
            Assert.False(w.Due);
        }

        [Fact]
        public void HopSinceLandingNeverDue()
        {
            var w = new NoFloorWatch();
            w.NoteHop();
            for (int i = 0; i < 9; i++) w.Note(HopRefusal.NoFloor, (0f, 0f));
            Assert.False(w.Due);
            w.NewLanding();
            for (int i = 0; i < 5; i++) w.Note(HopRefusal.NoFloor, (0f, 0f));
            Assert.True(w.Due);
        }
    }

    public class StructureKeepOutTests
    {
        // The Lethal Casino bounds in the Gordion log: centre (11.71, 25.76), extents 16.75 x 24.62.
        private static StructureKeepOut Casino()
        {
            var k = new StructureKeepOut();
            k.Add(11.71f, 25.76f, 16.75f, 24.62f);
            return k;
        }

        [Fact]
        public void InsideAndNearAreBlocked()
        {
            var k = Casino();
            Assert.True(k.Blocks((11.7f, 25.7f), 1f));
            Assert.True(k.Blocks((11.71f + 16.75f + 1f, 25.76f), 1f));
        }

        [Fact]
        public void ThreeMetresClearIsFree()
        {
            var k = Casino();
            Assert.False(k.Blocks((11.71f + 16.75f + 3f + 1f + 0.01f, 25.76f), 1f, 2f));
            Assert.False(new StructureKeepOut().Blocks((0f, 0f), 1f));
        }
    }

    public class LandingLogTests
    {
        [Fact]
        public void LineNamesTheMoon()
        {
            Assert.Equal("Landing 3 on 71 Gordion", LandingLog.Line(3, "71 Gordion"));
            Assert.Equal("Landing 1 on unknown moon", LandingLog.Line(1, null));
            Assert.Equal("Landing 1 on unknown moon", LandingLog.Line(1, ""));
        }
    }
}
