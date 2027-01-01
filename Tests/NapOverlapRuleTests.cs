using System.Collections.Generic;
using System.IO;
using GoodForBusiness.Logic;
using Xunit;

namespace GoodForBusiness.Tests
{
    /// <summary>A slime never naps while it overlaps another. Pure model: steps are counted, no clock is read.</summary>
    public class NapOverlapRuleTests
    {
        private const float R = 1f;

        private sealed class Disc { public ulong Id; public float X, Z; public bool Napping; }

        private static bool Overlaps(List<Disc> all, Disc d)
        {
            foreach (var o in all) if (o != d && NapRules.Overlaps(o.X - d.X, o.Z - d.Z, R, R)) return true;
            return false;
        }

        /// <summary>One model step: yielders move away, a clear slime naps, an overlapped napper wakes.</summary>
        private static void Step(List<Disc> all, bool due, ref int wakes)
        {
            foreach (var d in all)
                if (d.Napping && Overlaps(all, d)) { d.Napping = false; wakes++; }
            foreach (var d in all)
            {
                if (d.Napping) continue;
                var near = new List<(float x, float z)>();
                bool yield = false;
                foreach (var o in all)
                {
                    if (o == d) continue;
                    float dx = o.X - d.X, dz = o.Z - d.Z;
                    if (!NapRules.Overlaps(dx, dz, R, R)) continue;
                    near.Add((o.X, o.Z));
                    if (Separation.ShouldYield(d.Id, o.Id, (float)System.Math.Sqrt(dx * dx + dz * dz), R, R)) yield = true;
                }
                if (yield)
                {
                    float head = Separation.AwayHeading((d.X, d.Z), near, d.Id);
                    // Like TryHopToward, then the free-point fallback: the first heading and reach whose landing spot is free.
                    bool moved = false;
                    for (int reach = 1; reach <= 8 && !moved; reach++)
                    foreach (float off in new[] { 0f, 0.785f, -0.785f, 1.571f, -1.571f })
                    {
                        float nx = d.X + (float)System.Math.Sin(head + off) * 2.5f * reach, nz = d.Z + (float)System.Math.Cos(head + off) * 2.5f * reach;
                        bool free = true;
                        foreach (var o in all) if (o != d && NapRules.Overlaps(o.X - nx, o.Z - nz, R, R)) { free = false; break; }
                        if (!free) continue;
                        d.X = nx; d.Z = nz;
                        moved = true;
                        break;
                    }
                }
                var input = new NapInput { GrownOrTooBig = true, Alive = true, PlanResting = true, OverlapsSlime = near.Count > 0 };
                if (due && NapRules.MayNap(input)) d.Napping = true;
            }
            // The host check: a napper that something moved onto wakes (WakeReason.Overlap) and moves on the next step.
            foreach (var d in all)
                if (d.Napping && Overlaps(all, d)) { d.Napping = false; wakes++; }
        }

        private static void AssertNoNapperOverlaps(List<Disc> all)
        {
            foreach (var d in all) if (d.Napping) Assert.False(Overlaps(all, d));
        }

        [Fact]
        public void PileOf24PartsBeforeAnySlimeNaps()
        {
            var all = new List<Disc>();
            for (ulong i = 1; i <= 24; i++) all.Add(new Disc { Id = i });
            int wakes = 0;
            for (int step = 0; step < 3000; step++)
            {
                Step(all, true, ref wakes);
                AssertNoNapperOverlaps(all);
            }
            foreach (var d in all) Assert.True(d.Napping, $"id {d.Id} at {d.X:0.0},{d.Z:0.0} wakes {wakes} ov {Overlaps(all, d)}");

            // A slime lands on a napper: it wakes with an overlap, the pair parts, both nap again.
            var drop = new Disc { Id = 99, X = all[0].X, Z = all[0].Z };
            all.Add(drop);
            Step(all, false, ref wakes);
            Assert.True(wakes >= 1);
            for (int step = 0; step < 100; step++)
            {
                Step(all, true, ref wakes);
                AssertNoNapperOverlaps(all);
            }
            foreach (var d in all) Assert.True(d.Napping);
        }

        [Fact]
        public void NapGateAndOverlapWakeAreInTheHostSource()
        {
            var dir = new DirectoryInfo(System.AppContext.BaseDirectory);
            while (dir != null && !File.Exists(Path.Combine(dir.FullName, "src", "Slimes", "BusinessGooAI.Nap.cs"))) dir = dir.Parent;
            var text = File.ReadAllText(Path.Combine(dir!.FullName, "src", "Slimes", "BusinessGooAI.Nap.cs"));
            Assert.Contains("input.OverlapsSlime =", text);
            Assert.Contains("input.InKeepClear =", text);
            Assert.Contains("WakeReason.Overlap", text);
            Assert.Contains("WakeReason.KeepClear", text);
        }
    }
}
