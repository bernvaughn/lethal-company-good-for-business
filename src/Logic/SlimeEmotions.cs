using System.Collections.Generic;

namespace GoodForBusiness.Logic
{
    /// <summary>The moods a baby slime face can show. Happy is 0, so it is the default network value.</summary>
    public enum SlimeEmotion
    {
        Happy = 0,
        Excited = 1,
        Sad = 2,
        Scared = 3,
        Hurt = 4,
        /// <summary>Closed eyes and a dull body. Only the Dead Slime item shows it.</summary>
        Dead = 5,
        /// <summary>Round wide eyes and a small flat mouth. A Casino Slime shows it while a game runs.</summary>
        Watching = 6,
        /// <summary>Closed, content eyes and a small smile. Render only: a napping slime shows it on every peer, the host never publishes it.</summary>
        Asleep = 7,
        /// <summary>Closed eyes and a round open mouth. Render only: a waking slime shows it for the yawn on every peer, the host never publishes it.</summary>
        Yawn = 8
    }

    /// <summary>Pure rules for slime emotions. No game types.</summary>
    public static class SlimeEmotions
    {
        public const float HurtSeconds = 3f;
        public const float ExciteRange = 3f;
        public const float ExciteRefreshSeconds = 0.5f;
        /// <summary>Seconds from the start of the fired cutscene to the alarm. From public decompiles; unproven.</summary>
        public const float FiredAlarmDelaySeconds = 5f;
        public const float FiredScaredRefreshSeconds = 0.5f;
        public const float BugNearRange = 5f;
        public const float BugScaredRefreshSeconds = 0.5f;

        /// <summary>True when a baby should look scared of hoarding bugs. A player's hand wins.</summary>
        public static bool BugScared(bool heldByPlayer, bool heldByBug, float? nearestBugDistance)
        {
            if (heldByPlayer) return false;
            if (heldByBug) return true;
            return nearestBugDistance.HasValue && nearestBugDistance.Value <= BugNearRange;
        }

        /// <summary>True when ship slimes should look scared: the alarm has started, or the fly-out runs.</summary>
        public static bool FiredScared(bool cutsceneRunning, bool sucking, float secondsSinceCutsceneStart)
        {
            return sucking || (cutsceneRunning && secondsSinceCutsceneStart >= FiredAlarmDelaySeconds);
        }

        /// <summary>Higher wins. Order: hurt, scared, sad, watching, excited, happy.</summary>
        public static int Priority(SlimeEmotion e)
        {
            switch (e)
            {
                case SlimeEmotion.Hurt: return 5;
                case SlimeEmotion.Scared: return 4;
                case SlimeEmotion.Sad: return 3;
                case SlimeEmotion.Watching: return 2;
                case SlimeEmotion.Excited: return 1;
                default: return 0;
            }
        }

        /// <summary>The emotion to show. A dance hides Sad and Excited, never Hurt or Scared.</summary>
        public static SlimeEmotion Shown(SlimeEmotion current, bool dancing)
        {
            if (dancing && (current == SlimeEmotion.Sad || current == SlimeEmotion.Excited || current == SlimeEmotion.Watching)) return SlimeEmotion.Happy;
            return current;
        }

        /// <summary>True when a held item makes a slime excited: scrap with value, not an egg or a body.</summary>
        public static bool ExcitedBy(bool isScrap, int scrapValue, bool isEgg, bool isBody)
        {
            return isScrap && scrapValue > 0 && !isEgg && !isBody;
        }
    }

    /// <summary>Host-side set of active emotions for one slime. Time is any increasing clock in seconds.</summary>
    public class SlimeEmotionState
    {
        // Expiry per emotion. PositiveInfinity means no time limit.
        private readonly Dictionary<SlimeEmotion, float> _active = new Dictionary<SlimeEmotion, float>();

        /// <summary>Show an emotion. With no seconds it stays until cleared. A repeat keeps the later expiry.</summary>
        public void Set(SlimeEmotion emotion, float now, float? seconds = null)
        {
            if (emotion == SlimeEmotion.Happy) return;
            float expiry = seconds.HasValue ? now + seconds.Value : float.PositiveInfinity;
            if (_active.TryGetValue(emotion, out var old) && old > now && old >= expiry) return;
            _active[emotion] = expiry;
        }

        public void Clear(SlimeEmotion emotion)
        {
            if (emotion == SlimeEmotion.Happy) return;
            _active.Remove(emotion);
        }

        /// <summary>The winning emotion now. Expired entries are dropped. Happy when nothing is active.</summary>
        public SlimeEmotion Current(float now)
        {
            var best = SlimeEmotion.Happy;
            List<SlimeEmotion>? expired = null;
            foreach (var kv in _active)
            {
                if (kv.Value <= now)
                {
                    (expired ??= new List<SlimeEmotion>()).Add(kv.Key);
                    continue;
                }
                if (SlimeEmotions.Priority(kv.Key) > SlimeEmotions.Priority(best)) best = kv.Key;
            }
            if (expired != null) foreach (var e in expired) _active.Remove(e);
            return best;
        }
    }
}
