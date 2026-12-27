using GoodForBusiness.Logic;
using Xunit;

namespace GoodForBusiness.Tests
{
    public class JobCourageTests
    {
        [Theory]
        [InlineData(true, true, false, false, ThreatStance.Ignore)]
        [InlineData(true, true, true, false, ThreatStance.Flee)]
        [InlineData(true, true, false, true, ThreatStance.Flee)]
        [InlineData(true, false, true, true, ThreatStance.Cautious)]
        [InlineData(false, true, true, true, ThreatStance.Cautious)]
        [InlineData(false, true, false, false, ThreatStance.Cautious)]
        public void Stance_Table(bool brave, bool onJob, bool targeted, bool hit, ThreatStance expect)
            => Assert.Equal(expect, JobCourage.Stance(brave, onJob, targeted, hit));

        [Fact]
        public void Resume_NeedsNoTarget_AndTimeOutOfReach()
        {
            Assert.False(JobCourage.Resume(true, 10f, 20f));
            Assert.False(JobCourage.Resume(false, 2.9f, 5f));
            Assert.True(JobCourage.Resume(false, 3f, 5f));
            Assert.True(JobCourage.Resume(false, 0f, 12f));
        }

        [Fact]
        public void LogLines_HaveTheAgreedShape()
        {
            Assert.Equal("Slime ignores (Stegosaurus, Porter): not targeted, 7.5 m", JobCourage.IgnoreLine("Stegosaurus", "Porter", 7.5f));
            Assert.Equal("Slime flees (MouthDog, Scout): targeted", JobCourage.FleeLine("MouthDog", "Scout"));
            Assert.Equal("Slime resumes (Porter): Porter run", JobCourage.ResumeLine("Porter", "Porter run"));
        }

        [Fact]
        public void Tally_CountsPerKindAndWhy()
        {
            var t = new JobTally();
            Assert.Equal("Jobs this landing: none; doors reached: on foot 0, by fallback 0", t.Line());
            t.Start("Porter"); t.Start("Porter"); t.Start("Porter"); t.Start("Scout");
            t.Finish("Porter"); t.Finish("Porter"); t.Abandon("Porter", "run timed out");
            Assert.Equal("Jobs this landing: Porter started 3, finished 2, abandoned 1 (run timed out 1); Scout started 1, finished 0, abandoned 0; doors reached: on foot 0, by fallback 0", t.Line());
            t.Reset();
            Assert.Equal("Jobs this landing: none; doors reached: on foot 0, by fallback 0", t.Line());
        }

        [Fact]
        public void RunClock_SkipsPausesAndGaps()
        {
            var c = new RunClock();
            c.Tick(10f); c.Tick(11f);
            Assert.Equal(1f, c.Active, 3);
            c.Tick(12f, paused: true);
            Assert.Equal(1f, c.Active, 3);
            c.Tick(40f); // a long gap: a hold, a flee or a hop
            Assert.Equal(1f, c.Active, 3);
            c.Tick(41f);
            Assert.Equal(2f, c.Active, 3);
        }

        [Fact]
        public void TimedOut_NotWhileGettingCloser()
        {
            Assert.False(PorterRules.TimedOut(100f, 150f, 0f));
            Assert.True(PorterRules.TimedOut(151f, 150f, 0f));
            Assert.False(PorterRules.TimedOut(151f, 150f, 2f));
            Assert.True(PorterRules.TimedOut(151f, 150f, 1.9f));
        }

        [Fact]
        public void SeenGivesAZeroRow()
        {
            var t = new JobTally();
            t.Seen("Porter");
            Assert.Equal("Jobs this landing: Porter started 0, finished 0, abandoned 0; doors reached: on foot 0, by fallback 0", t.Line());
        }
    
        [Fact]
        public void OnMonsterHit_RoamingStepsAway_OnJobKeepsJobFlee()
        {
            Assert.Equal(JobCourage.HitAction.StepAway, JobCourage.OnMonsterHit(true, false));
            Assert.Equal(JobCourage.HitAction.StepAway, JobCourage.OnMonsterHit(false, true));
            Assert.Equal(JobCourage.HitAction.KeepJobFlee, JobCourage.OnMonsterHit(true, true));
        }

        [Fact]
        public void FleeLine_Reasons()
        {
            Assert.Equal("Slime flees (Stegosaurus, Porter): hit", JobCourage.FleeLine("Stegosaurus", "Porter", "hit"));
            Assert.Equal("Slime flees (Stegosaurus, Porter): targeted", JobCourage.FleeLine("Stegosaurus", "Porter"));
        }
    }
}
