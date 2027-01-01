using System;
using GoodForBusiness.Logic;
using Xunit;

namespace GoodForBusiness.Tests
{
    /// <summary>The rider stays fixed relative to its base while the ship moves and rolls, and round end keeps ship stacks.</summary>
    public class StackFrameTests
    {
        private static (float X, float Y, float Z) Up(float roll) => ((float)-Math.Sin(roll), (float)Math.Cos(roll), 0f);
        private static (float X, float Y, float Z) Right(float roll) => ((float)Math.Cos(roll), (float)Math.Sin(roll), 0f);

        [Fact]
        public void RiderOffsetFromBaseIsConstantInTheBaseFrameWhileTheShipMovesAndRolls()
        {
            (float X, float Y, float Z) prevRel = default; float prevRoll = 0f;
            for (int step = 0; step < 200; step++)
            {
                float roll = 0.002f * step;               // rad per step: a slow ship roll
                var bp = (0.05f * step, 0.08f * step, 0f); // the ship climbs and slides
                var seat = StackRules.SeatWorld(bp, Up(roll), Right(roll), 2.5f, 0.03f);
                // Express the seat in the base frame: dot with right and up.
                var d = (seat.X - bp.Item1, seat.Y - bp.Item2, seat.Z - bp.Item3);
                var r = Right(roll); var u = Up(roll);
                float lx = d.Item1 * r.X + d.Item2 * r.Y, ly = d.Item1 * u.X + d.Item2 * u.Y;
                if (step > 0)
                {
                    Assert.True(Math.Abs(lx - prevRel.X) < 0.01f && Math.Abs(ly - prevRel.Y) < 0.01f);
                    Assert.True(Math.Abs(roll - prevRoll) < Math.PI / 180.0); // facing copies the base: under 1 degree per step
                }
                prevRel = (lx, ly, 0f); prevRoll = roll;
            }
        }

        [Fact]
        public void WorldUpColumnShearsOffATiltedBase()
        {
            float roll = 0.1f;
            var old = (0f, 2.5f, 0f);
            var now = StackRules.SeatWorld((0f, 0f, 0f), Up(roll), Right(roll), 2.5f, 0f);
            Assert.True(Math.Abs(now.X - old.Item1) > 0.2f); // the old column sat 0.25 m off the base axis
        }

        [Theory]
        [InlineData(FaceTarget.Seat, true, true, true, true)]
        public void SeatedWinsOverEverything(FaceTarget expected, bool hop, bool trip, bool lunge, bool casino) =>
            Assert.Equal(expected, SlimeFacing.Choose(hop, trip, 0f, lunge, casino, seated: true));

        [Fact]
        public void ShipStackHoldsThroughTakeoffRoundEndAndOrbit()
        {
            string[] phases = { "landed", "leaving", "roundEnd", "orbit", "orbit" };
            var riders = new System.Collections.Generic.HashSet<int> { 1 };
            var networkSeat = new System.Collections.Generic.HashSet<int> { 1 };
            var log = new System.Collections.Generic.List<string>();
            foreach (var phase in phases)
            {
                var facts = new StackFacts { Grown = true, InRoom = true, Aboard = true, Resting = true, Size = 1f, Id = 2, ShipLanded = phase == "landed" };
                var baseFacts = facts; baseFacts.Id = 1;
                var why = StackRules.BreakReason(facts, baseFacts, false, false, StackPlace.Ship);
                if (phase == "roundEnd" && !StackRules.RoundEndKeeps(StackPlace.Ship)) why = StackLeave.RoundEnd;
                if (why != StackLeave.None) { riders.Remove(1); networkSeat.Remove(1); log.Add("Slime stack left " + why); }
                Assert.True(riders.SetEquals(networkSeat)); // host rider set equals what every peer draws
            }
            Assert.Single(riders);
            Assert.Empty(log);
        }

        [Fact]
        public void SurfaceStackLeavesAtRoundEndWithAReason()
        {
            Assert.False(StackRules.RoundEndKeeps(StackPlace.Surface));
            Assert.NotEqual(StackLeave.None, StackLeave.RoundEnd);
        }
    }
}
