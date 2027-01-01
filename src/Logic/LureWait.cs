using System;
using System.Collections.Generic;
using System.Globalization;

namespace GoodForBusiness.Logic
{
    /// <summary>
    /// The wait after a lure ends with "no progress". One instance is shared by every Distraction Slime, so a monster
    /// one slime gave up on is off the list for all of them. Pure rules, no game types. now is any float clock value.
    /// </summary>
    public sealed class LureWaits
    {
        public const float FirstSeconds = 120f;
        private const int MaxExponent = 20;

        private sealed class Entry
        {
            public int Failures;
            public float At;
            public bool NearPlayer;
            public long Victim;
        }

        private readonly Dictionary<ulong, Entry> _e = new Dictionary<ulong, Entry>();
        private int _landing = int.MinValue;

        /// <summary>Wait after the given number of failures on one monster: 120 s, doubled for each further failure.</summary>
        public static float WaitSeconds(int failures)
            => failures <= 0 ? 0f : FirstSeconds * (float)Math.Pow(2.0, Math.Min(failures - 1, MaxExponent));

        private void Landing(int landing)
        {
            if (landing == _landing) return;
            _e.Clear();
            _landing = landing;
        }

        /// <summary>Record one failed lure. victim is the player id the monster chases, or -1.</summary>
        public void Note(ulong id, float now, int landing, bool nearPlayer, long victim)
        {
            Landing(landing);
            if (!_e.TryGetValue(id, out var en)) _e[id] = en = new Entry();
            en.Failures++;
            en.At = now;
            en.NearPlayer = nearPlayer;
            en.Victim = victim;
        }

        public int Failures(ulong id) => _e.TryGetValue(id, out var en) ? en.Failures : 0;

        /// <summary>
        /// Seconds of the wait left, 0 when the monster is free. The wait ends early when the monster comes within the
        /// danger distance of a player (after it was not), or chases a different player. The failure count stays.
        /// </summary>
        public float SecondsLeft(ulong id, float now, int landing, bool nearPlayer, long victim)
        {
            Landing(landing);
            if (!_e.TryGetValue(id, out var en)) return 0f;
            if (!nearPlayer) en.NearPlayer = false;
            else if (!en.NearPlayer) { en.At = float.NegativeInfinity; en.NearPlayer = true; return 0f; }
            if (victim != -1 && victim != en.Victim) { en.At = float.NegativeInfinity; return 0f; }
            return Math.Max(0f, en.At + WaitSeconds(en.Failures) - now);
        }

        public void Reset() { _e.Clear(); _landing = int.MinValue; }

        public static string GiveUpLine(string monster, int failures, float waitSeconds)
            => string.Format(CultureInfo.InvariantCulture, "Distraction Slime gives up on {0}: lure failed {1} time(s), it waits {2:0} s.", monster, failures, waitSeconds);

        public static string SkipLine(string monster, float secondsLeft, int failures)
            => string.Format(CultureInfo.InvariantCulture, "Distraction Slime skips {0}: lure failed {1} time(s), {2:0} s of the wait left.", monster, failures, secondsLeft);
    }
}
