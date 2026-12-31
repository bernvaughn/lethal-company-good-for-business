using System.Diagnostics;
using GoodForBusiness.Logic;
using UnityEngine;

namespace GoodForBusiness.Slimes
{
    /// <summary>Times the mod's own systems per frame. With debug logging on, a system over 50 ms is named in the log, once per second, and a 5 s window summary is written.</summary>
    internal static class FrameWatch
    {
        private static readonly FrameCost Cost = new FrameCost();
        private static int _frame = -1, _depth;

        // Scopes nest synchronously on Unity's main thread. Reuse the depth slots every frame.
        private static SlowCall[] _steps = new SlowCall[16];

        private static bool On => ModLog.DebugOn;

        /// <summary>Starts a timer. Dispose it (a using) to add the time to the system.</summary>
        public static Scope Time(string system, BusinessGooAI? slime = null)
        {
            if (!On) return default;
            Flush();
            if (_depth == _steps.Length) System.Array.Resize(ref _steps, _depth * 2);
            _steps[_depth++] = default;
            return new Scope(system, Stopwatch.GetTimestamp(), slime);
        }

        public readonly struct Scope : System.IDisposable
        {
            private readonly string _system;
            private readonly long _start;
            private readonly BusinessGooAI? _slime;
            public Scope(string system, long start, BusinessGooAI? slime) { _system = system; _start = start; _slime = slime; }
            public void Dispose()
            {
                if (_start == 0) return;
                // A nested timer names part of its parent. Count the elapsed time only once.
                _depth--;
                double ms = (Stopwatch.GetTimestamp() - _start) * 1000.0 / Stopwatch.Frequency;
                Cost.Add(_system, ms, _depth > 0);
                if (_depth > 0) _steps[_depth - 1].Note(_system, ms);
                if (_slime != null && ms > 10) _slime.LogSlowCall(_system, ms, _steps[_depth]);
            }
        }

        // The previous frame's totals are written when the first timer of the next frame starts.
        private static void Flush()
        {
            int f = UnityEngine.Time.frameCount;
            if (f == _frame) return;
            if (_frame < 0) { _frame = f; return; }
            float now = UnityEngine.Time.realtimeSinceStartup;
            foreach (var line in Cost.EndFrame(now, _frame))
                ModLog.Debug(line);
            if (Cost.WindowDue(now))
                ModLog.Debug(Cost.WindowLine(now, BusinessGooAI.CrowdCounts() + ", search turns waiting " + BusinessGooAI.Turns.Waiting));
            _frame = f;
        }
    }
}
