using GoodForBusiness.Logic;
using Xunit;

namespace GoodForBusiness.Tests
{
    public class HandGuardTests
    {
        private static HandState Ok() => new HandState { HeldReady = true, HeldSeconds = 5f };

        [Fact]
        public void AllClearAllows() => Assert.Equal(HandBusy.None, HandGuard.Check(Ok()));

        [Fact]
        public void EachFlagAloneRefuses()
        {
            var s = Ok(); s.GrabbingAnim = true; Assert.Equal(HandBusy.Grabbing, HandGuard.Check(s));
            s = Ok(); s.ThrowingObject = true; Assert.Equal(HandBusy.Throwing, HandGuard.Check(s));
            s = Ok(); s.ActivatingItem = true; Assert.Equal(HandBusy.Activating, HandGuard.Check(s));
            s = Ok(); s.TypingChat = true; Assert.Equal(HandBusy.Chat, HandGuard.Check(s));
            s = Ok(); s.InTerminal = true; Assert.Equal(HandBusy.Terminal, HandGuard.Check(s));
            s = Ok(); s.InSpecialInteract = true; Assert.Equal(HandBusy.SpecialAnim, HandGuard.Check(s));
            s = Ok(); s.HeldReady = false; Assert.Equal(HandBusy.NotHeldYet, HandGuard.Check(s));
        }

        [Fact]
        public void GrabBegunInTheSamePressRefusesTheFeed()
        {
            // Interact_performed runs BeginGrabObject, then the hovered trigger (the feed box). The flag is already set.
            var s = Ok(); s.GrabbingAnim = true; s.HeldSeconds = 0f;
            Assert.Equal(HandBusy.Grabbing, HandGuard.Check(s));
            Assert.Equal(HandBusy.Grabbing, HandGuard.HostCheck(s));
        }

        [Fact]
        public void HostWindowAtBelowAndAboveTheEdge()
        {
            var s = Ok();
            s.HeldSeconds = HandGuard.SettleSeconds - 0.01f;
            Assert.Equal(HandBusy.JustGrabbed, HandGuard.HostCheck(s));
            s.HeldSeconds = HandGuard.SettleSeconds;
            Assert.Equal(HandBusy.None, HandGuard.HostCheck(s));
            s.HeldSeconds = HandGuard.SettleSeconds + 1f;
            Assert.Equal(HandBusy.None, HandGuard.HostCheck(s));
        }

        [Fact]
        public void LocalCheckIgnoresTheHostWindow()
        {
            var s = Ok(); s.HeldSeconds = 0f;
            Assert.Equal(HandBusy.None, HandGuard.Check(s));
        }

        [Fact]
        public void HostWindowExceedsGameGrabAnimation() => Assert.True(HandGuard.SettleSeconds > 0.4f);
    }

    public class StuckGrabTests
    {
        [Fact]
        public void NoRecoverUnderOneSecond()
        {
            var g = new StuckGrab();
            for (int i = 0; i < 8; i++) Assert.False(g.Step(true, true, 0.1f));
        }

        [Fact]
        public void RecoversOnceAboveOneSecond()
        {
            var g = new StuckGrab();
            int fired = 0;
            for (int i = 0; i < 30; i++) if (g.Step(true, true, 0.1f)) fired++;
            Assert.Equal(1, fired);
        }

        [Fact]
        public void ItemStillThereNeverRecovers()
        {
            var g = new StuckGrab();
            for (int i = 0; i < 50; i++) Assert.False(g.Step(true, false, 0.1f));
        }

        [Fact]
        public void ResetsAfterTheStateClears()
        {
            var g = new StuckGrab();
            for (int i = 0; i < 9; i++) g.Step(true, true, 0.1f);
            g.Step(false, true, 0.1f);
            for (int i = 0; i < 9; i++) Assert.False(g.Step(true, true, 0.1f));
            bool fired = false;
            for (int i = 0; i < 5; i++) fired |= g.Step(true, true, 0.1f);
            Assert.True(fired);
        }
    }

    public class UnityFaultFilterTests
    {
        [Fact]
        public void CountsModFrame() => Assert.True(UnityFaultFilter.Counts("at GoodForBusiness.Slimes.Foo.Bar()"));

        [Fact]
        public void CountsGameGrabCoroutine() =>
            Assert.True(UnityFaultFilter.Counts("GameNetcodeStuff.PlayerControllerB+<GrabObject>d__427.DMD<>(...)"));

        [Fact]
        public void IgnoresOtherStacksAndNull()
        {
            Assert.False(UnityFaultFilter.Counts("at Other.Mod.Thing()"));
            Assert.False(UnityFaultFilter.Counts(null));
        }
    }
}
