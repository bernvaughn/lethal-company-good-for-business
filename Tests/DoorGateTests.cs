using System;
using GoodForBusiness.Logic;
using Xunit;

namespace GoodForBusiness.Tests
{
    public class DoorGateTests
    {
        // The door is in the -x wall at x = -7, normal (-1, 0), a 1.6 m exit fallback, floor 0, top 2.2.
        private static readonly ShotDoorway Exit = new ShotDoorway(new P3(-7f, 1f, -6.7f), -1f, 0f, 0.8f, 0f, 2.2f);
        private static ShotDoorway Gate(float panelWidth = 0f) => DoorGate.GateDoorway(Exit, panelWidth, 0f);

        [Fact]
        public void ShutInOrbitOnTheDescentLandedShutAndOnTakeOff()
        {
            Assert.True(DoorGate.Shut(true, false, true, false));   // orbit
            Assert.True(DoorGate.Shut(true, false, false, false));  // orbit, door state does not matter
            Assert.True(DoorGate.Shut(false, false, true, false));  // descent
            Assert.True(DoorGate.Shut(false, true, true, false));   // landed, door shut
            Assert.True(DoorGate.Shut(false, true, false, true));   // take-off
            Assert.False(DoorGate.Shut(false, true, false, false)); // landed, door open
        }

        [Fact]
        public void OnlyTheIntendedPassagesCrossAShutDoor()
        {
            foreach (DoorCross c in Enum.GetValues(typeof(DoorCross)))
                Assert.True(DoorGate.Allowed(c, false));
            foreach (var ok in new[] { DoorCross.Launch, DoorCross.FlyHome, DoorCross.DoorShot, DoorCross.CargoSpit, DoorCross.ReturnInside, DoorCross.Teleport })
                Assert.True(DoorGate.Allowed(ok, true));
            foreach (var no in new[] { DoorCross.Hop, DoorCross.Squeeze, DoorCross.FloorJump, DoorCross.LadderJump, DoorCross.StuckJump, DoorCross.Nudge, DoorCross.Trip })
                Assert.False(DoorGate.Allowed(no, true));
        }

        [Fact]
        public void APathThroughTheCentreCrossesInEitherDirection()
        {
            Assert.True(DoorGate.Crosses(new P3(-6f, 0f, -6.7f), new P3(-8f, 0f, -6.7f), Gate()));
            Assert.True(DoorGate.Crosses(new P3(-8f, 0f, -6.7f), new P3(-6f, 0f, -6.7f), Gate()));
        }

        [Fact]
        public void APathBesideTheFallbackWidthButInsideTheRealPanelsStillCrosses()
        {
            // 1.2 m off the centre: outside a 1.6 m exit (0.8 m half) plus no pad, inside a 3.2 m panel.
            var a = new P3(-6f, 0f, -5.5f);
            var b = new P3(-8f, 0f, -5.5f);
            Assert.False(DoorGate.Crosses(a, b, Exit));
            Assert.True(DoorGate.Crosses(a, b, Gate(3.2f)));
        }

        [Fact]
        public void AWidePathPastTheJambsDoesNotCross()
        {
            Assert.False(DoorGate.Crosses(new P3(-6f, 0f, -2f), new P3(-8f, 0f, -2f), Gate(1.6f)));
        }

        [Fact]
        public void APathParallelToThePlaneDoesNotCross()
        {
            Assert.False(DoorGate.Crosses(new P3(-6f, 0f, -7.5f), new P3(-6f, 0f, -5.5f), Gate()));
            Assert.False(DoorGate.Crosses(new P3(-8f, 0f, -7.5f), new P3(-8f, 0f, -5.5f), Gate()));
        }

        [Fact]
        public void AnUpperDeckIsOutsideTheHeightBand()
        {
            Assert.False(DoorGate.Crosses(new P3(-6f, 4.5f, -6.7f), new P3(-8f, 4.5f, -6.7f), Gate()));
        }

        [Fact]
        public void AShortHopThatEndsOnTheLineFromOutsideCrosses()
        {
            Assert.True(DoorGate.Crosses(new P3(-7.3f, 0f, -6.7f), new P3(-7f, 0f, -6.7f), Gate()));
        }

        [Fact]
        public void TheGateIsAsWideAsTheWiderOfTheExitAndThePanelsPlusAPad()
        {
            Assert.Equal(0.8f + DoorGate.SidePad, Gate(0f).HalfWidth, 3);
            Assert.Equal(0.8f + DoorGate.SidePad, Gate(1.0f).HalfWidth, 3);
            Assert.Equal(1.6f + DoorGate.SidePad, Gate(3.2f).HalfWidth, 3);
            Assert.Equal(3.0f, DoorGate.GateDoorway(Exit, 3.2f, 3.0f).Top, 3);
            Assert.Equal(2.2f, Gate(3.2f).Top, 3);
        }

        [Fact]
        public void TheOuterDeckIsOutsideThePlaneAtDoorHeight()
        {
            Assert.True(DoorGate.IsOuter(new P3(-9f, 0f, -6.7f), Gate()));
            Assert.False(DoorGate.IsOuter(new P3(-5f, 0f, -6.7f), Gate()));
            Assert.False(DoorGate.IsOuter(new P3(-9f, 4.5f, -6.7f), Gate()));
            Assert.False(DoorGate.IsOuter(new P3(-9f, 0f, 6f), Gate()));
        }

        [Fact]
        public void TheLogLinesNameTheCause()
        {
            var a = new P3(-8.8f, -0.2f, -14.6f);
            var b = new P3(-8.8f, -0.2f, -13.2f);
            Assert.Contains("inward by hop", DoorGate.Line(DoorCross.Hop, false, a, b));
            Assert.Contains("outward by floor jump", DoorGate.Line(DoorCross.FloorJump, true, a, b));
            Assert.Contains("by fly-home", DoorGate.Line(DoorCross.FlyHome, false, a, b));
            Assert.Contains("(nudge)", DoorGate.RefusalLine(DoorCross.Nudge, a, b));
            Assert.StartsWith("Slime outside a shut door: returned inside", DoorGate.ReturnLine(a, b));
        }
    }
}
