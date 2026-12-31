using System.Globalization;

namespace GoodForBusiness.Logic
{
    /// <summary>Text for the glow debug lines. Invariant culture. Pure.</summary>
    public static class GlowLog
    {
        private static string F(float v) => v.ToString("0.##", CultureInfo.InvariantCulture);
        private static string YN(bool v) => v ? "yes" : "no";
        private static string OnOff(bool v) => v ? "on" : "off";

        public static string Beacon(bool on, string reason, float factor, string weather) =>
            "Giant beacon " + OnOff(on) + " (" + reason + "), factor " + F(factor) + ", weather " + weather;

        public static string Beam(bool on, string reason, int targets, string weather) =>
            "Distraction beam " + OnOff(on) + " (" + reason + "), targets " + targets.ToString(CultureInfo.InvariantCulture) + ", weather " + weather;

        public static string GiantOnMoon(bool value, bool tooBig, bool landed, bool leaving, bool shipPhase, bool floating, bool dead, bool captured, string weather) =>
            "GiantOnMoon " + (value ? "true" : "false") + " (tooBig " + YN(tooBig) + ", landed " + YN(landed) + ", leaving " + YN(leaving)
            + ", shipPhase " + YN(shipPhase) + ", floating " + YN(floating) + ", dead " + YN(dead) + ", captured " + YN(captured) + "), weather " + weather;

        public static string Render(string weather, bool fog, float meanFreePath, bool volumetric, string shader, string keywords, int renderQueue, bool haloVisible, bool coreVisible) =>
            "Glow render: weather " + weather + ", fog " + OnOff(fog) + ", meanFreePath " + F(meanFreePath) + ", volumetric " + OnOff(volumetric)
            + ", shader " + shader + ", keywords [" + keywords + "], queue " + renderQueue.ToString(CultureInfo.InvariantCulture)
            + ", halo visible " + YN(haloVisible) + ", core visible " + YN(coreVisible);
    }
}
