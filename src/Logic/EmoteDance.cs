namespace GoodForBusiness.Logic
{
    /// <summary>What the host knows about one slime and the player it faces.</summary>
    public struct EmoteDanceInput
    {
        public bool Enabled;
        public bool WatchedPlayerEmoting;
        public float WatchedDistance;
        public SlimeEmotion Emotion;
        public bool OnTrip;
        public bool Held;
        public bool OnFloor;
        public bool RecallActive;
        public bool Ejecting;
        public bool Floating;
    }

    /// <summary>Pure rule: should a slime dance because the player it faces is emoting?</summary>
    public static class EmoteDance
    {
        /// <summary>A slime farther than this from the emoting player does not join in.</summary>
        public const float Range = 12f;
        public const float EaseSeconds = SlimeDance.Ease;

        public static bool ShouldDance(EmoteDanceInput i)
        {
            if (!i.Enabled || !i.WatchedPlayerEmoting) return false;
            if (float.IsNaN(i.WatchedDistance) || i.WatchedDistance > Range) return false;
            if (i.Emotion == SlimeEmotion.Hurt || i.Emotion == SlimeEmotion.Scared || i.Emotion == SlimeEmotion.Dead) return false;
            if (i.OnTrip || i.Held || !i.OnFloor || i.RecallActive || i.Ejecting || i.Floating) return false;
            return true;
        }
    }
}
