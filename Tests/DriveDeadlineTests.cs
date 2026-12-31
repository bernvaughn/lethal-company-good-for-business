using GoodForBusiness.Logic;
using Xunit;

namespace GoodForBusiness.Tests
{
    public class DriveDeadlineTests
    {
        [Fact]
        public void OverAfterFourMilliseconds()
        {
            var d = new DriveDeadline(1000, 1000);
            Assert.False(d.Over(1003));
            Assert.True(d.Over(1004));
        }

        [Fact]
        public void NoDeadlineIsNeverOver()
        {
            Assert.False(default(DriveDeadline).Over(long.MaxValue));
        }

        [Fact]
        public void CurrentDeadlineIsExpiredWhenItsTimeHasPassed()
        {
            var old = DriveDeadline.Current;
            try
            {
                DriveDeadline.Current = new DriveDeadline(1, System.Diagnostics.Stopwatch.Frequency);
                Assert.True(DriveDeadline.Expired);
            }
            finally { DriveDeadline.Current = old; }
        }

        [Fact]
        public void CappedTurnStillChargesTheFrameBudget()
        {
            var turns = new SearchTurns(3.0);
            Assert.True(turns.TryBegin(1, 10));
            turns.End(10, 4.0);
            Assert.False(turns.TryBegin(2, 10));
            Assert.True(turns.TryBegin(2, 11));
        }

        [Fact]
        public void SizeStepNeedsFivePercentAndThreeSeconds()
        {
            Assert.True(SizeStep.ShouldApply(0f, 2f, 0f, 0f));
            Assert.False(SizeStep.ShouldApply(2f, 2.05f, 0f, 10f));
            Assert.False(SizeStep.ShouldApply(2f, 2.5f, 9f, 10f));
            Assert.True(SizeStep.ShouldApply(2f, 2.5f, 0f, 10f));
            Assert.True(SizeStep.ShouldApply(2f, 2.01f, 9.9f, 10f, true));
        }

        [Fact]
        public void SlowCallNamesTheLongestStepAndStaysQuietWhenFast()
        {
            var c = new SlowCall();
            c.Note("drive path", 2);
            c.Note("drive hop test", 12);
            c.Note("drive crowd", 3);
            Assert.Null(c.Line("hop drive", 9.5, "Medic", "g"));
            var line = c.Line("hop drive", 20.5, "Medic #4", "goal x");
            Assert.Contains("step drive hop test 12.00 ms", line);
            Assert.Contains("Medic #4", line);
            Assert.Contains("goal x", line);
        }

        [Fact]
        public void IdleAboardWithNoJobGoalIsNotStuck()
        {
            Assert.True(CrowdRules.IdleAboard(true, true, false, false));
            Assert.False(CrowdRules.IdleAboard(true, true, false, true));
            Assert.False(CrowdRules.IdleAboard(true, true, true, false));
            Assert.False(CrowdRules.IdleAboard(false, true, false, false));
            Assert.False(CrowdRules.IdleAboard(true, false, false, false));
        }
    }
}
