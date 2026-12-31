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
        public void NoRunStartsForAnItemInFire_AndAForagerResumesWhenTheTurretIsOff()
        {
            var items = new List<Item> { new Item(), new Item(), new Item() };
            var claims = new ClaimBook<Item>();
            var porters = new List<Porter> { new Porter { Id = 1 }, new Porter { Id = 2 }, new Porter { Id = 3 } };
            int starts = 0, startsInFire = 0;

            TurretItemVerdict Verdict(Item it) => TurretItemRules.Decide(new TurretItemFacts { Covered = it.InFire });

            for (float now = 0f; now < 600f; now += 3f)
            {
                // The turret goes off at 300 s.
                if (now >= 300f) foreach (var it in items) it.InFire = false;
                foreach (var p in porters)
                {
                    if (p.Run.Count > 0)
                    {
                        if (now < p.RunEnds) continue;
                        claims.ReleaseAll(p.Id);
                        p.Run.Clear();
                        continue;
                    }
                    claims.Sweep(o => porters.Find(x => x.Id == o) is { } p2 && p2.Run.Count > 0);
                    var pile = new List<Item>();
                    foreach (var it in items)
                    {
                        int h = claims.HolderOf(it);
                        if (h != 0 && h != p.Id) continue;
                        if (Verdict(it).Action == TurretItemAction.Wait) continue;
                        pile.Add(it);
                    }
                    if (pile.Count == 0) continue;
                    var keys = new List<int>();
                    foreach (var it in pile) keys.Add(items.IndexOf(it));
                    if (RunBackoff.Blocks(now, p.Until, keys, p.Keys)) continue;
                    foreach (var it in pile)
                    {
                        // The pick test uses the same verdict, so it accepts every item of a started run.
                        Assert.NotEqual(TurretItemAction.Wait, Verdict(it).Action);
                        if (it.InFire) startsInFire++;
                        claims.Force(p.Id, it);
                    }
                    starts++;
                    p.Run.AddRange(pile);
                    p.RunEnds = now + 30f;
                    p.Keys = new HashSet<int>(keys);
                    p.Streak++;
                    p.Until = now + 30f + RunBackoff.Seconds(p.Streak);
                    Assert.True(now >= 300f, "a run started at " + now + " s while the turret was on");
                }
            }

            Assert.Equal(0, startsInFire);
            Assert.True(starts >= 1, "work resumed after the turret went off");
            Assert.True(starts <= 10, "runs started: " + starts);
        }
    }
}
