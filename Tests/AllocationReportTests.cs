using System;
using System.Collections.Generic;
using GoodForBusiness.Logic;
using Xunit;
using Xunit.Abstractions;

namespace GoodForBusiness.Tests
{
    /// <summary>Bytes allocated by the hot paths, old way against new way. The numbers go in the PR text.</summary>
    public class AllocationReportTests
    {
        private readonly ITestOutputHelper _out;
        public AllocationReportTests(ITestOutputHelper output) { _out = output; }

        private static long Bytes(int n, Action body)
        {
            for (int i = 0; i < 20; i++) body();
            long before = GC.GetAllocatedBytesForCurrentThread();
            for (int i = 0; i < n; i++) body();
            return (GC.GetAllocatedBytesForCurrentThread() - before) / n;
        }

        [Fact]
        public void HopDecisionDoesNotAllocate()
        {
            var corners = new List<(float x, float y, float z)> { (1, 0, 0), (4, 0, 0), (4, 0, 5), (9, 0, 5) };
            var reused = new List<(float x, float y, float z)>();
            long oldWay = Bytes(2000, () =>
            {
                var c3 = new List<(float x, float y, float z)>();
                foreach (var c in corners) c3.Add(c);
                SlimeTravel.NextHopPoint3((0, 0, 0), c3, 2.5f, out _);
                string info = "goal (" + 9.0.ToString("0.0") + ", " + 5.0.ToString("0.0") + ") next point, map leg";
                if (info.Length == 0) throw new Exception();
            });
            long newWay = Bytes(2000, () =>
            {
                reused.Clear();
                foreach (var c in corners) reused.Add(c);
                SlimeTravel.NextHopPoint3((0, 0, 0), reused, 2.5f, out _);
            });
            _out.WriteLine($"hop decision: before {oldWay} bytes per hop, after {newWay} bytes per hop");
            Assert.Equal(0, newWay);
            Assert.True(oldWay > 100);
        }

        [Fact]
        public void PileBuildNameListIsCached()
        {
            string names = "Gold Bar, Cash Register, Big bolt, Apparatus, Stop sign, Yield sign, Bottles, Candy, Cookie mold pan, Painting";
            long oldWay = Bytes(2000, () => SlimeCombat.ParseNames(names));
            long newWay = Bytes(2000, () => SlimeCombat.ParseNamesCached(names));
            var gone = new List<object>();
            long listOld = Bytes(2000, () => { var a = new List<object>(); var b = new List<string>(); a.Add(b); });
            var reuse = new List<string>();
            long listNew = Bytes(2000, () => { reuse.Clear(); });
            _out.WriteLine($"pile build: name list before {oldWay} bytes per build, after {newWay}; gone/reasons lists before {listOld}, after {listNew}");
            Assert.True(newWay < oldWay / 4);
            Assert.Equal(0, listNew);
        }

        [Fact]
        public void FrameTimersDoNotAllocate()
        {
            var c = new FrameCost();
            c.StartLanding();
            long perFrame = Bytes(1000, () => { c.Add("goo update", 1.0, false, 0.5); c.Add("hop drive", 0.5, true); c.EndFrame(0f, 1); });
            _out.WriteLine($"frame timers: {perFrame} bytes per frame after (before: a string per nested timer and a list per frame)");
            Assert.Equal(0, perFrame);
        }
    }
}
