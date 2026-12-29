namespace GoodForBusiness
{
    /// <summary>One place for the mod's log lines. Adds the "[GoodForBusiness] " prefix once.</summary>
    internal static class ModLog
    {
        private const string Prefix = "[GoodForBusiness] ";

        /// <summary>True when [General] DebugLogging is on. Use it to skip costly text building.</summary>
        public static bool DebugOn => GoodForBusinessPlugin.ModConfig != null && GoodForBusinessPlugin.ModConfig.DebugLogging.Value;

        public static void Info(string text) => GoodForBusinessPlugin.Log?.LogInfo(Prefix + text);
        public static void Warn(string text) => GoodForBusinessPlugin.Log?.LogWarning(Prefix + text);
        public static void Error(string text) => GoodForBusinessPlugin.Log?.LogError(Prefix + text);

        /// <summary>Writes at Info level only when DebugLogging is on.</summary>
        public static void Debug(string text) { if (DebugOn) Info(text); }
    }
}
