using GoodForBusiness.Logic;
using Xunit;

namespace GoodForBusiness.Tests
{
    public class JumpRefusalsTests
    {
        private const string Spot = "no clear landing spot near the destination";

        [Fact]
        public void TwoIdenticalRefusals_ChangeThePlanToWider()
        {
            var r = new JumpRefusals();
            Assert.Equal(JumpPlan.Normal, r.Note(10f, 20f, Spot, 0f));
            Assert.Equal(JumpPlan.Wider, r.Note(10.2f, 19.8f, Spot, 2f));
            Assert.Equal(JumpPlan.Wider, r.PlanFor(10f, 20f, 3f));
        }

        [Fact]
        public void ARefusedWiderTry_HoldsTheJumpFor120Seconds()
        {
            var r = new JumpRefusals();
            r.Note(1f, 1f, Spot, 0f);
            r.Note(1f, 1f, Spot, 2f);
            Assert.Equal(JumpPlan.OnFoot, r.Note(1f, 1f, JumpRefusals.NoArc, 4f));
            Assert.True(r.IsHeld(1f, 1f, 100f));
            Assert.False(r.IsHeld(1f, 1f, 4f + JumpRefusals.HoldSeconds));
            Assert.Equal(JumpPlan.Normal, r.PlanFor(1f, 1f, 200f));
        }

        [Fact]
        public void ADifferentDestinationOrReason_DoesNotCount()
        {
            var r = new JumpRefusals();
            r.Note(1f, 1f, Spot, 0f);
            Assert.Equal(JumpPlan.Normal, r.Note(9f, 9f, Spot, 1f));
            Assert.Equal(JumpPlan.Normal, r.Note(1f, 1f, JumpRefusals.NoArc, 2f));
        }

        [Fact]
        public void SpotCounts_DoNotMakeRefusalsDiffer()
        {
            var r = new JumpRefusals();
            r.Note(1f, 1f, "no clear landing spot near the destination (13 tried)", 0f);
            Assert.Equal(JumpPlan.Wider, r.Note(1f, 1f, "no clear landing spot near the destination (12 tried)", 2f));
        }

        [Theory]
        [InlineData("jump gate busy")]
        [InlineData("cooling down")]
        [InlineData("too close")]
        [InlineData("a monster attacks it within reach")]
        public void UncountedReasons_ChangeNothing(string why)
        {
            var r = new JumpRefusals();
            for (int k = 0; k < 5; k++) Assert.Equal(JumpPlan.Normal, r.Note(1f, 1f, why, k));
        }

        [Fact]
        public void AStartedFlightAndReset_ClearTheCount()
        {
            var r = new JumpRefusals();
            r.Note(1f, 1f, Spot, 0f);
            r.Note(1f, 1f, Spot, 1f);
            r.Clear(1f, 1f);
            Assert.Equal(JumpPlan.Normal, r.PlanFor(1f, 1f, 2f));
            r.Note(1f, 1f, Spot, 0f);
            r.Note(1f, 1f, Spot, 1f);
            r.Reset();
            Assert.Equal(JumpPlan.Normal, r.PlanFor(1f, 1f, 2f));
        }

        [Fact]
        public void PlanLines_NameTheChange()
        {
            Assert.Contains("wider ring", JumpRefusals.PlanLine("Scavenger", Spot, JumpPlan.Wider));
            Assert.Contains("120 s", JumpRefusals.PlanLine("Scavenger", Spot, JumpPlan.OnFoot));
        }

        [Fact]
        public void WideCandidates_ReachFartherThanTheDefault()
        {
            var normal = SuperJumpSpots.Candidates((0f, 0f), 1f);
            var wide = SuperJumpSpots.WideCandidates((0f, 0f), 1f);
            float Far(System.Collections.Generic.List<(float x, float z)> l) { float m = 0; foreach (var p in l) m = System.Math.Max(m, System.MathF.Sqrt(p.x * p.x + p.z * p.z)); return m; }
            Assert.True(Far(wide) > Far(normal) + 4f);
        }

        [Fact]
        public void WidenedRescueRing_ReachesPastTheRescueRing()
        {
            var rescue = HelperJump.RescueRing((0f, 0f), 1f);
            var wider = SuperJumpSpots.Widened(rescue, (0f, 0f), 1f, true);
            float Far(System.Collections.Generic.IEnumerable<(float x, float z)> l) { float m = 0; foreach (var p in l) m = System.Math.Max(m, System.MathF.Sqrt(p.x * p.x + p.z * p.z)); return m; }
            Assert.True(wider.Count > rescue.Count);
            Assert.True(Far(wider) > Far(rescue) + 3f);
            Assert.Equal(rescue[0], wider[0]);
        }

        [Fact]
        public void DoorLanding_DefaultCandidatesStayAsToday()
        {
            Assert.Equal(15, DoorLanding.Candidates((0f, 0f), (0f, 1f), 1f, 1f, 0).Count);
        }
    }

    public class SuperJumpPurposeTests
    {
        [Theory]
        [InlineData(true, true, "to a player in need")]
        [InlineData(true, false, "to its destination")]
        [InlineData(false, true, "to its destination")]
        public void PlayerInNeed_OnlyForRescueOrMedicWithAPlayer(bool rescueOrMedic, bool need, string expected) =>
            Assert.Equal(expected, SuperJumpPurpose.Label(rescueOrMedic, need, false, false, null, false, null));

        [Fact]
        public void OtherPurposes_KeepTheirOrder()
        {
            Assert.Equal("to a monster to distract", SuperJumpPurpose.Label(false, false, true, true, "x", false, null));
            Assert.Equal("to door, main entrance", SuperJumpPurpose.Label(true, false, false, true, null, false, null));
            Assert.Equal("home, from fire exit 1", SuperJumpPurpose.Label(true, false, false, false, null, true, "fire exit 1"));
            Assert.Equal("going home", SuperJumpPurpose.Label(false, false, false, false, null, true, null));
        }
    }
}
