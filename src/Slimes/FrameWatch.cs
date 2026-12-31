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
            if (_depth == _steps.Length) { System.Array.Resize(ref _steps, _depth * 2); System.Array.Resize(ref _childMs, _depth * 2); }
            _steps[_depth] = default;
            _childMs[_depth++] = 0.0;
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
                Cost.Add(_system, ms, _depth > 0, _childMs[_depth]);
                if (_depth > 0) { _steps[_depth - 1].Note(_system, ms); _childMs[_depth - 1] += ms; }
                if (_slime != null && ms > 10) _slime.LogSlowCall(_system, ms, _steps[_depth]);
            }
        }

        /// <summary>Called by the frame driver every frame, so a client with no other timer still writes its window.</summary>
        public static void Tick() { if (On) Flush(); }

        /// <summary>The frame driver calls it when the gate is off. Drops any open window.</summary>
        public static void Idle() { _gateFrame = -1; Drop(); }

        /// <summary>Starts or ends the landing count. The driver calls it once per frame.</summary>
        public static void Landing(bool landed, int slimes)
        {
            if (!On) return;
            if (landed && !Cost.LandingActive) Cost.StartLanding();
            else if (!landed && Cost.LandingActive)
            {
                Flush(); // the last landed frame
                var line = Cost.EndLanding(slimes);
                if (line != null) ModLog.Debug(line);
            }
        }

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
                ModLog.Debug(Cost.WindowLine(now, BusinessGooAI.CrowdCounts() + ", search turns waiting " + BusinessGooAI.Turns.Waiting));
            _frame = f;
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
                FrameWatch.Landing(landed, GooSpawner.Live.Count);
            }
            catch (System.Exception faultEx)
            {
                ModFault.Report("FrameWatchDriver.LateUpdate", faultEx);
            }
        }
    }
}
