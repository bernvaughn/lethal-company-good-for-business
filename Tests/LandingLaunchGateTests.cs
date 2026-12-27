using GoodForBusiness.Logic;
using Xunit;

namespace GoodForBusiness.Tests
{
    public class LandingLaunchGateTests
    {
        private static LandingLaunchFacts Orbiting() => new LandingLaunchFacts { TooBig = true, Alive = true, OnShip = true, Floating = true };

        [Fact]
        public void PorterWithAnOpenRunFromTheLastLandingIsReadyAndItsRunEnds()
        {
            var f = Orbiting();
            f.PorterActive = true;
            Assert.Equal(LaunchGateStep.Ready, LandingLaunchGate.Decide(f, out _, out var end));
            Assert.Equal("Porter run", end);
        }

        [Fact]
        public void OtherJobsDoNotBlockEither()
        {
            var f = Orbiting();
            f.JobBusy = true;
            Assert.Equal(LaunchGateStep.Ready, LandingLaunchGate.Decide(f, out _, out var end));
            Assert.Equal("job", end);
            f = Orbiting();
            f.Errand = true;
            Assert.Equal(LaunchGateStep.Ready, LandingLaunchGate.Decide(f, out _, out end));
            Assert.Equal("errand", end);
        }

        [Fact]
        public void SlimeOnTheDeckIsReadyWithNoJob()
        {
            var f = Orbiting();
            f.Floating = false;
            f.AtDeck = true;
            Assert.Equal(LaunchGateStep.Ready, LandingLaunchGate.Decide(f, out _, out var end));
            Assert.Null(end);
        }

        [Fact]
        public void ShortStatesWaitWithANamedReason()
        {
            var f = Orbiting();
            f.Hopping = true;
            Assert.Equal(LaunchGateStep.Wait, LandingLaunchGate.Decide(f, out var why, out _));
            Assert.Equal("hopping", why);
        }

        [Fact]
        public void CapturedAwayOrInFacilitySlimesAreNotPresent()
        {
            foreach (var mod in new[] { 0, 1, 2 })
            {
                var f = Orbiting();
                if (mod == 0) f.Captured = true;
                if (mod == 1) f.Away = true;
                if (mod == 2) f.InFacility = true;
                Assert.False(LandingLaunchGate.Present(f));
                Assert.Equal(LaunchGateStep.NotPresent, LandingLaunchGate.Decide(f, out _, out _));
            }
        }

        [Fact]
        public void LinesCountPresentLaunchedAndLate()
        {
            var plan = LandingLaunchLines.Plan(32, 30, 0, 2, LandingLaunchLines.Reasons(new[] { "hopping", "hopping" }));
            Assert.Contains("32 too-big slimes present", plan);
            Assert.Contains("30 launched", plan);
            Assert.Contains("hopping: 2", plan);
            var end = LandingLaunchLines.End(32, 30, 2, 0, 0, "");
            Assert.Contains("32 present", end);
            Assert.Contains("2 launched late", end);
            Assert.Equal("Landing launch: late, Porter: hopping", LandingLaunchLines.Late("Porter", "hopping"));
        }

        [Fact]
        public void LeftoverLineNamesTheJobAndTheReason()
        {
            var s = LandingLaunchLines.Leftover("Porter", "too big", new[] { "Porter run" }, "ship left");
            Assert.Contains("Porter run", s);
            Assert.Contains("ship left", s);
        }
    }
}
