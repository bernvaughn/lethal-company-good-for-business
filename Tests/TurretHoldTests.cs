using GoodForBusiness.Logic;
using Xunit;

namespace GoodForBusiness.Tests
{
    public class TurretHoldTests
    {
        [Fact]
        public void HeldOnce_NotRelogged_ReleasedOnce_HeldAgainAfterRelease()
        {
            var h = new TurretHold();
            var (held, released) = h.Update(new[] { 7 });
            Assert.Equal(new[] { 7 }, held);
            Assert.Empty(released);
            (held, released) = h.Update(new[] { 7 });
            Assert.Empty(held);
            Assert.Empty(released);
            (held, released) = h.Update(new int[0]);
            Assert.Empty(held);
            Assert.Equal(new[] { 7 }, released);
            (held, released) = h.Update(new int[0]);
            Assert.Empty(held);
            Assert.Empty(released);
            (held, released) = h.Update(new[] { 7 });
            Assert.Equal(new[] { 7 }, held);
            Assert.Empty(released);
        }

        [Fact]
        public void TwoTurretsAreTrackedApart()
        {
            var h = new TurretHold();
            h.Update(new[] { 1, 2 });
            var (held, released) = h.Update(new[] { 2, 3 });
            Assert.Equal(new[] { 3 }, held);
            Assert.Equal(new[] { 1 }, released);
        }

        [Fact]
        public void LinesNameTheTurretAndTheDistance_InvariantCulture()
        {
            Assert.Equal("held by Turret #12 (26.6 m away): leaves targets in its fire.", TurretHold.HeldLine(12, 26.6f));
            Assert.Contains("Turret #12 (off, 26.6 m away)", TurretHold.ReleasedLine(12, "off", 26.6f));
        }
    }
}
