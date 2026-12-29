using System.Diagnostics;
using GoodForBusiness.Logic;
using UnityEngine;

namespace GoodForBusiness.Slimes
{
    /// <summary>Times the mod's own systems per frame. With debug logging on, a system over 50 ms is named in the log, once per second.</summary>
    internal static class FrameWatch
    {
        private static readonly FrameCost Cost = new FrameCost();
        private static int _frame = -1, _depth;

        private static bool On => GoodForBusinessPlugin.ModConfig.DebugLogging.Value;

        /// <summary>Starts a timer. Dispose it (a using) to add the time to the system.</summary>
        public static Scope Time(string system)
        {
            if (!On) return default;
            Flush();
            _depth++;
            return new Scope(system, Stopwatch.GetTimestamp());
        }

        public readonly struct Scope : System.IDisposable
        {
            private readonly string _system;
            private readonly long _start;
            public Scope(string system, long start) { _system = system; _start = start; }
            public void Dispose()
            {
                if (_start == 0) return;
                // A nested timer names part of its parent. Count the elapsed time only once.
                _depth--;
                Cost.Add(_system, (Stopwatch.GetTimestamp() - _start) * 1000.0 / Stopwatch.Frequency, _depth > 0);
            }
        }

        // The previous frame's totals are written when the first timer of the next frame starts.
        private static void Flush()
        {
            int f = UnityEngine.Time.frameCount;
            if (f == _frame) return;
            foreach (var line in Cost.EndFrame(UnityEngine.Time.realtimeSinceStartup, _frame))
                GoodForBusinessPlugin.Log.LogInfo("[GoodForBusiness] " + line);
            _frame = f;
        }
    }
}
