using GoodForBusiness.Logic;
using Xunit;

namespace GoodForBusiness.Tests
{
    public class DoorLookupTests
    {
        [Fact] public void InOrbit_NeverLooksUp() { var d = new DoorLookup(); Assert.False(d.ShouldLookup(false, 0f)); Assert.False(d.ShouldLookup(false, 100f)); }
        [Fact] public void Landed_LooksUpOnce()
        {
            var d = new DoorLookup();
            Assert.True(d.ShouldLookup(true, 1f));
            d.Report(true, 1f);
            Assert.False(d.ShouldLookup(true, 2f));
            Assert.True(d.HasResult);
        }
        [Fact] public void Miss_WaitsBeforeRetry()
        {
            var d = new DoorLookup();
            Assert.True(d.ShouldLookup(true, 1f));
            d.Report(false, 1f);
            Assert.False(d.ShouldLookup(true, 2f));
            Assert.False(d.ShouldLookup(true, 1f + DoorLookup.RetrySeconds - 0.1f));
            Assert.True(d.ShouldLookup(true, 1f + DoorLookup.RetrySeconds));
        }
        [Fact] public void MainDoorWithoutEntranceList_CountsAsMissAndRetries()
        {
            var d = new DoorLookup();
            Assert.True(d.ShouldLookup(true, 1f));
            d.Report(false, 1f); // the host reports a miss when the entrance list is empty
            Assert.False(d.HasResult);
            Assert.True(d.ShouldLookup(true, 1f + DoorLookup.RetrySeconds));
        }
        [Fact] public void NewLanding_LooksUpAgain()
        {
            var d = new DoorLookup();
            d.ShouldLookup(true, 1f); d.Report(true, 1f);
            d.ShouldLookup(false, 50f);
            Assert.True(d.ShouldLookup(true, 60f));
        }
    }
}
