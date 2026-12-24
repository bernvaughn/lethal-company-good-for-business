using GoodForBusiness.Core;

namespace GoodForBusiness.Logic
{
    /// <summary>Rules for the testing hotkeys. No Unity types.</summary>
    public static class TestHotkeys
    {
        public const string ClientRefusedMessage = "Only the host can use test hotkeys.";

        public static bool CanAct(bool enabled, bool typingChat, bool inTerminal, bool menuOpen)
            => enabled && !typingChat && !inTerminal && !menuOpen;

        /// <summary>Only a spawned, known-kind baby grows. Grown is the last stage today.</summary>
        public static bool ShouldGrow(bool spawned, SlimeType kind, bool grown)
            => spawned && kind != SlimeType.None && !grown;

        /// <summary>The scrap value that brings fed up to cost. Never below 0. A cost below 1 counts as 1.</summary>
        public static int FeedToGrow(int fed, int cost)
        {
            if (cost < 1) cost = 1;
            if (fed < 0) fed = 0;
            return fed >= cost ? 0 : cost - fed;
        }

        public static string HatchMessage(int n)
            => $"Test hotkey: hatched {n} {(n == 1 ? "egg" : "eggs")}.";

        public static string GrowMessage(int n)
            => $"Test hotkey: grew {n} {(n == 1 ? "slime" : "slimes")}.";
    }
}
