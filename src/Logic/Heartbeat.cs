using System.Globalization;
using System.Text;

namespace GoodForBusiness.Logic
{
    /// <summary>Formats the 30 s heartbeat line. The driver feeds the numbers.</summary>
    public static class Heartbeat
    {
        public static string Format(string phase, string moon, int players, int slimes, string byState,
            double loopAvgMs, double loopMaxMs, double crumbsMs, string faults)
        {
            var inv = CultureInfo.InvariantCulture;
            var sb = new StringBuilder(160);
            sb.Append("heartbeat phase=").Append(phase)
                .Append(" moon=").Append(moon)
                .Append(" players=").Append(players)
                .Append(" slimes=").Append(slimes);
            if (byState.Length > 0) sb.Append(" (").Append(byState).Append(')');
            sb.Append(" loop=").Append(loopAvgMs.ToString("0.00", inv)).Append('/').Append(loopMaxMs.ToString("0.00", inv)).Append("ms")
                .Append(" crumbs=").Append(crumbsMs.ToString("0.000", inv)).Append("ms")
                .Append(" faults=").Append(faults.Length == 0 ? "0" : faults);
            return sb.ToString();
        }
    }
}
