using System;
using System.Collections.Generic;

namespace GoodForBusiness.Logic
{
    /// <summary>
    /// A cap on the physics and nav-mesh queries of the launch-spot search. One search may use <see cref="PerSearch"/> units, and all
    /// searches of one frame together <see cref="PerFrame"/>. A search that would begin with less than one search's worth left in the
    /// frame is deferred to the next frame; the deferral costs nothing. A search that runs out of units stops and uses its fallback.
    /// </summary>
    public sealed class LaunchSearchBudget
    {
        public const int PerSearch = 200;
        public const int PerFrame = 400;
        /// <summary>Unit costs. A hop-floor test casts a centre ray and a ring of eight.</summary>
        public const int SampleCost = 1, RayCost = 1, HopFloorCost = 9, BodyClearCost = 2, PathCost = 2;

        private int _frame = int.MinValue, _frameUsed, _used;

        public int Used => _used;
        public bool Exhausted { get; private set; }
        public int Remaining => Math.Max(0, PerSearch - _used);

        /// <summary>
        /// Starts a search in this frame. False means: not now (the frame has less than one search's budget left). With
        /// <paramref name="frameCap"/> false only the per-search cap applies (the door batch launches many slimes in one frame).
        /// </summary>
        public bool Begin(int frame, bool frameCap = true)
        {
            if (frame != _frame) { _frame = frame; _frameUsed = 0; }
            if (frameCap && PerFrame - _frameUsed < PerSearch) return false;
            _used = 0;
            Exhausted = false;
            return true;
        }

        /// <summary>Takes units for queries about to run. False when the search is out of budget: do not run them.</summary>
        public bool Charge(int units)
        {
            if (Exhausted) return false;
            if (_used + units > PerSearch) { Exhausted = true; return false; }
            _used += units;
            _frameUsed += units;
            return true;
        }
    }

    /// <summary>
    /// A retry on a timer with a cap per landing, never per frame. The wait is in real seconds and also needs a later frame, so a stall of
    /// several seconds per frame cannot turn the timer into a retry every frame. A give-up is reported once.
    /// </summary>
    public sealed class LaunchRetry
    {
        private readonly float _seconds;
        private readonly int _maxTries;
        private readonly Dictionary<ulong, (int tries, float next, int frame, bool logged)> _state = new Dictionary<ulong, (int, float, int, bool)>();

        public LaunchRetry(float seconds, int maxTries) { _seconds = seconds; _maxTries = maxTries; }

        public bool GaveUp(ulong key) => _state.TryGetValue(key, out var st) && st.tries >= _maxTries;

        /// <summary>True when a try may run now. A true answer counts the try and starts the wait.</summary>
        public bool TryNow(ulong key, float now, int frame)
        {
            _state.TryGetValue(key, out var st);
            if (st.tries >= _maxTries || now < st.next || frame <= st.frame) return false;
            st.tries++;
            st.next = now + _seconds;
            st.frame = frame;
            _state[key] = st;
            return true;
        }

        /// <summary>True once, after the last try was used: the caller logs the give-up.</summary>
        public bool ShouldLogGiveUp(ulong key)
        {
            if (!_state.TryGetValue(key, out var st) || st.tries < _maxTries || st.logged) return false;
            st.logged = true;
            _state[key] = st;
            return true;
        }

        public void Clear() => _state.Clear();
    }

    /// <summary>What a too-big slime that the ship chain still holds becomes when a descent begins.</summary>
    public enum ChainSlot { Waiting, InChain, Releasing, OnShell }

    public enum ChainHandoff { ToOrbit, KeepOrbit }

    public static class ChainLandingHandoff
    {
        /// <summary>Each slime ends in exactly one state: on a shell orbit. Only a slime already on its shell keeps it.</summary>
        public static ChainHandoff Decide(ChainSlot slot) => slot == ChainSlot.OnShell ? ChainHandoff.KeepOrbit : ChainHandoff.ToOrbit;
    }

    /// <summary>
    /// The mod's own cost per frame, by system. At the frame end it names the systems over the limit, at most once per second.
    /// </summary>
    public sealed class FrameCost
    {
        public const double LimitMs = 50.0;
        private readonly Dictionary<string, double> _ms = new Dictionary<string, double>();
        private float _lastLog = float.NegativeInfinity;

        public void Add(string system, double ms)
        {
            _ms.TryGetValue(system, out var v);
            _ms[system] = v + ms;
        }

        /// <summary>The lines to log for the frame that just ended, then resets. Empty when under the limit or inside the one-second gap.</summary>
        public List<string> EndFrame(float now, int frame)
        {
            var lines = new List<string>();
            if (now - _lastLog >= 1f)
            {
                foreach (var kv in _ms)
                    if (kv.Value > LimitMs)
                        lines.Add("Frame cost: " + kv.Key + " " + kv.Value.ToString("0", System.Globalization.CultureInfo.InvariantCulture) + " ms (frame " + frame.ToString(System.Globalization.CultureInfo.InvariantCulture) + ")");
                if (lines.Count > 0) _lastLog = now;
            }
            _ms.Clear();
            return lines;
        }
    }
}
