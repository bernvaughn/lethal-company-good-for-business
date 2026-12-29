using System;
using GoodForBusiness.Logic;
using Xunit;

namespace GoodForBusiness.Tests
{
    public class DanceLeakTests
    {
        [Fact]
        public void DistractingSlimeHasNoDanceStateInChainOrOrbit()
        {
            var dance = new DistractDance();
            var vs = new SlimeVisualStates();
            Assert.NotNull(dance.Start(0f, "Raptor", 10f));
            vs.DistractDance = true; vs.EmoteDance = true; vs.HappyHold = true; vs.Hurt = true; vs.Scared = true;
            // Ship leaving, then the chain, then orbit: each cause ends the state.
            foreach (var why in new[] { "ship leaving", "joins the chain", "in orbit" })
            {
                dance.End(5f, why); vs.Clear();
                Assert.False(dance.On);
                Assert.False(vs.Any);
            }
            foreach (VisualState s in Enum.GetValues(typeof(VisualState)))
                Assert.Equal(s == VisualState.Neutral, FloatPose.Allows(s, true));
            foreach (VisualState s in Enum.GetValues(typeof(VisualState)))
                Assert.True(FloatPose.Allows(s, false));
        }

        [Fact]
        public void NewLandingClearsEverything()
        {
            var vs = new SlimeVisualStates { DistractDance = true, HappyHold = true };
            vs.Clear();
            Assert.False(vs.Any);
        }
    }
}
