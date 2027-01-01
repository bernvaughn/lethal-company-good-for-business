using GoodForBusiness.Core;
using GoodForBusiness.Logic;
using Xunit;

namespace GoodForBusiness.Tests;

public class ScoutKeyRulesTests
{
    private static KeyFacts Loose() => new KeyFacts { IsKey = true, Spawned = true, InFacility = true };

    [Fact]
    public void ALooseKeyInTheFacilityIsTaken() => Assert.Null(ScoutKeyRules.TakeWhy(Loose()));

    [Fact]
    public void AKeyAPlayerDroppedInTheFacilityIsTaken()
    {
        var f = Loose();
        Assert.Null(ScoutKeyRules.TakeWhy(f));
    }

    [Fact]
    public void AKeyInTheShipIsNeverTaken()
    {
        var f = Loose(); f.InShip = true;
        Assert.NotNull(ScoutKeyRules.TakeWhy(f));
    }

    [Fact]
    public void HeldOrParentedOrClaimedKeysAreNotTaken()
    {
        var a = Loose(); a.HeldByPlayer = true; Assert.NotNull(ScoutKeyRules.TakeWhy(a));
        var b = Loose(); b.HeldByEnemy = true; Assert.NotNull(ScoutKeyRules.TakeWhy(b));
        var c = Loose(); c.HasParent = true; Assert.NotNull(ScoutKeyRules.TakeWhy(c));
        var d = Loose(); d.ClaimedByOther = true; Assert.NotNull(ScoutKeyRules.TakeWhy(d));
        var e = Loose(); e.Spawned = false; Assert.NotNull(ScoutKeyRules.TakeWhy(e));
        var f = Loose(); f.InFacility = false; Assert.NotNull(ScoutKeyRules.TakeWhy(f));
        Assert.NotNull(ScoutKeyRules.TakeWhy(new KeyFacts()));
    }

    [Fact]
    public void AKeyACarrierHoldsIsLeftAloneByPorterForagerAndScavenger()
    {
        var facts = new PorterItemFacts { Name = "Key", HeldByEnemy = true, InFactory = true };
        Assert.NotNull(LooseItemCarrier.NotLooseWhy(facts));
        Assert.Equal(ItemCarrier.None, LooseItemCarrier.For(facts, out _));
    }

    [Fact]
    public void OnlyThreeKeysShowOnTheHatBand()
    {
        Assert.True(ScoutKeyRules.Shown(0));
        Assert.True(ScoutKeyRules.Shown(2));
        Assert.False(ScoutKeyRules.Shown(3));
        var seen = new HashSet<(float, float, float)>();
        for (int s = 0; s < 3; s++) seen.Add(ScoutKeyRules.HatSlot(s));
        Assert.Equal(3, seen.Count);
    }

    [Fact]
    public void TagLineCountsKeys()
    {
        Assert.Equal("", ScoutKeyRules.TagLine(0));
        Assert.Equal("Keys: 1", ScoutKeyRules.TagLine(1));
        Assert.Equal("Keys: 5", ScoutKeyRules.TagLine(5));
    }

    [Theory]
    [InlineData(1)]
    [InlineData(3)]
    [InlineData(6)]
    [InlineData(10)]
    public void DroppedKeysAreTidyAndNeverInsideEachOther(int count)
    {
        var spots = ScoutKeyRules.DropOffsets(count, 0.6f);
        Assert.Equal(count, spots.Count);
        for (int i = 0; i < spots.Count; i++)
            for (int j = i + 1; j < spots.Count; j++)
            {
                float dx = spots[i].x - spots[j].x, dz = spots[i].z - spots[j].z;
                Assert.True(dx * dx + dz * dz >= ScoutKeyRules.DropGapMeters * ScoutKeyRules.DropGapMeters);
            }
    }

    [Theory]
    // carried, tooBig, inFacility, aboard, drops
    [InlineData(2, false, false, true, true)]   // head-home, recall, take-off, end of trip: aboard again
    [InlineData(2, false, true, false, false)]  // still walking in the facility
    [InlineData(2, false, false, false, false)] // outside on the surface
    [InlineData(2, true, false, false, true)]   // grew too big
    [InlineData(0, false, false, true, false)]  // nothing to drop
    public void KeysDropWhenTheScoutIsHome(int carried, bool tooBig, bool inFacility, bool aboard, bool expected)
        => Assert.Equal(expected, ScoutKeyRules.DropNow(carried, tooBig, inFacility, aboard));

    [Fact]
    public void ACapturedScoutPutsItsLoadDown() => Assert.Equal(CaptureJobAction.PutLoadDown, CaptureRules.JobAction(SlimeType.Scout));
}
