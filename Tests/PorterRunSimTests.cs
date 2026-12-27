using System;
using System.Collections.Generic;
using GoodForBusiness.Logic;
using Xunit;

namespace GoodForBusiness.Tests
{
    /// <summary>
    /// A pure walk of a 60 m Porter run (pile at 60 m, ship at 0) at 2 m/s in 0.2 s steps, with a roaming monster
    /// that crosses the route. It uses the same rules as the game code: stance, resume, detour, run clock, time-out.
    /// </summary>
    public class PorterRunSimTests
    {
        private sealed class Result { public bool Delivered, TimedOut; public int Flees, Resumes; public float Seconds, ActiveSeconds; public bool DroppedItem; }

        private static Result Run(Func<float, (float x, float z)> monsterAt, Func<float, float, bool> targeting, bool hitAtFlee)
        {
            var r = new Result();
            var slime = (x: 0f, z: 0f);
            float t = 0f;
            bool carrying = false, fleeing = false;
            float fleeStart = 0f, outSince = -1f;
            var clock = new RunClock();
            float limit = PorterRules.RunTimeoutSeconds(120f);
            var samples = new List<(float t, float d)>();
            for (int step = 0; step < 5000 && !r.Delivered; step++, t += 0.2f)
            {
                var m = monsterAt(t);
                bool targeted = targeting(t, DistM(m, slime));
                var stance = JobCourage.Stance(true, true, targeted, false);
                if (!fleeing && stance == ThreatStance.Flee)
                {
                    fleeing = true; fleeStart = t; outSince = -1f; r.Flees++;
                    if (hitAtFlee && carrying) { carrying = false; r.DroppedItem = true; }
                }
                clock.Tick(t, fleeing);
                if (fleeing)
                {
                    // Run directly away from the monster at the same speed.
                    float dx = slime.x - m.x, dz = slime.z - m.z;
                    float len = (float)Math.Sqrt(dx * dx + dz * dz); if (len < 0.01f) { dx = -1; len = 1; }
                    slime = (slime.x + dx / len * 0.4f, slime.z + dz / len * 0.4f);
                    if (targeted) outSince = -1f; else if (outSince < 0f) outSince = t;
                    if (JobCourage.Resume(targeted, outSince >= 0f ? t - outSince : 0f, t - fleeStart)) { fleeing = false; r.Resumes++; }
                    continue;
                }
                // The goal: the pile (60, 0), then the ship (0, 0). The route bends round the monster at keep-clear.
                bool toPile = !carrying;
                var goal = toPile ? (x: 60f, z: 0f) : (x: 0f, z: 0f);
                var route = new List<(float x, float z)> { slime, goal };
                var threat = new TravelThreat { Pos = m, Name = "Stegosaurus" };
                var v = MonsterDetour.Assess(route, new[] { threat }, 10f, 6f, _ => true, (a, b) => true, out var detour, out _, out _, brave: true);
                Assert.NotEqual(DetourVerdict.Flee, v);
                Assert.NotEqual(DetourVerdict.Hold, v);
                var next = v == DetourVerdict.GoAround && detour != null && detour.Count > 1 ? detour[1] : goal;
                float tx = next.x - slime.x, tz = next.z - slime.z;
                float tl = (float)Math.Sqrt(tx * tx + tz * tz);
                float stepLen = Math.Min(0.4f, tl);
                if (tl > 0.001f) slime = (slime.x + tx / tl * stepLen, slime.z + tz / tl * stepLen);
                if (toPile && DistM(slime, goal) < 1f) carrying = true;
                if (!toPile && DistM(slime, goal) < 1f) { r.Delivered = true; break; }
                samples.Add((t, DistM(slime, goal)));
                while (samples.Count > 1 && t - samples[0].t > 12f) samples.RemoveAt(0);
                float closer = samples[0].d - DistM(slime, goal);
                if (PorterRules.TimedOut(clock.Active, limit, closer)) { r.TimedOut = true; break; }
            }
            r.Seconds = t; r.ActiveSeconds = clock.Active;
            return r;
        }

        private static float DistM((float x, float z) a, (float x, float z) b)
            => (float)Math.Sqrt((a.x - b.x) * (a.x - b.x) + (a.z - b.z) * (a.z - b.z));

        // A monster that walks across the route at x = 30, from z = -40 up to z = +40 and back again.
        private static (float x, float z) Crosser(float t) => (30f, -40f + 4f * (t % 40f) - (t % 40f > 20f ? 8f * (t % 40f - 20f) : 0f));

        [Fact]
        public void MonsterThatNeverTargets_PorterDeliversWithoutFlee()
        {
            var r = Run(Crosser, (t, d) => false, false);
            Assert.True(r.Delivered);
            Assert.Equal(0, r.Flees);
            Assert.False(r.TimedOut);
        }

        [Fact]
        public void MonsterThatTargetsOnce_PorterFleesResumesAndDelivers()
        {
            // The monster targets the slime between 25 s and 29 s (4 s approach), then drops it.
            var r = Run(Crosser, (t, d) => t >= 25f && t < 29f, false);
            Assert.True(r.Delivered);
            Assert.Equal(1, r.Flees);
            Assert.Equal(1, r.Resumes);
            Assert.False(r.TimedOut);
            Assert.True(r.ActiveSeconds < r.Seconds); // flee time was not counted
        }

        [Fact]
        public void TargetedAndHit_PorterDropsItemAndStillDelivers()
        {
            var r = Run(Crosser, (t, d) => t >= 40f && t < 44f, true);
            Assert.True(r.Delivered || r.DroppedItem);
            Assert.True(r.DroppedItem);
            Assert.True(r.Delivered);
        }
    }
}
