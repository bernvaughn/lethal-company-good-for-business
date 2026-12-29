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
            Assert.NotNull(dance.Start(0f, "Raptor", 10f));
            // Ship leaving, then the chain, then orbit: each cause ends the state.
            foreach (var why in new[] { "ship leaving", "joins the chain", "in orbit" })
            {
                dance.End(5f, why);
                Assert.False(dance.On);
            }
        }
    }
}
