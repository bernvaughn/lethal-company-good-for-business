using System;
using System.Collections.Generic;

namespace GoodForBusiness.Logic
{
    /// <summary>What the host knows about one Casino Slime when it asks whether the slime charms a player.</summary>
    public readonly struct CharmInput
    {
        public readonly bool SettingOn;
        public readonly bool Grown;
        public readonly bool TooBig;
        public readonly bool Alive;
        public readonly bool Held;
        public readonly bool InsideCasino;
        public readonly bool AtWatchSpot;
        public readonly bool HasPlayer;
        public readonly bool PlayerInsideCasino;
        /// <summary>Flat distance from the watched player to the watched game, in metres.</summary>
        public readonly float PlayerMeters;

        public CharmInput(bool settingOn, bool grown, bool tooBig, bool alive, bool held, bool insideCasino, bool atWatchSpot,
            bool hasPlayer, bool playerInsideCasino, float playerMeters)
        {
            SettingOn = settingOn; Grown = grown; TooBig = tooBig; Alive = alive; Held = held; InsideCasino = insideCasino;
            AtWatchSpot = atWatchSpot; HasPlayer = hasPlayer; PlayerInsideCasino = playerInsideCasino; PlayerMeters = playerMeters;
        }
    }

    /// <summary>
    /// The Casino Slime lucky charm. Pure. A grown slime that holds its watch spot raises the luck of the player it watches.
    /// Luck is the casino's own 0 to 1 value; 1 is the most the Lucky Pipe can give, so it is the cap.
    /// </summary>
    public static class LuckyCharm
    {
        /// <summary>The most luck the pipe can give. The charm never raises luck past it, alone or with a pipe.</summary>
        public const float Cap = 1f;
        /// <summary>The watched player must stand this close to the watched game.</summary>
        public const float PlayerMeters = 6f;
        /// <summary>Luck gained per second while below the level. The pipe gives 0.02; the casino fades about 0.0025.</summary>
        public const float RatePerSecond = 0.0075f;
        public const float BaseShare = 0.12f;
        public const float StageShare = 0.04f;
        public const float MaxShare = 0.24f;

        /// <summary>
        /// False when the charm code has nothing to do this frame: no casino building on the moon and no charm or sparkle still running.
        /// Orbit and a moon without a casino then cost nothing: no loop, no dictionary.
        /// </summary>
        public static bool TickNeeded(bool casinoPresent, bool anyCharmActive) => casinoPresent || anyCharmActive;

        /// <summary>True when this slime charms the player it watches.</summary>
        public static bool Charms(in CharmInput i)
            => i.SettingOn && i.Grown && !i.TooBig && i.Alive && !i.Held && i.InsideCasino && i.AtWatchSpot
               && i.HasPlayer && i.PlayerInsideCasino && i.PlayerMeters <= PlayerMeters;

        /// <summary>The luck level one charming slime gives. A bigger grown stage gives a little more.</summary>
        public static float Share(int stage)
            => Math.Min(MaxShare, BaseShare + StageShare * Math.Max(0, stage));

        /// <summary>
        /// The level several slimes give together: sorted down, each next share is halved again. Times strength, clamped to 0..Cap.
        /// </summary>
        public static float Total(IEnumerable<float> shares, float strength)
        {
            var list = new List<float>();
            foreach (var s in shares) if (s > 0f) list.Add(s);
            list.Sort((a, b) => b.CompareTo(a));
            float sum = 0f, weight = 1f;
            foreach (var s in list) { sum += s * weight; weight *= 0.5f; }
            float total = sum * Math.Max(0f, strength);
            if (float.IsNaN(total)) return 0f;
            return Math.Max(0f, Math.Min(Cap, total));
        }

        /// <summary>One step of the raise. Luck below the level climbs toward it. Luck at or above the level is left alone.</summary>
        public static float Step(float luck, float level, float dt)
        {
            level = Math.Min(Cap, level);
            if (!(luck < level) || !(dt > 0f)) return luck;
            return Math.Min(level, luck + RatePerSecond * dt);
        }
    }
}
