using GoodForBusiness.Logic;
using Xunit;

namespace GoodForBusiness.Tests
{
    public class DistractStartTests
    {
        [Theory]
        [InlineData(0f, 40f, 12f)]
        [InlineData(3f, 40f, 18f)]
        [InlineData(9f, 40f, 40f)]
        [InlineData(9f, 30f, 30f)]
        [InlineData(1f, 8f, 8f)]
        public void StartMetersIsSpeedTimesSixClampedToTwelveAndTheReach(float speed, float reach, float expected)
            => Assert.Equal(expected, DistractStart.StartMeters(speed, reach));

        [Fact]
        public void ChaseAlwaysTriggersAndACalmMonsterNeedsToBeNear()
        {
            Assert.True(DistractStart.Triggers(true, 500f, 3f, 40f));
            Assert.True(DistractStart.Triggers(false, 18f, 3f, 40f));
            Assert.False(DistractStart.Triggers(false, 18.1f, 3f, 40f));
            Assert.False(DistractStart.Triggers(false, float.PositiveInfinity, 3f, 40f));
        }

        [Fact]
        public void ReachIsAHardLimit()
        {
            Assert.False(DistractStart.OutOfReach(40f, 40f));
            Assert.True(DistractStart.OutOfReach(40.1f, 40f));
        }

        [Fact]
        public void ChaseTrackerFindsTheStartAndLogsTooFarOncePerChase()
        {
            var t = new ChaseTracker();
            Assert.False(t.Update(1, false));
            Assert.True(t.Update(1, true));
            Assert.False(t.Update(1, true));
            Assert.True(t.TryMarkTooFar(1));
            Assert.False(t.TryMarkTooFar(1));
            Assert.False(t.Update(1, false));
            Assert.True(t.Update(1, true));
            Assert.True(t.TryMarkTooFar(1));
            Assert.True(t.TryMarkTooFar(2));
        }

        [Fact]
        public void ResetForgetsTheChases()
        {
            var t = new ChaseTracker();
            t.Update(1, true);
            t.TryMarkTooFar(1);
            t.Reset();
            Assert.True(t.Update(1, true));
            Assert.True(t.TryMarkTooFar(1));
        }

        [Fact]
        public void JudgeUsesTheKindRuleFirst()
        {
            Assert.True(DrawOutcome.Judge(true, null, true, "Vah", 0f).Takes);
            Assert.Equal("pouncing", DrawOutcome.Judge(false, "pouncing", false, "Vah", -9f).Reason);
            Assert.False(DrawOutcome.Judge(false, null, false, null, -9f).Takes);
        }

        [Fact]
        public void JudgeOfAMonsterWithoutAKindRule()
        {
            Assert.Equal("the slime stayed quiet", DrawOutcome.Judge(null, "the slime stayed quiet", false, null, -9f).Reason);
            Assert.False(DrawOutcome.Judge(null, null, true, null, -9f).Takes);
            Assert.False(DrawOutcome.Judge(null, null, false, "Vah", -9f).Takes);
            Assert.True(DrawOutcome.Judge(null, null, false, null, -2f).Takes);
            Assert.False(DrawOutcome.Judge(null, null, false, null, -1f).Takes);
        }

        [Fact]
        public void LogText()
        {
            Assert.Equal("Distraction Slime: too far to help (73 m)", DistractStart.TooFar(72.6f));
            Assert.Equal("Distraction Slime: Raptor takes the slime as target", DistractStart.Takes("Raptor"));
            Assert.Equal("Distraction Slime: Raptor keeps Vahncakes: pouncing", DistractStart.Keeps("Raptor", "Vahncakes", "pouncing"));
            Assert.Equal("Distraction Slime: Raptor keeps its own path: x", DistractStart.Keeps("Raptor", null, "x"));
        }

        [Theory]
        [InlineData(0, false)]
        [InlineData(1, true)]
        [InlineData(2, true)]
        [InlineData(3, true)]
        [InlineData(4, true)]
        [InlineData(5, false)]
        [InlineData(6, false)]
        public void RaptorChasesInStalkChaseCallAndPounce(int state, bool chases) => Assert.Equal(chases, RaptorDraw.ChasesPlayer(state));

        [Fact]
        public void RaptorCannotBeSteeredWhilePouncing()
        {
            Assert.Equal("Distraction Slime: Raptor (state 0) takes the slime as target", DistractStart.Takes("Raptor", 0));
            Assert.Equal("Distraction Slime: Raptor keeps its own path: pouncing (state 4)", DistractStart.Keeps("Raptor", null, "pouncing", 4));
            Assert.Equal("not in help-call mode", DrawOutcome.Judge(false, null, false, null, 0f, "not in help-call mode").Reason);
            Assert.Equal("pouncing", RaptorDraw.WhyNotSettable(4));
            Assert.Null(RaptorDraw.WhyNotSettable(2));
            Assert.Null(RaptorDraw.WhyNotSettable(0));
        }

        [Fact]
        public void PickTargetNeedsAChaseOrANearPlayer()
        {
            var ig = SlimeCombat.ParseNames(SlimeCombat.DefaultIgnored);
            var nv = SlimeCombat.ParseNames("");
            var far = new DistractMonster { Name = "MouthDog", Alive = true, Outside = true, Pos = (30f, 0f), Speed = 3f };
            var players = new[] { (0f, 0f) };
            var skips = new System.Collections.Generic.List<(int index, DistractSkip why)>();
            Assert.Equal(-1, DistractRoute.PickTarget(new[] { far }, players, null, (30f, 0f), 0f, true, 40f, ig, nv, skips));
            Assert.Equal(DistractSkip.NoThreat, skips[0].why);
            far.Chasing = true;
            Assert.Equal(0, DistractRoute.PickTarget(new[] { far }, players, null, (30f, 0f), 0f, true, 40f, ig, nv));
            far.Chasing = false;
            far.Speed = 6f; // 36 m start distance
            Assert.Equal(0, DistractRoute.PickTarget(new[] { far }, players, null, (30f, 0f), 0f, true, 40f, ig, nv));
        }
    }
}
