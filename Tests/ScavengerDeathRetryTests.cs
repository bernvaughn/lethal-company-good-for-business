using GoodForBusiness.Logic;
using Xunit;
using static GoodForBusiness.Logic.ScavengerDeathRules;

namespace GoodForBusiness.Tests
{
    public class ScavengerDeathRetryTests
    {
        [Fact]
        public void RetriesEveryTwentySecondsForTwoMinutes()
        {
            Assert.Equal(20f, ScavengerDeathRetry.RetrySeconds);
            Assert.Equal(6, ScavengerDeathRetry.MaxRetries);
            Assert.False(ScavengerDeathRetry.Due(100f, 0, 119.9f));
            Assert.True(ScavengerDeathRetry.Due(100f, 0, 120f));
            Assert.False(ScavengerDeathRetry.Due(100f, 1, 120f));
            Assert.True(ScavengerDeathRetry.Due(100f, 5, 220f));
            Assert.False(ScavengerDeathRetry.Due(100f, 6, 1000f));
        }

        [Fact]
        public void RetrySucceedsWhenAScavengerBecomesFree()
        {
            var waiting = new DeathInputs { Inside = true, EntersFacility = true, EntranceCount = 2, ReachableEntrances = 2, BigWaiting = true };
            Assert.Equal(DeathTrip.None, Pick(waiting).trip);
            Assert.True(ScavengerDeathRetry.Due(10f, 0, 30f));
            var free = waiting;
            free.FreeGrown = true;
            Assert.Equal(DeathTrip.Enter, Pick(free).trip);
        }
    }
}
