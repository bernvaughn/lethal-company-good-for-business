using GoodForBusiness.Logic;
using Xunit;

namespace GoodForBusiness.Tests;

public class GrowRetryTests
{
    [Fact]
    public void FirstTryIsAllowed() => Assert.True(new GrowRetry().CanTry(0f));

    [Fact]
    public void BlockedForTenSecondsAfterFailure()
    {
        var r = new GrowRetry();
        r.RecordFailure(100f);
        Assert.False(r.CanTry(100f));
        Assert.False(r.CanTry(109.9f));
        Assert.True(r.CanTry(110f));
    }

    [Fact]
    public void GivesUpAfterThirdFailureAndStaysGivenUp()
    {
        var r = new GrowRetry();
        r.RecordFailure(0f);
        r.RecordFailure(10f);
        Assert.False(r.GaveUp);
        r.RecordFailure(20f);
        Assert.True(r.GaveUp);
        Assert.False(r.CanTry(1000f));
        Assert.False(r.CanTry(100000f));
    }
}
