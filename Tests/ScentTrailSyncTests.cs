using GoodForBusiness.Logic;
using Xunit;

namespace GoodForBusiness.Tests
{
    public class ScentTrailSyncTests
    {
        [Fact]
        public void LateObserverRequestsTheCurrentTrailAndRetriesOnlyWhenDue()
        {
            Assert.True(ScentTrailSync.Request(4, 0, 0, 10, 0));
            float retry = 10 + ScentTrailSync.RetrySeconds;
            Assert.False(ScentTrailSync.Request(4, 0, 4, 11, retry));
            Assert.True(ScentTrailSync.Request(4, 0, 4, retry, retry));
            Assert.False(ScentTrailSync.Request(4, 4, 4, retry, retry));
            Assert.True(ScentTrailSync.Request(5, 4, 4, 11, retry));
        }

        [Fact]
        public void StopAndReplacementRejectDelayedReplies()
        {
            Assert.False(ScentTrailSync.Matches(0, 0));
            Assert.False(ScentTrailSync.Matches(0, 4));
            Assert.False(ScentTrailSync.Request(0, 4, 4, 100, 0));
            Assert.False(ScentTrailSync.Matches(5, 4));
            Assert.True(ScentTrailSync.Matches(5, 5));
        }

        [Theory]
        [InlineData(true, true, false, false, false, false, false, true)]
        [InlineData(false, true, false, false, false, false, false, false)]
        [InlineData(true, false, false, false, false, false, false, false)]
        [InlineData(true, true, true, false, false, false, false, false)]
        [InlineData(true, true, false, true, false, false, false, false)]
        [InlineData(true, true, false, false, true, false, false, false)]
        [InlineData(true, true, false, false, false, true, false, false)]
        [InlineData(true, true, false, false, false, false, true, false)]
        public void HostControlsGiantEffects(bool tooBig, bool landed, bool leaving, bool orbit,
            bool floating, bool dead, bool captured, bool expected)
            => Assert.Equal(expected, TooBigAbility.GiantOnMoon(tooBig, landed, leaving, orbit, floating, dead, captured));

        [Fact]
        public void CloudReportsItsOwnGateIndependentlyOfTheRoute()
        {
            Assert.Equal(ScoutCloudState.On, ScentTrailSync.Cloud(true, true, true, true));
            Assert.Equal(ScoutCloudState.OffMoon, ScentTrailSync.Cloud(true, false, true, true));
            Assert.Equal(ScoutCloudState.Disabled, ScentTrailSync.Cloud(true, true, false, true));
            Assert.Equal(ScoutCloudState.MissingHopper, ScentTrailSync.Cloud(true, true, true, false));
            Assert.Equal(ScoutCloudState.OtherKind, ScentTrailSync.Cloud(false, true, true, true));
            Assert.True(ScoutMoteCloud.Target(true, false) > 0f);
        }

        [Fact]
        public void LateClientUsesTheOriginalLaunchTimeAtEverySpawn()
        {
            const double launch = 500.25;
            const double joined = launch + 38;
            const double now = joined + 5;
            float host = ScentTrailSync.Elapsed(now, launch);
            float client = ScentTrailSync.Elapsed(joined + 5, launch);
            Assert.Equal(43f, client);
            Assert.Equal(0f, ScentTrailSync.Elapsed(launch - 0.1, launch));
            var distances = ScentTrail.SpawnDistances(154, 4);
            Assert.Equal(39, distances.Count);
            for (int i = 0; i < distances.Count; i++)
            {
                float phase = ScentTrail.Phase(i, 40);
                Assert.Equal(ScentTrail.Mote(distances[i], phase, host, 40, ScentTrail.MoteSpeed, 154),
                    ScentTrail.Mote(distances[i], phase, client, 40, ScentTrail.MoteSpeed, 154));
            }
        }

        [Fact]
        public void DebugLinesIdentifyTheTrailAndItsLifecycle()
        {
            Assert.Equal("Scent trail 3 received, 25 corners, route 154 m.", ScentTrailSync.Received(3, 25, 154));
            Assert.Equal("Scent trail 3 first drawn, 39 motes, shader HDRP/Lit.", ScentTrailSync.Drawn(3, 39, "HDRP/Lit"));
            Assert.Equal("Scent trail 3 cleared (host stopped).", ScentTrailSync.Cleared(3, "host stopped"));
        }
    }
}
