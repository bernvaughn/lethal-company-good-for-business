using System.Collections.Generic;
using GoodForBusiness.Logic;
using Xunit;

namespace GoodForBusiness.Tests
{
    /// <summary>The Aquatis case: three items in a turret's fire for a whole landing, three Porters.</summary>
    public class PorterStartAgreementTests
    {
        private sealed class Item { public bool InFire = true; }

        private sealed class Porter
        {
            public int Id;
            public int Streak;
            public float Until;
            public HashSet<int> Keys = new HashSet<int>();
            public List<Item> Run = new List<Item>();
            public float RunEnds;
        }

        [Fact]
        public void StartAndPickAgree_AndRunsStayFew()
        {
            var items = new List<Item> { new Item(), new Item(), new Item() };
            var claims = new ClaimBook<Item>();
            var slots = new Dictionary<Item, (int owner, float at)>();
            var porters = new List<Porter> { new Porter { Id = 1 }, new Porter { Id = 2 }, new Porter { Id = 3 } };
            int starts = 0;
            var riskStarts = new Dictionary<Item, List<float>>();
            foreach (var i in items) riskStarts[i] = new List<float>();

            TurretItemVerdict Verdict(Porter p, Item it, float now)
            {
                var f = new TurretItemFacts { Self = p.Id, Covered = it.InFire, LastRiskAt = -1f };
                if (slots.TryGetValue(it, out var s)) { f.RiskOwner = s.owner; f.RiskOwnerLive = s.owner != 0 && porters.Find(x => x.Id == s.owner).Run.Count > 0; f.LastRiskAt = s.at; }
                return TurretItemRules.Decide(f, now);
            }

            for (float now = 0f; now < 600f; now += 3f)
            {
                foreach (var p in porters)
                {
                    if (p.Run.Count > 0)
                    {
                        if (now < p.RunEnds) continue;
                        // End of a risk run: the item is picked up or lost; slots free, claims free.
                        foreach (var it in p.Run) { slots[it] = (0, slots[it].at); }
                        claims.ReleaseAll(p.Id);
                        p.Run.Clear();
                        continue;
                    }
                    claims.Sweep(o => porters.Find(x => x.Id == o).Run.Count > 0);
                    var pile = new List<Item>();
                    foreach (var it in items)
                    {
                        int h = claims.HolderOf(it);
                        if (h != 0 && h != p.Id) continue;
                        if (Verdict(p, it, now).Action == TurretItemAction.Wait) continue;
                        pile.Add(it);
                    }
                    if (pile.Count == 0) continue;
                    var keys = new List<int>();
                    foreach (var it in pile) keys.Add(items.IndexOf(it));
                    if (RunBackoff.Blocks(now, p.Until, keys, p.Keys)) continue;
                    // Start. The pick test uses the same verdict, so it accepts every item.
                    foreach (var it in pile)
                    {
                        Assert.NotEqual(TurretItemAction.Wait, Verdict(p, it, now).Action);
                        claims.Force(p.Id, it);
                        if (Verdict(p, it, now).Action == TurretItemAction.Risk) { slots[it] = (p.Id, now); riskStarts[it].Add(now); }
                    }
                    starts++;
                    p.Run.AddRange(pile);
                    p.RunEnds = now + 30f;
                    p.Keys = new HashSet<int>(keys);
                    p.Streak++;
                    p.Until = now + 30f + RunBackoff.Seconds(p.Streak);
                }
            }

            Assert.True(starts <= 10, "runs started: " + starts);
            foreach (var kv in riskStarts)
                for (int i = 1; i < kv.Value.Count; i++)
                    Assert.True(kv.Value[i] - kv.Value[i - 1] >= TurretItemRules.RiskCooldownSeconds);
        }
    }
}
