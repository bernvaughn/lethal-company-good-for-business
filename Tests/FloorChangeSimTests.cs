using System;
using System.Collections.Generic;
using System.Linq;
using GoodForBusiness.Logic;
using Xunit;

namespace GoodForBusiness.Tests
{
    /// <summary>Ten minutes of 34 stage-0 slimes on a two-floor ship. The last resort must stay rare and obey its rules.</summary>
    public class FloorChangeSimTests
    {
        private const float Upper = 4.96f;

        private static List<LandingSpot> Floor(float y, bool open)
        {
            var list = new List<LandingSpot>();
            for (float x = -8f; x <= 0f; x += 0.5f)
                for (float z = -20f; z <= -10f; z += 0.5f)
                    list.Add(new LandingSpot { X = x, Y = y, Z = z, Width = 4f, InShip = true, Open = open && !(x < -6f && z < -17f) });
            return list;
        }

        private sealed class Sim
        {
            public FloorChangeReason Reason;
            public bool Upstairs;
            public LastResortGate Gate = new LastResortGate();
            public float NextTry;
            public float LastChange = float.NegativeInfinity;
            public int Jumps;
        }

        [Fact]
        public void TenMinutesOf34Slimes_MakeFewLastResortJumps_AndFollowTheRules()
        {
            float r = SlimeBody.WorldRadius(SizeStages.ParseScales(SizeStages.DefaultScales)[0], 1f);
            var rng = new Random(2026);
            var lower = Floor(0f, true);
            var upper = Floor(Upper, true);
            var sims = new List<Sim>();
            for (int i = 0; i < 34; i++)
                sims.Add(new Sim { Reason = i < 28 ? FloorChangeReason.Wander : i < 32 ? FloorChangeReason.Job : FloorChangeReason.Home, Upstairs = i % 3 == 0 });
            var occupied = sims.Select(_ => (x: -8f + (float)rng.NextDouble() * 8f, z: -20f + (float)rng.NextDouble() * 10f, r: r)).ToList();
            int total = 0;
            for (float now = 0f; now < 600f; now += 0.5f)
            {
                foreach (var s in sims)
                {
                    // An idle slime now and then wants another floor, but a goal on its own floor needs no jump.
                    if (s.Reason == FloorChangeReason.Wander && !FloorJump.WantsOtherFloor(rng.NextDouble() * 6.0)) continue;
                    if (now < s.NextTry) continue;
                    s.NextTry = now + 1f;
                    // The normal jump is refused 85% of the time, 60% of those by another slime.
                    if (rng.NextDouble() > 0.85) { s.Upstairs = !s.Upstairs; s.LastChange = now; s.Gate.NoteFloorChange(now); continue; }
                    s.Gate.Fail((3f, -15f), now, rng.NextDouble() < 0.6 ? JumpRefusal.Slime : JumpRefusal.Furniture);
                    if (!s.Gate.Due(now, s.Reason, false, FloorJump.LastResortDefaultSeconds)) continue;
                    var spots = s.Upstairs ? lower : upper;
                    int pick = FloorJump.LastResort(spots, (0f, s.Upstairs ? Upper : 0f, -15f), (-4f, -19f), r, occupied, new List<(float, float, float)>(), _ => true, rng);
                    if (pick < 0) continue;
                    Assert.NotEqual(FloorChangeReason.Wander, s.Reason);
                    Assert.True(now - s.LastChange >= FloorJump.LastResortCooldownSeconds);
                    Assert.True(spots[pick].Open);
                    total++;
                    s.Upstairs = !s.Upstairs;
                    s.LastChange = now;
                    s.Gate.NoteFloorChange(now);
                }
            }
            Assert.True(total < 5, $"{total} last-resort jumps");
        }
    }
}
