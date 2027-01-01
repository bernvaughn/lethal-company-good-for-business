using GoodForBusiness.Logic;
using Xunit;

namespace GoodForBusiness.Tests;

public class ScoutFirePickTests
{
    private static readonly int[] Three = { 1, 2, 3 };

    [Fact]
    public void NoFireExitReturnsZero()
    {
        Assert.Equal(0, ScoutFirePick.Pick(new int[0], new Dictionary<int, int>(), 0, 0.5f));
        Assert.Equal(0, ScoutFirePick.Pick(new[] { 0 }, new Dictionary<int, int>(), 0, 0.5f));
    }

    [Fact]
    public void MainEntranceIdIsNeverPicked()
    {
        for (float r = 0f; r < 1f; r += 0.1f) Assert.NotEqual(0, ScoutFirePick.Pick(new[] { 0, 1, 2 }, new Dictionary<int, int>(), 0, r));
    }

    [Fact]
    public void RollChoosesAmongEqualExits()
    {
        var seen = new HashSet<int>();
        for (float r = 0f; r < 1f; r += 0.05f) seen.Add(ScoutFirePick.Pick(Three, new Dictionary<int, int>(), 0, r));
        Assert.Equal(new[] { 1, 2, 3 }, seen.OrderBy(x => x));
    }

    [Fact]
    public void TwoScoutsPreferDifferentExits()
    {
        var claims = new Dictionary<int, int>();
        for (int scout = 0; scout < 3; scout++)
        {
            int id = ScoutFirePick.Pick(Three, claims, 0, 0.99f * scout / 3f);
            Assert.DoesNotContain(id, claims.Keys);
            claims[id] = 1;
        }
        Assert.Equal(3, claims.Count);
    }

    [Fact]
    public void FewestClaimsWinWhenAllAreTaken()
    {
        var claims = new Dictionary<int, int> { [1] = 2, [2] = 1, [3] = 2 };
        for (float r = 0f; r < 1f; r += 0.1f) Assert.Equal(2, ScoutFirePick.Pick(Three, claims, 0, r));
    }

    [Fact]
    public void ALapPrefersAnotherExitWhenThereAreTwoOrMore()
    {
        for (float r = 0f; r < 1f; r += 0.1f) Assert.NotEqual(2, ScoutFirePick.Pick(Three, new Dictionary<int, int>(), 2, r));
    }

    [Fact]
    public void ALapWithOneExitKeepsIt()
    {
        Assert.Equal(1, ScoutFirePick.Pick(new[] { 1 }, new Dictionary<int, int>(), 1, 0.3f));
    }

    [Fact]
    public void RollAtOrAboveOneStaysInRange()
    {
        Assert.Equal(3, ScoutFirePick.Pick(Three, new Dictionary<int, int>(), 0, 1f));
        Assert.Equal(1, ScoutFirePick.Pick(Three, new Dictionary<int, int>(), 0, -1f));
    }

    [Fact]
    public void RoutePickEntranceIsUnchanged()
    {
        Assert.Equal(1, ScoutRoute.PickEntrance(new[] { 0, 2, 1 }));
    }
}
