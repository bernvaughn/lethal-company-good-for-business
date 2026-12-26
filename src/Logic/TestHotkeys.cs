using GoodForBusiness.Core;

namespace GoodForBusiness.Logic
{
    /// <summary>Rules for the testing hotkeys. No Unity types.</summary>
    public static class TestHotkeys
    {
        public const string NoKindMessage = "Test hotkey: no slime kind is on.";

        public const string ClientRefusedMessage = "Only the host can use test hotkeys.";

        public static bool CanAct(bool enabled, bool typingChat, bool inTerminal, bool menuOpen)
            => enabled && !typingChat && !inTerminal && !menuOpen;

        /// <summary>Only a spawned, known-kind baby grows. Grown is the last stage today.</summary>
        public static bool ShouldGrow(bool spawned, SlimeType kind, bool grown)
            => SkipReason(spawned, kind, grown) == GrowSkip.None;

        public enum GrowSkip { None, NotSpawned, KindNone, AlreadyGrown }

        /// <summary>Why F10 leaves a slime alone. Checked in this order: not spawned, kind none, already grown.</summary>
        public static GrowSkip SkipReason(bool spawned, SlimeType kind, bool grown)
        {
            if (!spawned) return GrowSkip.NotSpawned;
            if (kind == SlimeType.None) return GrowSkip.KindNone;
            if (grown) return GrowSkip.AlreadyGrown;
            return GrowSkip.None;
        }

        public static string SkipText(GrowSkip reason)
        {
            switch (reason)
            {
                case GrowSkip.NotSpawned: return "not spawned";
                case GrowSkip.KindNone: return "kind none";
                case GrowSkip.AlreadyGrown: return "already grown";
                default: return "none";
            }
        }

        public static string FoundLog(int found, int grew)
            => $"Test hotkey: found {found} {(found == 1 ? "slime" : "slimes")}, grew {grew}.";

        /// <summary>The scrap value that brings fed up to cost. Never below 0. A cost below 1 counts as 1.</summary>
        public static int FeedToGrow(int fed, int cost)
        {
            if (cost < 1) cost = 1;
            if (fed < 0) fed = 0;
            return fed >= cost ? 0 : cost - fed;
        }

        public static string HatchMessage(int n)
            => $"Test hotkey: hatched {n} {(n == 1 ? "egg" : "eggs")}.";

        public static string SpawnMessage(SlimeType kind, float factor)
        {
            var name = Growth.KindName(kind);
            if (name.EndsWith(" Slime")) name = name.Substring(0, name.Length - " Slime".Length);
            var article = "AEIOU".IndexOf(name[0]) >= 0 ? "an" : "a";
            return $"Test hotkey: spawned {article} {name} baby slime (size factor {factor.ToString("0.00", System.Globalization.CultureInfo.InvariantCulture)}).";
        }

        public static string GrowMessage(int n)
            => $"Test hotkey: grew {n} {(n == 1 ? "slime" : "slimes")}.";
    }
}
