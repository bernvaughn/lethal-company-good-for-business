namespace GoodForBusiness.Logic
{
    /// <summary>Why a player's hand cannot give up its item right now.</summary>
    public enum HandBusy { None, Grabbing, Throwing, Activating, Chat, Terminal, SpecialAnim, NotHeldYet, JustGrabbed }

    /// <summary>The player fields that decide whether the held item may be taken. Remote players show only defaults for the owner-local flags.</summary>
    public struct HandState
    {
        public bool GrabbingAnim;
        public bool GrabbingObject;
        public bool ThrowingObject;
        public bool ActivatingItem;
        public bool TypingChat;
        public bool InTerminal;
        public bool InSpecialInteract;
        public bool HeldReady;
        public float HeldSeconds;
    }

    /// <summary>
    /// A feed that lands while the game's GrabObject coroutine runs destroys the item under it. The coroutine throws and
    /// leaves the grab flags set, so the player loses the interact key. These rules refuse the feed in that window.
    /// </summary>
    public static class HandGuard
    {
        /// <summary>Code constant, not a setting. It is longer than the game's grab animation (0.4 s default) and the host round trip.</summary>
        public const float SettleSeconds = 0.6f;

        /// <summary>The first reason the local player's hand is busy, or None.</summary>
        public static HandBusy Check(in HandState s)
        {
            if (s.GrabbingAnim || s.GrabbingObject) return HandBusy.Grabbing;
            if (s.ThrowingObject) return HandBusy.Throwing;
            if (s.ActivatingItem) return HandBusy.Activating;
            if (s.TypingChat) return HandBusy.Chat;
            if (s.InTerminal) return HandBusy.Terminal;
            if (s.InSpecialInteract) return HandBusy.SpecialAnim;
            if (!s.HeldReady) return HandBusy.NotHeldYet;
            return HandBusy.None;
        }

        /// <summary>The host check: the same, plus an item held for less than the settle window.</summary>
        public static HandBusy HostCheck(in HandState s, float settleSeconds = SettleSeconds)
        {
            var b = Check(s);
            if (b != HandBusy.None) return b;
            return s.HeldSeconds < settleSeconds ? HandBusy.JustGrabbed : HandBusy.None;
        }
    }
}
