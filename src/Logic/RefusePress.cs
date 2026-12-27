namespace GoodForBusiness.Logic
{
    public enum RefuseIgnore { None, EatingOff, NotLocal, NotSpawned, NothingHeld, BabyInHand, Interactable, NotRefused, Cooldown, OtherPrompt }

    public enum SlimeForm { Baby, Grown, TooBig }

    /// <summary>Pure decision: does a press of interact on a slime show the head shake? No game types.</summary>
    public static class RefusePress
    {
        /// <summary>Returns None when the shake shows. The slime form never changes the answer.</summary>
        public static RefuseIgnore Decide(bool eatingOn, bool triggerInteractable, FeedVerdict verdict,
            bool babyInHand, bool otherPrompt, bool cooldown, bool itemHeld = true)
        {
            if (!eatingOn) return RefuseIgnore.EatingOff;
            if (!itemHeld) return RefuseIgnore.NothingHeld;
            if (otherPrompt) return RefuseIgnore.OtherPrompt;
            if (babyInHand) return RefuseIgnore.BabyInHand;
            if (triggerInteractable) return RefuseIgnore.Interactable;
            if (!EatShow.ShakeFor(verdict, babyInHand)) return RefuseIgnore.NotRefused;
            if (cooldown) return RefuseIgnore.Cooldown;
            return RefuseIgnore.None;
        }

        public static string ShownLine(string kind, SlimeForm form, string item, FeedVerdict verdict)
            => $"Refuse shown: {kind} {form} item '{item}' verdict {verdict}";

        public static string IgnoredLine(string kind, SlimeForm form, string item, RefuseIgnore reason)
            => $"Refuse press ignored: {reason} ({kind} {form} item '{item}')";
    }
}
