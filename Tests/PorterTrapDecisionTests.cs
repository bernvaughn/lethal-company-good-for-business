using GoodForBusiness.Logic;
using Xunit;

namespace GoodForBusiness.Tests
{
    public class PorterTrapDecisionTests
    {
        private static TrapDecisionInput Go() => new TrapDecisionInput
        {
            TooBig = true, Listed = true, Spawned = true, Active = true, Settled = true, NearMeters = 5f, Reach = 10f,
        };

        [Fact] public void ActiveTurretGoes() => Assert.Null(PorterTrapDecision.Decide(Go()));

        [Fact]
        public void HeldTurretGoes()
        {
            var i = Go(); i.Held = true; i.Active = false;
            Assert.Null(PorterTrapDecision.Decide(i));
        }

        [Fact]
        public void EmptyFireZoneStillGoes()
        {
            var i = Go(); i.Held = true; i.NearMeters = 6.3f; // only the slime is near: no pile, no deferred items
            Assert.Null(PorterTrapDecision.Decide(i));
        }

        [Fact]
        public void WaitsNearForASettlingTrap()
        {
            var i = Go(); i.Settled = false; i.IsTurret = true;
            Assert.True(PorterTrapDecision.WaitsNear(i));
            i.IsTurret = false;
            Assert.True(PorterTrapDecision.WaitsNear(i)); // a settling landmine too
            i.IsTurret = true; i.BusyCarrying = true;
            Assert.False(PorterTrapDecision.WaitsNear(i));
            i.BusyCarrying = false; i.Settled = true;
            Assert.False(PorterTrapDecision.WaitsNear(i));
        }

        [Fact]
        public void SpentMineIsNotHunted()
        {
            var i = Go(); i.IsTurret = false; i.Spent = true;
            Assert.Equal("already went off", PorterTrapDecision.Decide(i));
            Assert.False(PorterTrapDecision.WaitsNear(i));
        }

        [Fact]
        public void StillDeployingThenDeployed()
        {
            var i = Go(); i.Settled = false;
            Assert.Equal("still coming out of the dropship", PorterTrapDecision.Decide(i));
            i.Settled = true;
            Assert.Null(PorterTrapDecision.Decide(i));
        }

        [Fact]
        public void EscapeActiveDoesNotChangeTheDecision()
        {
            // The escape is not an input: the rule has no way to read it.
            var i = Go(); i.Held = true;
            Assert.Null(PorterTrapDecision.Decide(i));
        }

        [Fact]
        public void Blockers()
        {
            var i = Go(); i.TooBig = false; Assert.Equal("not too big", PorterTrapDecision.Decide(i));
            i = Go(); i.GivenUp = true; Assert.Equal("given up", PorterTrapDecision.Decide(i));
            i = Go(); i.ClaimedByOther = true; Assert.Equal("another Porter goes for it", PorterTrapDecision.Decide(i));
            i = Go(); i.BusyCarrying = true; Assert.Equal("busy carrying", PorterTrapDecision.Decide(i));
            i = Go(); i.NearMeters = 12f; Assert.Equal("too far (12.0 m)", PorterTrapDecision.Decide(i));
        }

        [Fact]
        public void BusyCarrierBlocksAndSecondFreePorterGoes()
        {
            var busy = Go(); busy.BusyCarrying = true;
            var free = Go();
            Assert.NotNull(PorterTrapDecision.Decide(busy));
            Assert.Null(PorterTrapDecision.Decide(free));
        }

        [Fact]
        public void LogNotesFirstChangeAndEndOnly()
        {
            var log = new TrapDecisionLog();
            Assert.Equal("does not go for the turret (6.3 m away): still coming out of the dropship.",
                log.Note(1, 2, "turret", "still coming out of the dropship", 6.3f, true));
            Assert.Null(log.Note(1, 2, "turret", "still coming out of the dropship", 6.3f, true));
            Assert.Equal("goes for the turret now (6.3 m away): 'still coming out of the dropship' ended.",
                log.Note(1, 2, "turret", null, 6.3f, true));
            Assert.Null(log.Note(1, 2, "turret", null, 6.3f, true));
            Assert.Contains("held", log.Note(1, 3, "turret", null, 2f, true)!);
        }
    
        [Fact]
        public void AnUnlistedTrapNearTheDeliveryWaitsNear_AndStillDoesNotGo()
        {
            var i = Go(); i.Listed = false;
            Assert.Equal("not listed yet", PorterTrapDecision.Decide(i));
            Assert.True(PorterTrapDecision.WaitsNear(i));
            i.NearMeters = 50f;
            Assert.False(PorterTrapDecision.WaitsNear(i));
        }
    }
}
