using GoodForBusiness.Core;
using GoodForBusiness.Logic;
using Xunit;

namespace GoodForBusiness.Tests;

public class EggTimerTests
{
    [Fact]
    public void RollStaysInRangeAndVaries()
    {
        var seen = new System.Collections.Generic.HashSet<int>();
        for (int r = 0; r < 30; r++)
        {
            int v = EggTimer.Roll(1, 3, r);
            Assert.InRange(v, 1, 3);
            seen.Add(v);
        }
        Assert.Equal(3, seen.Count);
        Assert.Equal(0, EggTimer.Roll(0, 0, 12345));
        Assert.InRange(EggTimer.Roll(1, 3, int.MinValue), 1, 3);
    }

    [Fact]
    public void TickCountsOnlyInTheShipRoom()
    {
        Assert.Equal(1, EggTimer.Tick(2, true));
        Assert.Equal(2, EggTimer.Tick(2, false));
        Assert.Equal(0, EggTimer.Tick(0, true));
    }

    [Fact]
    public void RolledOneIsDueAfterOneTakeOff()
    {
        Assert.False(EggTimer.IsDue(1));
        Assert.True(EggTimer.IsDue(EggTimer.Tick(1, true)));
        Assert.False(EggTimer.IsDue(EggTimer.Tick(1, false)));
        Assert.True(EggTimer.IsDue(EggTimer.Tick(EggTimer.Roll(0, 0, 7), true)));
    }

    [Fact]
    public void HeldEggCountsWithItsHolder()
    {
        Assert.True(SlimeShape.ShouldHatch(true, true, false, SlimeType.Equipment));
        Assert.False(SlimeShape.ShouldHatch(true, false, true, SlimeType.Equipment));
    }

    [Fact]
    public void PromptText()
    {
        Assert.Equal("", EggTimer.PromptLine(-1));
        Assert.Equal("hatches at take-off", EggTimer.PromptLine(0));
        Assert.Equal("hatches at take-off", EggTimer.PromptLine(1));
        Assert.Equal("hatches in 2 days", EggTimer.PromptLine(2));
        Assert.Equal("hatches in 3 days", EggTimer.PromptLine(3));
        Assert.Equal("Grab : [E]", EggTimer.GrabTip(-1));
        Assert.Equal("Grab : [E]\nSlime egg: hatches in 2 days", EggTimer.GrabTip(2));
        Assert.Equal("Value: $5\nHatches at take-off", EggTimer.ScanLine(5, 1));
        Assert.Equal("Value: $5", EggTimer.ScanLine(5, -1));
    }

    [Theory]
    [InlineData(3, 1, 1, 1)]
    [InlineData(-1, 3, 1, 3)]
    [InlineData(1, 100, 1, 3)]
    [InlineData(0, 0, 0, 0)]
    [InlineData(1, 3, 1, 3)]
    public void RangeHandlesBadValues(int min, int max, int wantMin, int wantMax)
    {
        var r = EggTimer.Range(min, max, out var warning);
        Assert.Equal((wantMin, wantMax), r);
        bool bad = !(min >= 0 && max >= 0 && max <= 99 && min <= max);
        Assert.Equal(bad, warning != null);
        if (warning != null) Assert.Contains("Hatch", warning);
    }

    [Fact]
    public void MinAboveMaxWarnsAboutMin()
    {
        EggTimer.Range(5, 2, out var warning);
        Assert.Contains("HatchMinDays", warning);
    }
}
