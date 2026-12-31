using GoodForBusiness.Logic;
using Xunit;

namespace GoodForBusiness.Tests
{
    public class GlowLogTests
    {
        [Fact]
        public void BeaconLine() =>
            Assert.Equal("Giant beacon on (giant on moon), factor 0.55, weather Stormy", GlowLog.Beacon(true, "giant on moon", 0.55f, "Stormy"));

        [Fact]
        public void BeamLine() =>
            Assert.Equal("Distraction beam off (no target), targets 0, weather Clear", GlowLog.Beam(false, "no target", 0, "Clear"));

        [Fact]
        public void GiantOnMoonLine() =>
            Assert.Equal("GiantOnMoon true (tooBig yes, landed yes, leaving no, shipPhase no, floating no, dead no, captured no), weather Stormy",
                GlowLog.GiantOnMoon(true, true, true, false, false, false, false, false, "Stormy"));

        [Fact]
        public void RenderLine() =>
            Assert.Equal("Glow render: weather Foggy, fog on, meanFreePath 12.5, volumetric off, shader HDRP/Unlit, keywords [A B], queue 3100, halo visible yes, core visible no",
                GlowLog.Render("Foggy", true, 12.5f, false, "HDRP/Unlit", "A B", 3100, true, false));
    }
}
