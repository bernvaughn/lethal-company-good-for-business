using GoodForBusiness.Logic;
using Xunit;

namespace GoodForBusiness.Tests
{
    public class TurretHoldTests
    {
        [Fact]
        public void OneReleaseForAnAuraHoldEvenIfOtherTargetsShareTheTurret()
        {
            const ulong id = 4294967300UL;
            var watch = new TurretHold();
            Assert.Single(watch.Update(new[] { id, id }).held);
            Assert.Equal(id, Assert.Single(watch.Update(System.Array.Empty<ulong>()).released));
            Assert.Empty(watch.Update(System.Array.Empty<ulong>()).released);
        }

        [Fact]
        public void HeldOnce_NotRelogged_ReleasedOnce_HeldAgainAfterRelease()
        {
            var h = new TurretHold();
            var (held, released) = h.Update(new ulong[] { 7 });
            Assert.Equal(new ulong[] { 7 }, held);
            Assert.Empty(released);
            (held, released) = h.Update(new ulong[] { 7 });
            Assert.Empty(held);
            Assert.Empty(released);
            (held, released) = h.Update(System.Array.Empty<ulong>());
            Assert.Empty(held);
            Assert.Equal(new ulong[] { 7 }, released);
            (held, released) = h.Update(System.Array.Empty<ulong>());
            Assert.Empty(held);
            Assert.Empty(released);
            (held, released) = h.Update(new ulong[] { 7 });
            Assert.Equal(new ulong[] { 7 }, held);
            Assert.Empty(released);
        }

        [Fact]
        public void TwoTurretsAreTrackedApart()
        {
            var h = new TurretHold();
            h.Update(new ulong[] { 1, 2 });
            var (held, released) = h.Update(new ulong[] { 2, 3 });
            Assert.Equal(new ulong[] { 3 }, held);
            Assert.Equal(new ulong[] { 1 }, released);
        }

        [Fact]
        public void LinesNameTheTurretAndTheDistance_InvariantCulture()
        {
            Assert.Equal("wait ends: a Distraction Slime holds Turret #4294967300 off.", TurretHold.HeldOffLine(4294967300UL));
            Assert.Equal("held by Turret #12 (26.6 m from slime): leaves targets in its fire.", TurretHold.HeldLine(12, 26.6f));
            Assert.Contains("Turret #12 (off, 26.6 m from slime)", TurretHold.ReleasedLine(12, "off", 26.6f));
        }
    }
}
