using System.Diagnostics;
using System.Runtime.CompilerServices;
using GoodForBusiness.Logic;

namespace GoodForBusiness
{
    /// <summary>One place for the mod's log lines. Adds the "[GoodForBusiness] " prefix once.</summary>
    internal static class ModLog
    {
        private const string Prefix = "[GoodForBusiness] ";
        private static readonly Stopwatch Clock = Stopwatch.StartNew();
        private static readonly LogRate Rate = new LogRate();

        /// <summary>True when [General] DebugLogging is on. Use it to skip costly text building.</summary>
        public static bool DebugOn => GoodForBusinessPlugin.ModConfig != null && GoodForBusinessPlugin.ModConfig.DebugLogging.Value;

        public static void Info(string text) => Write(LogLevelKind.Info, text);
        public static void Warn(string text) => Write(LogLevelKind.Warn, text);
        public static void Error(string text) => Write(LogLevelKind.Error, text);
        public static void Debug(string text) => Write(LogLevelKind.Debug, text);

        public static void WarnOnce(string key, string text)
        {
            if (Logic.WarnOnce.First(key)) Warn(text);
        }

        // Retry paths can run every frame. Use a monotonic clock even when the game is paused.
        public static void WarnEvery(string text, [CallerFilePath] string file = "", [CallerLineNumber] int line = 0)
            => Write(LogLevelKind.Warn, text, file + ":" + line, 10);

        public static void DebugEvery(string text, [CallerFilePath] string file = "", [CallerLineNumber] int line = 0)
            => Write(LogLevelKind.Debug, text, file + ":" + line, 1);

        /// <summary>A debug line that repeats. One line per key per window, with the count of the lines held back. Keep the changing numbers out of the key.</summary>
        public static void DebugRepeat(string key, string text, double seconds = 10)
            => Write(LogLevelKind.Debug, text, "repeat|" + key, seconds);

        /// <summary>
        /// Writes the BepInEx disk log to the file now. BepInEx only flushes it on a 2 s timer, so the last lines
        /// before a hard crash can be lost. Never throws.
        /// </summary>
        public static void Flush()
        {
            try
            {
                foreach (var listener in BepInEx.Logging.Logger.Listeners)
                    if (listener is BepInEx.Logging.DiskLogListener disk) disk.LogWriter?.Flush();
            }
            catch { /* flushing is best effort */ }
        }

        private static void Write(LogLevelKind level, string text, string? key = null, double seconds = 0)
        {
            var log = GoodForBusinessPlugin.Log;
            if (log == null || !LogGate.Writes(level, DebugOn)) return;
            if (key != null)
            {
                lock (Rate)
                {
                    if (!Rate.Allow(key, Clock.Elapsed.TotalSeconds, seconds, out var suffix)) return;
                    text += suffix;
                }
            }

            switch (level)
            {
                case LogLevelKind.Error: log.LogError(Prefix + text); break;
                case LogLevelKind.Warn: log.LogWarning(Prefix + text); break;
                // Play-test detail must be visible with BepInEx's normal Info filter.
                default: log.LogInfo(Prefix + text); break;
            }
        }
    }
}
