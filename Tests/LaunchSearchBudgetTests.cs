using GoodForBusiness.Logic;
using Xunit;

namespace GoodForBusiness.Tests;

public class FallbackSpreadBudgetTests
{
    private readonly Xunit.Abstractions.ITestOutputHelper _out;
    public FallbackSpreadBudgetTests(Xunit.Abstractions.ITestOutputHelper o) { _out = o; }

    private static readonly (float x, float z) Min = (-12f, -11f), Max = (11f, 10.7f);

    [Fact]
    public void OldScanWithAnAlwaysBlockedPredicateWalksAllRings()
    {
        int calls = 0;
        var pts = FallbackSpread.Points(Min, Max, (1f, 0f), new[] { 3f }, 4f, 1f, (c, r) => { calls++; return true; },
            int.MaxValue, float.MaxValue, 400, out bool cut);
        _out.WriteLine("old calls: " + calls);
        Assert.False(cut);
        Assert.True(calls > 1_000_000, "old behaviour, for the PR: " + calls);
        Assert.Single(pts);
    }

    [Fact]
    public void CappedScanStopsAtMaxChecksAndStillGivesEverySlimeAPoint()
    {
        int calls = 0;
        var radii = new[] { 3f, 3f, 2f, 1.5f };
        var pts = FallbackSpread.Points(Min, Max, (1f, 0f), radii, 4f, 1f, (c, r) => { calls++; return true; }, 150, FallbackSpread.MaxGap, FallbackSpread.MaxRings, out bool cut);
        Assert.True(cut);
        Assert.True(calls <= 150);
        Assert.Equal(radii.Length, pts.Length);
        Assert.Equal(radii.Length, new HashSet<(float, float)>(pts).Count); // no shared point
    }

    [Fact]
    public void ZeroChecksRunsNoPredicate()
    {
        int calls = 0;
        var pts = FallbackSpread.Points(Min, Max, (1f, 0f), new[] { 3f }, 4f, 1f, (c, r) => { calls++; return true; }, 0, FallbackSpread.MaxGap, FallbackSpread.MaxRings, out bool cut);
        Assert.Equal(0, calls);
        Assert.True(cut);
        Assert.Single(pts);
    }

    [Fact]
    public void GapLimitEndsTheScan()
    {
        int calls = 0;
        FallbackSpread.Points(Min, Max, (1f, 0f), new[] { 3f }, 4f, 1f, (c, r) => { calls++; return true; }, int.MaxValue, 40f, 400, out bool cut);
        Assert.True(cut);
        Assert.True(calls < 20000);
    }

    [Fact]
    public void OpenGroundNeedsNoCut()
    {
        var pts = FallbackSpread.Points(Min, Max, (1f, 0f), new[] { 3f, 3f }, 4f, 1f, null, 100, 150f, 400, out bool cut);
        Assert.False(cut);
        Assert.NotEqual(pts[0], pts[1]);
    }
}

public class LaunchSearchBudgetTests
{
    [Fact]
    public void OneSearchIsCappedAndStopsOnce()
    {
        var b = new LaunchSearchBudget();
        Assert.True(b.Begin(1));
        int ran = 0;
        while (b.Charge(9)) ran++;
        Assert.True(ran * 9 <= LaunchSearchBudget.PerSearch);
        Assert.True(b.Exhausted);
        Assert.False(b.Charge(1));
    }

    [Fact]
    public void FrameCapAllowsTwoSearchesThenDefersWithZeroCost()
    {
        var b = new LaunchSearchBudget();
        for (int i = 0; i < 2; i++) { Assert.True(b.Begin(7)); while (b.Charge(1)) { } }
        Assert.False(b.Begin(7));
        Assert.Equal(LaunchSearchBudget.PerSearch, b.Used); // the deferred call charged nothing more
        Assert.True(b.Begin(8)); // next frame
    }

    [Fact]
    public void FiftySlimesShareOneFrameCapAndDeferredSlimesFinish()
    {
        var budget = new LaunchSearchBudget();
        int pending = 50;
        for (int frame = 1; frame <= 25; frame++)
        {
            int cost = 0;
            while (pending > 0 && budget.Begin(frame))
            {
                Assert.True(budget.Charge(LaunchSearchBudget.PerSearch));
                cost += budget.Used;
                pending--;
            }
            Assert.Equal(LaunchSearchBudget.PerFrame, cost);
        }
        Assert.Equal(0, pending);
    }

    [Fact]
    public void CappedLandingPlanStopsBeforeScanningMoreBands()
    {
        int probes = 0;
        bool Blocked((float x, float z) c, float r) { probes++; return false; }
        var plan = RingSpots.PlanTwoPass(Enumerable.Repeat(3f, 25).ToArray(), (-12f, -11f), (11f, 10.7f),
            (1f, 0f), Array.Empty<(float, float, float)>(), Blocked, Blocked, 4f, 30f, 150f, 10f, 1f, 0.2f,
            stop: () => probes >= 100);
        Assert.Equal(100, probes);
        Assert.All(plan.Spots, spot => Assert.Null(spot));
    }
}

public class LaunchRetryTests
{
    private static int Tries(float frameSeconds, float totalSeconds)
    {
        var r = new LaunchRetry(5f, 3);
        int tries = 0, frame = 0;
        for (float t = 0f; t < totalSeconds; t += frameSeconds) if (r.TryNow(1, t, ++frame)) tries++;
        return tries;
    }

    [Fact]
    public void SameNumberOfTriesAtSixtyFpsAndAtNineSecondsPerFrame()
    {
        Assert.Equal(3, Tries(1f / 60f, 600f));
        Assert.Equal(3, Tries(9f, 600f));
    }

    [Fact]
    public void WaitsBetweenTriesAndNeverRetriesInTheSameFrame()
    {
        var r = new LaunchRetry(5f, 3);
        Assert.True(r.TryNow(1, 0f, 1));
        Assert.False(r.TryNow(1, 1f, 2));
        Assert.False(r.TryNow(1, 100f, 1));
        Assert.False(r.TryNow(1, 100f, 2)); // even a long stall must leave a frame free
        Assert.True(r.TryNow(1, 101f, 3));
    }

    [Fact]
    public void GiveUpIsLoggedOnce()
    {
        var r = new LaunchRetry(1f, 2);
        r.TryNow(1, 0f, 1); r.TryNow(1, 1f, 3);
        Assert.True(r.GaveUp(1));
        Assert.True(r.ShouldLogGiveUp(1));
        Assert.False(r.ShouldLogGiveUp(1));
        Assert.False(r.TryNow(1, 50f, 50));
    }
}

public class ChainLandingHandoffTests
{
    [Theory]
    [InlineData(ChainSlot.Waiting, ChainHandoff.ToOrbit)]
    [InlineData(ChainSlot.InChain, ChainHandoff.ToOrbit)]
    [InlineData(ChainSlot.Releasing, ChainHandoff.ToOrbit)]
    [InlineData(ChainSlot.OnShell, ChainHandoff.KeepOrbit)]
    public void EverySlimeEndsInOneState(ChainSlot slot, ChainHandoff want) => Assert.Equal(want, ChainLandingHandoff.Decide(slot));
}

public class FrameCostTests
{
    [Fact]
    public void CombinedFrameCostCountsNestedSearchOnlyOnce()
    {
        var c = new FrameCost();
        c.Add("search", 30, nested: true);
        c.Add("launch", 40);
        Assert.Empty(c.EndFrame(1f, 1));
        c.Add("launch", 40);
        c.Add("plan", 15);
        Assert.Contains("plan 15 ms", Assert.Single(c.EndFrame(2f, 2)));
    }

    [Fact]
    public void UnderTheLimitLogsNothing()
    {
        var c = new FrameCost();
        c.Add("a", 20); c.Add("a", 20);
        Assert.Empty(c.EndFrame(10f, 1));
    }

    [Fact]
    public void OverTheLimitNamesTheSystemAndLogsOncePerSecond()
    {
        var c = new FrameCost();
        c.Add("launch", 30); c.Add("launch", 40); c.Add("chain", 5);
        var lines = c.EndFrame(10f, 5);
        Assert.Single(lines);
        Assert.Equal("Frame cost (host): launch 70 ms, chain 5 ms (frame 5)", lines[0]);
        c.Add("launch", 90);
        Assert.Empty(c.EndFrame(10.5f, 6));
        c.Add("launch", 90);
        Assert.Single(c.EndFrame(11.1f, 7));
    }
}

public class PlanBudgetTests
{
    private const int CellCost = 26; // one strict cell: sample, floor, water, path, hop floor with its ring, body check

    private static int CellsPlaced(int slimes)
    {
        var b = new LaunchSearchBudget();
        Assert.True(b.Begin(1, slimes));
        int cells = 0;
        while (b.Charge(CellCost)) cells++;
        return cells;
    }

    [Fact]
    public void OneSlimeKeepsTheTwoHundredUnitCap() => Assert.True(CellsPlaced(1) <= 8);

    [Fact]
    public void TwentyFiveTooBigSlimesGetEnoughUnitsForACellEach()
    {
        Assert.True(CellsPlaced(25) >= 25 * 3); // room for a few tries per slime in open ground
        Assert.Equal(5000, LaunchSearchBudget.LimitFor(25));
    }

    [Fact]
    public void LimitIsCappedForAHardFrameTime()
    {
        Assert.Equal(LaunchSearchBudget.MaxPlan, LaunchSearchBudget.LimitFor(500));
        Assert.Equal(LaunchSearchBudget.PerSearch, LaunchSearchBudget.LimitFor(0));
    }

    [Fact]
    public void ABigPlanUsesUpTheFrameForOtherSearches()
    {
        var b = new LaunchSearchBudget();
        b.Begin(4, 25);
        while (b.Charge(26)) { }
        Assert.False(b.CanBegin(4));
        Assert.True(b.CanBegin(5));
    }
}

public class ProbeGridWaitTests
{
    [Theory]
    [InlineData(true, false, false, true)]   // building or not yet tried: wait
    [InlineData(true, true, false, false)]   // ready: search
    [InlineData(true, false, true, false)]   // every build failed: the capped scan runs, no endless wait
    [InlineData(false, false, false, false)] // nav mesh moon: never waits
    public void WaitsOnlyWhileAGridCanStillCome(bool active, bool ready, bool gaveUp, bool pending) =>
        Assert.Equal(pending, ProbeGridWait.Pending(active, ready, gaveUp));
}

public class FrameGateTests
{
    [Theory]
    [InlineData(true, true, true, true)]
    [InlineData(false, true, true, false)]
    [InlineData(true, false, true, false)]
    [InlineData(true, true, false, false)]
    public void ActiveOnlyInALiveSessionWithDebugOn(bool debug, bool net, bool round, bool expected)
        => Assert.Equal(expected, FrameGate.Active(debug, net, round));

    [Fact]
    public void RoleFollowsServer()
    {
        Assert.Equal("host", FrameGate.Role(true));
        Assert.Equal("client", FrameGate.Role(false));
    }

    [Fact]
    public void ResetWindowGivesNoLine()
    {
        var c = new FrameCost();
        c.Add("x", 1.0);
        c.EndFrame(0f, 1);
        c.ResetWindow();
        Assert.False(c.WindowDue(100f));
    }
}
