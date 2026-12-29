using System.Collections;
using GoodForBusiness.Logic;
using Xunit;

namespace GoodForBusiness.Tests
{
    public class LandingPlanTimeTests
    {
        private const int Count = 13;
        private const float Descent = 18f;
        private const float Planning = 0.030f;

        private sealed class Moon
        {
            public double WorkMs;
            public readonly ProbeFixtureData Data = new() { Half = 110, Cell = 1f, Cells = new ProbeCell[221 * 221] };
            public ProbeGrid Ground = ProbeGrid.Empty;

            public IEnumerator Build()
            {
                for (int i = 0; i < Data.Cells.Length; i++)
                {
                    Data.Cells[i] = new ProbeCell { Hit = true, NormalY = 1f };
                    WorkMs += 0.016;
                    if ((i + 1) % 128 == 0) yield return null;
                }
                yield return null;
                Ground = ProbeGrid.FromCells(Data.Half, 1f, 0, 0, 0, 0, Data.Cells);
            }
        }

        private static float Plan(Moon moon, int pumpInterval, float meshAt)
        {
            var probe = new SliceRunner(moon.Build());
            for (int frame = 0; frame <= 60 * Descent; frame++)
            {
                float now = frame / 60f;
                if (frame % pumpInterval == 0) probe.Pump(() => moon.WorkMs, 4);
                Assert.Null(probe.Error);
                bool mesh = now >= meshAt;
                float budget = DescentLaunch.Budget(Descent, now);
                if (!LandingProbeWait.ShouldWait(mesh, !probe.Done, mesh || moon.Ground.Count > 0, budget, Count, false))
                    return now + Planning;
            }
            throw new TimeoutException();
        }

        [Fact]
        public void RampMeshReleasesPlanWithinTwoSecondsEvenWhileMoonIsBuilding()
        {
            var moon = new Moon();
            float plan = Plan(moon, 1, 1.5f);
            Assert.InRange(plan, 1.5f, 2f);
            Assert.Equal(0, moon.Ground.Count);
            CheckFlights(plan);
        }

        [Theory]
        [InlineData(1)]
        [InlineData(15)]
        public void WithoutMesh_WaitsForGridOrFlightReserve(int interval)
        {
            var moon = new Moon();
            float plan = Plan(moon, interval, float.PositiveInfinity);
            Assert.True(plan <= DescentLaunch.Budget(Descent, 0) - LandingProbeWait.Reserve(Count) + 1f / 60 + Planning);
            if (interval == 1)
            {
                Assert.True(moon.Ground.Count > 0);
                Assert.InRange(moon.WorkMs, 775, 782);
            }
            else
            {
                Assert.Equal(0, moon.Ground.Count);
                Assert.True(plan > 2f); // The old quarter-second cadence misses the deadline.
            }
            CheckFlights(plan);
        }

        private static void CheckFlights(float plan)
        {
            var flights = Enumerable.Repeat(LaunchPath.MaxSeconds, Count).ToArray();
            var delays = DescentLaunch.Schedule(flights, 1f, DescentLaunch.Budget(Descent, plan), out float gap);
            Assert.True(gap > 0f);
            Assert.True(Descent - plan - delays.Last() - flights.Last() >= 5f - 0.0001f);
        }

        [Fact]
        public async Task DebugColumnsRoundTripOnWorker()
        {
            var moon = new Moon();
            float plan = Plan(moon, 1, float.PositiveInfinity);
            var dir = Directory.CreateTempSubdirectory();
            try
            {
                var path = Path.Combine(dir.FullName, "probe.txt");
                var writer = new ProbeFixtureWriter();
                writer.DeferUntilPlan();
                var write = writer.Enqueue(moon.Data, new(), path);
                Assert.False(write.IsCompleted);
                Assert.False(File.Exists(path));
                CheckFlights(plan);
                writer.Release();
                Assert.True(await write.WaitAsync(TimeSpan.FromSeconds(10)) >= 0);
                Assert.Equal(moon.Data.Cells.Length, ProbeFixture.Parse(File.ReadAllText(path)).Cells.Length);
            }
            finally { dir.Delete(true); }
        }
    }
}
