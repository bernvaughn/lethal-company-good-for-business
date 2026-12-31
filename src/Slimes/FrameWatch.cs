using System;
using System.Diagnostics;
using GoodForBusiness.Logic;
using Unity.Netcode;
using UnityEngine;

namespace GoodForBusiness.Slimes
{
    /// <summary>
    /// Times the mod's own systems per frame, on the host and on clients. With debug logging on, a system over 50 ms is named in the log,
    /// once per second, a 5 s window summary is written, and one summary line is written per landing. Every line names the role.
    /// </summary>
    internal static class FrameWatch
    {
        private static readonly FrameCost Cost = new FrameCost();
        private static int _frame = -1, _depth;

        // Scopes nest synchronously on Unity's main thread. Reuse the depth slots every frame.
        private static SlowCall[] _steps = new SlowCall[16];
        private static double[] _childMs = new double[16];

        /// <summary>A single call over this many ms is named in the log with its longest step.</summary>
        public const double LongCallMs = 50.0;
        /// <summary>A frame over this many real ms writes the Long frame line with the GC counts.</summary>
        public const float LongFrameSeconds = 0.15f;

        private static long _lastMem = -1;
        private static double _allocBytes;
        private static int _allocFrames;
        private static int _gc0, _gc1, _gc2;
        private static int _rootGc; // GC count when the outermost timer started: a long call with a change is a collection

        private static int _gateFrame = -1;
        private static bool _gate;

        // The gate is read once per frame, so Time() stays cheap.
        private static bool On
        {
            get
            {
                if (!ModLog.DebugOn) { Drop(); return false; }
                int f = UnityEngine.Time.frameCount;
                if (f == _gateFrame) return _gate;
                _gateFrame = f;
                var net = NetworkManager.Singleton;
                _gate = FrameGate.Active(true, net != null && net.IsListening, StartOfRound.Instance != null);
                if (!_gate) Drop();
                return _gate;
            }
        }

        // The session ended or never began: forget the open frame and window, so no stale line comes later.
        private static void Drop()
        {
            if (_frame < 0 && _depth == 0 && !Cost.LandingActive) return;
            _frame = -1;
            Cost.ResetWindow();
        }

        /// <summary>Starts a timer. Dispose it (a using) to add the time to the system.</summary>
        public static Scope Time(string system, BusinessGooAI? slime = null)
        {
            if (!On) return default;
            Flush();
            if (_depth == 0) _rootGc = GC.CollectionCount(0) + GC.CollectionCount(1) + GC.CollectionCount(2);
            if (_depth == _steps.Length) { System.Array.Resize(ref _steps, _depth * 2); System.Array.Resize(ref _childMs, _depth * 2); }
            _steps[_depth] = default;
            _childMs[_depth++] = 0.0;
            long now = Stopwatch.GetTimestamp();
            _mark = now;
            return new Scope(system, now, slime);
        }

        private static long _mark;

        /// <summary>
        /// Names the code that ran since the last mark (or since the timer started) as a step of the open timer. It costs one clock read and no
        /// dictionary work, so it goes in a path that runs for every slime every frame. The step shows in the slow-call and long-call lines.
        /// </summary>
        public static void Mark(string step)
        {
            if (_depth == 0 || !_gate) return;
            long now = Stopwatch.GetTimestamp();
            _steps[_depth - 1].Note(step, (now - _mark) * 1000.0 / Stopwatch.Frequency);
            _mark = now;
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
                long end = Stopwatch.GetTimestamp();
                _mark = end;
                double ms = (end - _start) * 1000.0 / Stopwatch.Frequency;
                Cost.Add(_system, ms, _depth > 0, _childMs[_depth]);
                if (_depth > 0) { _steps[_depth - 1].Note(_system, ms); _childMs[_depth - 1] += ms; }
                if (_slime != null && ms > 10) _slime.LogSlowCall(_system, ms, _steps[_depth]);
                if (_depth == 0 && ms > LongCallMs)
                {
                    var step = _steps[0];
                    ModLog.DebugRepeat("longcall|" + _system,
                        FormattableString.Invariant($"Long call ({"mod"}) {_system} {ms:0.0} ms, step {step.Step ?? _system} {(step.Step == null ? ms : step.Longest):0.0} ms{(_slime != null ? ", " + _slime.Kind + " #" + _slime.NetworkObjectId : "")}{GcNote()}."));
                }
            }
        }

        private static string GcNote()
        {
            int d = GC.CollectionCount(0) + GC.CollectionCount(1) + GC.CollectionCount(2) - _rootGc;
            return d > 0 ? $", a garbage collection ran during it ({d})" : ", no collection";
        }

        /// <summary>Called by the frame driver every frame, so a client with no other timer still writes its window.</summary>
        public static void Tick() { if (On) Flush(); }

        /// <summary>The frame driver calls it when the gate is off. Drops any open window.</summary>
        public static void Idle() { _gateFrame = -1; Drop(); }

        /// <summary>Starts or ends the count of one phase: the landed stretch ("Landing") or the stretch in orbit ("Orbit"). The driver calls it once per frame.</summary>
        public static void Landing(bool landed, int slimes, bool orbit = false)
        {
            if (!On) return;
            string phase = landed ? "Landing" : orbit ? "Orbit" : "";
            if (Cost.LandingActive && (phase.Length == 0 || phase != _phaseNow))
            {
                Flush(); // the last frame of the old phase
                var line = Cost.EndLanding(slimes);
                if (line != null) ModLog.Debug(line);
            }
            if (phase.Length > 0 && !Cost.LandingActive) { Cost.StartLanding(phase); _phaseNow = phase; }
        }

        private static string _phaseNow = "";

        // The previous frame's totals are written when the first timer of the next frame starts.
        private static void Flush()
        {
            int f = UnityEngine.Time.frameCount;
            if (f == _frame) return;
            if (_frame < 0) { _frame = f; return; }
            var net = NetworkManager.Singleton;
            Cost.Role = FrameGate.Role(net != null && net.IsServer);
            float now = UnityEngine.Time.realtimeSinceStartup;
            foreach (var line in Cost.EndFrame(now, _frame))
                ModLog.Debug(line);
            if (Cost.WindowDue(now))
                ModLog.Debug(Cost.WindowLine(now, BusinessGooAI.CrowdCounts() + ", search turns waiting " + BusinessGooAI.Turns.Waiting + ", " + TakeAllocText()));
            _frame = f;
        }

        /// <summary>Bytes the managed heap grew by this frame. A frame where the heap shrank (a collection ran) is skipped.</summary>
        internal static void SampleAlloc()
        {
            long mem = GC.GetTotalMemory(false);
            if (_lastMem >= 0 && mem >= _lastMem) { _allocBytes += mem - _lastMem; _allocFrames++; }
            _lastMem = mem;
        }

        /// <summary>The window line field: average heap growth per frame. Starts the next window.</summary>
        internal static string TakeAllocText()
        {
            string text = FormattableString.Invariant($"alloc {(_allocFrames > 0 ? _allocBytes / _allocFrames / 1024.0 : 0.0):0.0} KB/frame");
            _allocBytes = 0; _allocFrames = 0;
            return text;
        }

        /// <summary>Writes the Long frame line when the real frame time was long. A GC count change names a collection as the cause.</summary>
        internal static void CheckLongFrame(float unscaledDelta)
        {
            int g0 = GC.CollectionCount(0), g1 = GC.CollectionCount(1), g2 = GC.CollectionCount(2);
            int d0 = g0 - _gc0, d1 = g1 - _gc1, d2 = g2 - _gc2;
            _gc0 = g0; _gc1 = g1; _gc2 = g2;
            if (unscaledDelta < LongFrameSeconds) return;
            ModLog.DebugRepeat("longframe", FormattableString.Invariant(
                $"Long frame {unscaledDelta * 1000f:0} ms, mod {Cost.LastFrameMs:0.0} ms, GC gen0 +{d0} gen1 +{d1} gen2 +{d2}{(d0 + d1 + d2 > 0 ? " (a collection ran)" : "")}."));
        }
    }

    /// <summary>Runs on host and clients. Ends the frame for <see cref="FrameWatch"/> and marks the landing.</summary>
    internal sealed class FrameWatchDriver : MonoBehaviour
    {
        private void LateUpdate()
        {
            try
            {
                if (!ModLog.DebugOn) return;
                if (!FrameGate.Active(true, NetworkManager.Singleton != null && NetworkManager.Singleton.IsListening, StartOfRound.Instance != null))
                {
                    FrameWatch.Idle();
                    return;
                }
                var round = StartOfRound.Instance;
                bool landed = round != null && round.shipHasLanded && !round.inShipPhase && !round.shipIsLeaving;
                FrameWatch.Tick();
                FrameWatch.SampleAlloc();
                FrameWatch.CheckLongFrame(Time.unscaledDeltaTime);
                FrameWatch.Landing(landed, GooSpawner.Live.Count, round != null && round.inShipPhase && !round.shipIsLeaving);
            }
            catch (System.Exception faultEx)
            {
                ModFault.Report("FrameWatchDriver.LateUpdate", faultEx);
            }
        }
    }
}
