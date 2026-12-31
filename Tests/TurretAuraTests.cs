using System.Collections.Generic;
using GoodForBusiness.Logic;
using Xunit;

namespace GoodForBusiness.Tests
{
    public class TurretAuraTests
    {
        private static AuraContact C(ulong turret, ulong slime = 1, float d = 5f, float range = 20f) => new AuraContact { Turret = turret, Slime = slime, Distance = d, Range = range };

        [Fact] public void TooBigOutside_UsesBigRange() => Assert.Equal(20f, TurretAura.RangeFor(true, true, false, 20f, 8f));
        [Fact] public void DoorSizeInside_UsesDoorRange() => Assert.Equal(8f, TurretAura.RangeFor(true, false, true, 20f, 8f));
        [Fact] public void DoorSizeOutside_NoAura() => Assert.Equal(0f, TurretAura.RangeFor(true, false, false, 20f, 8f));
        [Fact] public void TooBigInside_NoAura() => Assert.Equal(0f, TurretAura.RangeFor(true, true, true, 20f, 8f));
        [Fact] public void SettingOff_NoAura() => Assert.Equal(0f, TurretAura.RangeFor(false, true, false, 20f, 8f));

        [Fact]
        public void MarginOnlyExtendsAnExistingHold()
        {
            var book = new HoldBook();
            Assert.Empty(book.Update(0f, new[] { C(421, d: 21f) }, 3f));
            Assert.Single(book.Update(1f, new[] { C(421, d: 19.9f) }, 3f));
            Assert.Empty(book.Update(2f, new[] { C(421, d: 21f) }, 3f));
            Assert.Empty(book.Update(6f, new[] { C(421, d: 23f) }, 3f));
            Assert.Empty(book.Update(7f, new[] { C(421, d: 23.1f) }, 3f));
            Assert.Empty(book.Update(9.9f, new[] { C(421, d: 24f) }, 3f));
            Assert.Equal(HoldEventKind.Release, Assert.Single(book.Update(10f, new[] { C(421, d: 24f) }, 3f)).Kind);
        }

        [Fact]
        public void SeveralTurretsInRange_AllHeld()
        {
            var book = new HoldBook();
            var ev = book.Update(0f, new[] { C(10), C(11), C(12) }, 3f);
            Assert.Equal(3, ev.Count);
            Assert.All(ev, e => Assert.Equal(HoldEventKind.Hold, e.Kind));
            Assert.True(book.IsHeld(10) && book.IsHeld(11) && book.IsHeld(12));
        }

        [Fact]
        public void HoldingTwice_GivesOneEvent()
        {
            var book = new HoldBook();
            book.Update(0f, new[] { C(10) }, 3f);
            Assert.Empty(book.Update(0.25f, new[] { C(10) }, 3f));
        }

        [Fact]
        public void LastSlimeLeaves_ReleasedAfterDelay()
        {
            var book = new HoldBook();
            book.Update(0f, new[] { C(10) }, 3f);
            Assert.Empty(book.Update(1f, new AuraContact[0], 3f));
            Assert.True(book.IsHeld(10));
            Assert.Empty(book.Update(3.9f, new AuraContact[0], 3f));
            var ev = book.Update(4.1f, new AuraContact[0], 3f);
            Assert.Single(ev);
            Assert.Equal(HoldEventKind.Release, ev[0].Kind);
            Assert.False(book.IsHeld(10));
        }

        [Fact]
        public void ZeroDelay_ReleasesAtOnce()
        {
            var book = new HoldBook();
            book.Update(0f, new[] { C(10) }, 0f);
            Assert.Single(book.Update(0.25f, new AuraContact[0], 0f));
        }

        [Fact]
        public void ReentryBeforeDelay_CancelsRelease()
        {
            var book = new HoldBook();
            book.Update(0f, new[] { C(10) }, 3f);
            book.Update(1f, new AuraContact[0], 3f);
            Assert.Empty(book.Update(2f, new[] { C(10) }, 3f));
            Assert.Empty(book.Update(6f, new[] { C(10) }, 3f));
            Assert.True(book.IsHeld(10));
        }

        [Fact]
        public void TwoSlimes_HoldContinuesUntilBothLeave()
        {
            var book = new HoldBook();
            book.Update(0f, new[] { C(10, 1), C(10, 2) }, 3f);
            Assert.Empty(book.Update(1f, new[] { C(10, 2) }, 3f));
            Assert.Empty(book.Update(9f, new[] { C(10, 2) }, 3f));
            Assert.True(book.IsHeld(10));
        }

        [Fact]
        public void ReleaseAll_ClearsEverything()
        {
            var book = new HoldBook();
            book.Update(0f, new[] { C(10), C(11) }, 3f);
            Assert.Equal(2, book.ReleaseAll().Count);
            Assert.Equal(0, book.Count);
        }

        [Fact] public void Lines_AreStable() => Assert.Equal("Distraction Slime holds Turret #7: in reach at 6.2 m (range 20).", TurretAura.HoldLine(7, 6.2f, 20f));
    
        [Fact]
        public void PinnedTurret_IsNotReleasedWithNoHolder_AndReleasedTheDelayAfterThePinEnds()
        {
            var book = new HoldBook();
            Assert.Single(book.Update(0f, new[] { C(7, d: 5f) }, 3f));
            var pin = new List<ulong> { 7 };
            Assert.Equal(HoldEventKind.Pin, Assert.Single(book.Update(1f, new AuraContact[0], 3f, pin)).Kind);
            Assert.Empty(book.Update(2f, new AuraContact[0], 3f, pin));
            Assert.Empty(book.Update(30f, new AuraContact[0], 3f, pin));
            Assert.True(book.IsHeld(7));
            Assert.Empty(book.Update(31f, new AuraContact[0], 3f, new List<ulong>()));
            Assert.Empty(book.Update(33.9f, new AuraContact[0], 3f, new List<ulong>()));
            Assert.Equal(HoldEventKind.Release, Assert.Single(book.Update(34f, new AuraContact[0], 3f, new List<ulong>())).Kind);
        }

        [Fact]
        public void HoldPin_SlimeInSweepOrUnderHold()
        {
            var zone = TurretCone.JobZone((0f, 0f), (0f, 1f), 45f, false);
            Assert.True(HoldPin.Pinned(zone, 1f, new[] { (0f, 3.7f) }, false));
            Assert.False(HoldPin.Pinned(zone, 1f, new[] { (0f, -20f) }, false));
            Assert.True(HoldPin.Pinned(zone, 1f, new (float, float)[0], true));
        }
    }
}
