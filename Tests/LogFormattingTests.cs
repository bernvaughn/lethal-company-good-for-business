using System.Globalization;
using GoodForBusiness.Logic;
using Xunit;

namespace GoodForBusiness.Tests
{
    public class LogFormattingTests
    {
        [Fact]
        public void DecimalCommaCulture_KeepsDecimalPointsInLogs()
        {
            var original = CultureInfo.CurrentCulture;
            var culture = (CultureInfo)CultureInfo.InvariantCulture.Clone();
            culture.NumberFormat.NumberDecimalSeparator = ",";
            try
            {
                CultureInfo.CurrentCulture = culture;
                Assert.Contains("distance 6.2 m, limit 4.5 m", InteractReach.RefusalText("Feed", "out of reach", 6.2f, 4.5f));
                Assert.Contains("longest slice 0.0 ms", new SliceRunner(Array.Empty<int>().GetEnumerator()).Summary());
                Assert.EndsWith("found at (-1.5, 2.0, 0.7)", LandingLaunchLines.Gordion(1, 1, 1, 1, 0, 0, 0, "found", -1.5f, 2f, 0.7f));
            }
            finally { CultureInfo.CurrentCulture = original; }
        }
    }
}
