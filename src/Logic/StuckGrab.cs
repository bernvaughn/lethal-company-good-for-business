namespace GoodForBusiness.Logic
{
    /// <summary>Watches for a grab state that never ended because the grabbed item is gone.</summary>
    public sealed class StuckGrab
    {
        public const float RecoverSeconds = 1f;
        private float _stuck;
        private bool _fired;

        /// <summary>Call once per frame with the modelled step. Returns true once when the state has lasted over RecoverSeconds.</summary>
        public bool Step(bool grabbingAnim, bool itemGone, float dt)
        {
            if (!grabbingAnim || !itemGone) { _stuck = 0f; _fired = false; return false; }
            if (_fired) return false;
            _stuck += dt;
            if (_stuck <= RecoverSeconds) return false;
            _fired = true;
            return true;
        }
    }

    /// <summary>Decides which Unity log entries count as mod faults.</summary>
    public static class UnityFaultFilter
    {
        public const string GameGrabFrame = "PlayerControllerB+<GrabObject>";

        public static bool Counts(string? stack)
        {
            if (stack == null) return false;
            return stack.Contains("GoodForBusiness.") || stack.Contains(GameGrabFrame);
        }
    }
}
