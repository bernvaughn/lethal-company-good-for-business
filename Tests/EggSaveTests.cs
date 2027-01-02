using GoodForBusiness.Logic;
using Xunit;

namespace GoodForBusiness.Tests;

public class EggSaveTests
{
    [Fact]
    public void PackRoundTripsKindAndDays()
    {
        for (int kind = 1; kind <= 15; kind++)
            for (int days = 0; days <= 99; days++)
            {
                EggSave.Unpack(EggSave.Pack(kind, days), out int k, out int d);
                Assert.Equal(kind, k);
                Assert.Equal(days, d);
            }
    }

    [Fact]
    public void OldSaveHasNoTimer()
    {
        for (int kind = 1; kind <= 15; kind++)
        {
            EggSave.Unpack(kind, out int k, out int d);
            Assert.Equal(kind, k);
            Assert.Equal(-1, d);
        }
    }

    [Fact]
    public void PackedRemovedKindIsStillRemoved()
    {
        EggSave.Unpack(EggSave.Pack(RemovedKinds.ProspectorId, 2), out int k, out int d);
        Assert.True(RemovedKinds.IsRemoved(k));
        Assert.Equal(RemovedKinds.ProspectorId, k);
        Assert.Equal(2, d);
    }
}
