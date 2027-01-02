using GoodForBusiness.Logic;
using Xunit;

namespace GoodForBusiness.Tests
{
    public class KeepClearScanTests
    {
        [Fact]
        public void FiveMinutes_AtSixtyFps_StartsAtMostThirtyScans()
        {
            var s = new KeepClearSchedule();
            for (int f = 0; f < 5 * 60 * 60; f++)
            {
                float now = f / 60f;
                if (s.TryStart(3, now)) s.Commit(3, now); // the scan ends in the frame it starts: the best case for the count
            }
            Assert.True(s.Started <= 30, "scans " + s.Started);
            Assert.True(s.Started >= 1);
        }

        [Fact]
        public void ANewBuild_StartsOneScan_AndIsNotReadyUntilItCommits()
        {
            var s = new KeepClearSchedule();
            Assert.False(s.IsReady(1));
            Assert.True(s.TryStart(1, 0f));
            Assert.False(s.TryStart(1, 0.1f)); // running: no second start
            Assert.False(s.IsReady(1));
            s.Commit(1, 0.2f);
            Assert.True(s.IsReady(1));
            Assert.False(s.IsReady(2));        // a newer walk map build: not ready, a query would read an old list
            Assert.True(s.TryStart(2, 0.3f));
        }

        [Fact]
        public void Queries_NeverStartAScan()
        {
            var s = new KeepClearSchedule();
            s.TryStart(1, 0f); s.Commit(1, 0f);
            int before = s.Started;
            for (int i = 0; i < 20; i++) Assert.True(s.IsReady(1)); // twenty retries at the same spot and build
            Assert.Equal(before, s.Started);
        }

        [Fact]
        public void AFailedScan_RetriesAfterTheGap_NotEveryFrame()
        {
            var s = new KeepClearSchedule();
            s.TryStart(1, 0f); s.Abort(0f);
            Assert.False(s.IsReady(1));
            Assert.True(s.TryStart(1, 0.1f)); // no list yet: it tries at once
            s.Abort(0.1f);
            Assert.True(s.TryStart(1, 0.2f));
        }

        [Fact]
        public void ShipStackSpotQueries_CallNoScan()
        {
            var d = new System.IO.DirectoryInfo(System.AppContext.BaseDirectory);
            while (d != null && !System.IO.File.Exists(System.IO.Path.Combine(d.FullName, "Tests", "GoodForBusiness.Tests.csproj"))) d = d.Parent;
            Assert.NotNull(d);
            var text = System.IO.File.ReadAllText(System.IO.Path.Combine(d!.FullName, "src", "Slimes", "ShipStackSpots.cs"));
            Assert.DoesNotContain("Ensure(", text);
            Assert.DoesNotContain("FindObjectOfType", text.Substring(0, text.IndexOf("private static System.Collections.IEnumerator Steps")));
        }
    }
}
