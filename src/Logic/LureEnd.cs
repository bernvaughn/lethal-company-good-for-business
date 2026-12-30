namespace GoodForBusiness.Logic
{
    /// <summary>What the Distraction Slime knows about its led monster this tick. No game types.</summary>
    public struct LureFacts
    {
        /// <summary>The monster object still exists (not destroyed).</summary>
        public bool Exists;
        public bool Spawned;
        public bool Dead;
        /// <summary>The AI component is enabled. A slime eat turns it off at once.</summary>
        public bool AiEnabled;
        /// <summary>The object is active in the scene (not hidden in a burrow or cocoon).</summary>
        public bool Active;
        public bool Drawn;
        /// <summary>Null when the monster has no anger state.</summary>
        public bool? Angry;
    }

    public enum LureEndReason { None, Gone, Dead, Eaten, Dormant, NotDrawn, Calm, NoProgress }

    public static class LureEnd
    {
        public static LureEndReason Check(LureFacts f)
        {
            if (!f.Exists || !f.Spawned) return LureEndReason.Gone;
            if (f.Dead) return LureEndReason.Dead;
            if (!f.AiEnabled) return LureEndReason.Eaten;
            if (!f.Active) return LureEndReason.Dormant;
            if (!f.Drawn) return LureEndReason.NotDrawn;
            if (f.Angry == false) return LureEndReason.Calm;
            return LureEndReason.None;
        }

        public static string Text(this LureEndReason r)
        {
            switch (r)
            {
                case LureEndReason.Gone: return "the monster is gone (despawned)";
                case LureEndReason.Dead: return "the monster is dead";
                case LureEndReason.Eaten: return "the monster is disabled or eaten";
                case LureEndReason.Dormant: return "the monster is dormant (hidden)";
                case LureEndReason.NotDrawn: return "the monster is no longer a target";
                case LureEndReason.Calm: return "the monster is calm";
                case LureEndReason.NoProgress: return "no progress for 30 s";
                default: return "none";
            }
        }
    }

    /// <summary>Ends a lure that makes no progress. Progress: the monster is near, closes the gap, or touches the slime.</summary>
    public class LureProgress
    {
        public const float TimeoutSeconds = 30f;
        public const float NearMeters = DistractRoute.SafeMeters;
        public const float CloseMeters = 3f;

        private float _since;
        private float _best;
        private bool _fired;

        public void Begin(float now, float dist) { _since = now; _best = dist; _fired = false; }
        public void Reset() { _since = 0f; _best = 0f; _fired = false; }

        /// <summary>True once when the lure made no progress for TimeoutSeconds.</summary>
        public bool Feed(float now, float dist, bool contact)
        {
            if (dist <= NearMeters || contact) { _since = now; _best = dist; return false; }
            if (dist < _best - CloseMeters) { _since = now; _best = dist; return false; }
            if (_fired || now - _since < TimeoutSeconds) return false;
            _fired = true;
            return true;
        }
    }
}
