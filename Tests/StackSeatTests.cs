using System.Collections.Generic;
using System.IO;
using GoodForBusiness.Logic;
using Xunit;

namespace GoodForBusiness.Tests
{
    /// <summary>Seat heights of a stack: on the body dome, sunk a little, one column, following the pose. Pure values.</summary>
    public class StackSeatTests
    {
        public static IEnumerable<object[]> Scales() { yield return new object[] { 3.6f }; yield return new object[] { 8.1f }; yield return new object[] { 10.8f }; }

        [Theory, MemberData(nameof(Scales))]
        public void Awake_lowest_seat_is_dome_top_minus_twelve_percent_of_rider(float scale)
        {
            float dome = FeedBox.BodyHeight(scale);
            float rider = FeedBox.BodyHeight(1.5f);
            var y = StackRules.SeatHeights(StackRules.SeatTop(scale, 1f), new[] { new StackSlot(rider, 1) });
            Assert.Equal(dome - 0.12f * rider, y[0], 3);
            Assert.InRange((dome - y[0]) / rider, 0.10f, 0.15f);
        }

        [Theory, MemberData(nameof(Scales))]
        public void Napping_seat_moves_with_the_dome(float scale)
        {
            float rider = FeedBox.BodyHeight(1.5f);
            var slots = new[] { new StackSlot(rider, 1) };
            float awake = StackRules.SeatHeights(StackRules.SeatTop(scale, 1f), slots)[0];
            foreach (float pose in new[] { NapPose.NapHeight, NapPose.Height(10f, 0f, 1.5708f), NapPose.Height(10f, 0f, -1.5708f) })
            {
                float y = StackRules.SeatHeights(StackRules.SeatTop(scale, pose), slots)[0];
                Assert.Equal(FeedBox.BodyHeight(scale) * (pose - 1f), y - awake, 3);
            }
        }

        [Fact]
        public void Three_riders_each_sit_on_the_one_below_minus_own_sink()
        {
            float b = StackRules.SeatTop(10.8f, 0.8f);
            var riders = new List<StackSlot>
            {
                new StackSlot(2f, StackRules.SeatTop(2f / FeedBox.BodyHeight(1f), 0.9f), 1),
                new StackSlot(1.5f, 1.5f, 2),
                new StackSlot(1f, 1f, 3),
            };
            var y = StackRules.SeatHeights(b, riders);
            Assert.Equal(b - 0.12f * 2f, y[0], 4);
            Assert.Equal(y[0] + riders[0].SeatTop - 0.12f * 1.5f, y[1], 4);
            Assert.Equal(y[1] + riders[1].SeatTop - 0.12f * 1f, y[2], 4);
        }

        [Fact]
        public void Seat_top_ignores_hats()
        {
            // Rule: the seat is the dome top for every kind. CapTop does not exist; the decor never enters the seat.
            Assert.Equal(FeedBox.BodyHeight(3.6f), StackRules.SeatTop(3.6f, 1f), 5);
        }

        [Fact]
        public void SeatLine_holds_kind_stage_body_top_and_seats()
        {
            var line = StackRules.SeatLine("Medic", 3, true, false, 3.21f, 3.2f, new[] { 3.1f, 4.2f });
            Assert.Contains("Medic", line); Assert.Contains("size stage 3", line); Assert.Contains("too big", line);
            Assert.Contains("3.21", line); Assert.Contains("3.10", line); Assert.Contains("4.20", line); Assert.Contains("awake", line);
        }

        [Fact]
        public void Host_code_has_no_renderer_bounds_or_ring()
        {
            foreach (var f in new[] { "BusinessGooAI.Stack.cs", "StackHost.cs" })
            {
                var text = File.ReadAllText(Path.Combine(Root(), "src", "Slimes", f));
                Assert.DoesNotContain("GetComponentsInChildren<Renderer>", text);
                Assert.DoesNotContain("Mathf.Cos", text);
            }
        }

        private static string Root()
        {
            var d = new DirectoryInfo(System.AppContext.BaseDirectory);
            while (d != null && !Directory.Exists(Path.Combine(d.FullName, "src", "Slimes"))) d = d.Parent;
            return d!.FullName;
        }
    }
}
