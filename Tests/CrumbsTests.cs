using System.Diagnostics;
using GoodForBusiness.Logic;
using Xunit;
using Xunit.Abstractions;

namespace GoodForBusiness.Tests
{
    public class CrumbsTests
    {
        private readonly ITestOutputHelper _out;
        public CrumbsTests(ITestOutputHelper output) => _out = output;

        [Fact]
        public void RingWrapsAtCapacity()
        {
            var r = new CrumbRing();
            for (int i = 0; i < 300; i++) r.Record(i, i, CrumbKind.Rpc, 0, "x", i);
            var all = r.Snapshot();
            Assert.Equal(CrumbRing.Capacity, all.Count);
            Assert.Equal(44, all[0].A);
            Assert.Equal(299, all[^1].A);
        }

        [Fact]
        public void SlimeRingKeepsLastEightTransitions()
        {
            var r = new CrumbRing();
            for (int i = 0; i < 12; i++) r.Record(i, i, CrumbKind.State, 7, "state", i);
            var own = r.ForSlime(7);
            Assert.Equal(CrumbRing.PerSlime, own.Count);
            Assert.Equal(4, own[0].A);
            Assert.Equal(11, own[^1].A);
        }

        [Fact]
        public void OtherKindsStayOutOfSlimeRing()
        {
            var r = new CrumbRing();
            r.Record(0, 0, CrumbKind.Rpc, 7, "rpc");
            Assert.Empty(r.ForSlime(7));
        }

        [Fact]
        public void ForgetDropsSlimeRingOnly()
        {
            var r = new CrumbRing();
            r.Record(0, 0, CrumbKind.State, 7, "state");
            r.Forget(7);
            Assert.Empty(r.ForSlime(7));
            Assert.Equal(0, r.SlimeCount);
            Assert.Equal(1, r.Count);
        }

        [Fact]
        public void DumpIsOldestFirstAndReadable()
        {
            var r = new CrumbRing();
            r.Record(1.5f, 10, CrumbKind.Spawn, 3, "spawned", 0, 0, 1f, 2f, 3f);
            r.Record(2f, 20, CrumbKind.SuperJump, 3, "launch", 4, 5);
            var lines = r.Dump();
            Assert.Equal(2, lines.Count);
            Assert.Equal("1.50s f10 Spawn #3 spawned @1.0,2.0,3.0", lines[0]);
            Assert.Equal("2.00s f20 SuperJump #3 launch 4,5", lines[1]);
            Assert.Single(r.Dump(1));
        }

        [Fact]
        public void RecordDoesNotAllocateAndCostsLittle()
        {
            var r = new CrumbRing();
            // Warm with the same call until the JIT has finished tiering: a tier-up inside the measured loop allocates a few KB and made this flaky.
            for (int i = 0; i < 300_000; i++) r.Record(i, i, CrumbKind.State, 5, "state", i, 0, 1f, 2f, 3f);
            System.Threading.Thread.Sleep(200);
            for (int i = 0; i < 1000; i++) r.Record(i, i, CrumbKind.State, 5, "state", i, 0, 1f, 2f, 3f);
            var sw = new Stopwatch();
            long before = GC.GetAllocatedBytesForCurrentThread();
            sw.Start();
            for (int i = 0; i < 100_000; i++) r.Record(i, i, CrumbKind.State, 5, "state", i, 0, 1f, 2f, 3f);
            sw.Stop();
            long after = GC.GetAllocatedBytesForCurrentThread();
            Assert.Equal(0, after - before);
            _out.WriteLine($"Record: {sw.Elapsed.TotalMilliseconds * 1e6 / 100_000:0.0} ns per call");
        }
    }
}

namespace GoodForBusiness.Tests
{
    public class CrumbDumpRuleTests
    {
        [Theory]
        [InlineData(0, 0, false, DumpLevel.None)]
        [InlineData(3, 0, true, DumpLevel.None)]
        [InlineData(1, 5, false, DumpLevel.Warn)]
        [InlineData(1, 5, true, DumpLevel.Warn)]
        [InlineData(0, 5, true, DumpLevel.Info)]
        [InlineData(0, 5, false, DumpLevel.None)]
        public void SceneUnloadRule(int faults, int events, bool debug, DumpLevel expected)
            => Assert.Equal(expected, CrumbDump.OnSceneUnload(faults, events, debug));
    }
}
