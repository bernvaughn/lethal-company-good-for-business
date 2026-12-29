using System.Diagnostics;
using GoodForBusiness.Logic;
using UnityEngine;

namespace GoodForBusiness.Slimes
{
    /// <summary>Times the mod's own systems per frame. With debug logging on, a system over 50 ms is named in the log, once per second.</summary>
    internal static class FrameWatch
    {
        private static readonly FrameCost Cost = new FrameCost();
        private static int _frame = -1;

        private static bool On => GoodForBusinessPlugin.ModConfig.DebugLogging.Value;

        /// <summary>Starts a timer. Dispose it (a using) to add the time to the system.</summary>
        public static Scope Time(string system) => new Scope(system, On ? Stopwatch.GetTimestamp() : 0);

        public readonly struct Scope : System.IDisposable
        {
            private readonly string _system;
            private readonly long _start;
            public Scope(string system, long start) { _system = system; _start = start; }
            public void Dispose()
            {
                if (_start == 0) return;
                Flush();
                Cost.Add(_system, (Stopwatch.GetTimestamp() - _start) * 1000.0 / Stopwatch.Frequency);
            }
        }

        // The previous frame's totals are written when the first timer of the next frame closes.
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
