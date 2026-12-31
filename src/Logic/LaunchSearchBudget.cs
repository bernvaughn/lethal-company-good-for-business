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
        /// <summary>A sample can also check the ship origin. Floor hits each charge their water ray separately.</summary>
        public const int SampleCost = 2, RayCost = 1, BodyClearCost = 2, PathCost = 2;

        private int _frame = int.MinValue, _frameUsed, _used;

        public int Used => _used;
        public bool Exhausted { get; private set; }
        /// <summary>Most units one planning pass may take, however many slimes it plans (about 100 ms at 10 microseconds a query).</summary>
        public const int MaxPlan = 10000;
        private int _limit = PerSearch;
        public int Limit => _limit;
        public int Remaining => Math.Max(0, _limit - _used);

        /// <summary>The units a pass over <paramref name="slimes"/> slimes may take: one search's worth for each, up to <see cref="MaxPlan"/>.</summary>
        public static int LimitFor(int slimes) => Math.Min(MaxPlan, PerSearch * Math.Max(1, slimes));

        public bool CanBegin(int frame) => frame != _frame || PerFrame - _frameUsed >= PerSearch;

        /// <summary>
        /// Starts a search. A plan or retry pass for several slimes passes their number: it gets one search's worth for each, so every slime
        /// can be placed. A single-slime search keeps the 200-unit cap.
        /// </summary>
        public bool Begin(int frame, int slimes = 1)
        {
            if (!CanBegin(frame)) return false;
            if (frame != _frame) { _frame = frame; _frameUsed = 0; }
            _used = 0;
            _limit = LimitFor(slimes);
            Exhausted = false;
            return true;
        }

        /// <summary>Takes units for queries about to run. False when the search is out of budget: do not run them.</summary>
        public bool Charge(int units)
        {
            if (Exhausted) return false;
            if (_used + units > _limit) { Exhausted = true; return false; }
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
            if (st.tries >= _maxTries || now < st.next || (st.tries > 0 && frame <= st.frame + 1)) return false;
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

    /// <summary>Longest direct child of one timed call. Nested work stays in the child that owns it.</summary>
    public struct SlowCall
    {
        public string? Step { get; private set; }
        public double Longest { get; private set; }

        public void Note(string step, double ms)
        {
            if (ms <= Longest) return;
            Step = step;
            Longest = ms;
        }

        public string? Line(string system, double ms, string slime, string goal) =>
            ms <= 10 ? null : FormattableString.Invariant(
                $"Slow {system} {ms:0.00} ms, {slime}, step {Step ?? system} {(Step == null ? ms : Longest):0.00} ms, {goal}");
    }

    /// <summary>
    /// The mod's own cost per frame, by system. At the frame end it names the systems over the limit, at most once per second.
    /// </summary>
    public sealed class FrameCost
    {
        public const double LimitMs = 50.0, WindowSeconds = 5.0, SlowFrameMs = 4.0;
        private readonly Dictionary<string, double> _ms = new Dictionary<string, double>();
        private float _lastLog = float.NegativeInfinity;
        private double _total;

        private sealed class Stat { public double Sum, MaxFrame, Longest; public int Calls; }
        private readonly Dictionary<string, Stat> _stats = new Dictionary<string, Stat>();
        private int _frames, _slowFrames;
        private double _sumTotal, _maxTotal;
        private float _windowStart = float.NaN;

        public void Add(string system, double ms, bool nested = false)
        {
            if (!nested) _total += ms;
            _ms.TryGetValue(system, out var v);
            _ms[system] = v + ms;
            if (!_stats.TryGetValue(system, out var st)) _stats[system] = st = new Stat();
            st.Sum += ms;
            st.Calls++;
            if (ms > st.Longest) st.Longest = ms;
        }

        /// <summary>The lines to log for the frame that just ended, then resets. Empty when under the limit or inside the one-second gap.</summary>
        public List<string> EndFrame(float now, int frame)
        {
            var lines = new List<string>();
            if (_total > LimitMs && now - _lastLog >= 1f)
            {
                var culture = System.Globalization.CultureInfo.InvariantCulture;
                var systems = new List<string>();
                foreach (var kv in _ms)
                    systems.Add(kv.Key + " " + kv.Value.ToString("0", culture) + " ms");
                lines.Add("Frame cost: " + string.Join(", ", systems) + " (frame " + frame.ToString(culture) + ")");
                _lastLog = now;
            }
            if (float.IsNaN(_windowStart)) _windowStart = now;
            _frames++;
            _sumTotal += _total;
            if (_total > _maxTotal) _maxTotal = _total;
            if (_total > SlowFrameMs) _slowFrames++;
            foreach (var kv in _ms)
                if (_stats.TryGetValue(kv.Key, out var st) && kv.Value > st.MaxFrame) st.MaxFrame = kv.Value;
            _total = 0;
            _ms.Clear();
            return lines;
        }

        /// <summary>True when 5 s have passed since the window began.</summary>
        public bool WindowDue(float now) => !float.IsNaN(_windowStart) && now - _windowStart >= WindowSeconds && _frames > 0;

        /// <summary>One summary line for the window: mod total per frame, then each system. Starts the next window.</summary>
        public string WindowLine(float now, string extra = "")
        {
            var c = System.Globalization.CultureInfo.InvariantCulture;
            var parts = new List<string>();
            foreach (var kv in _stats)
            {
                var s = kv.Value;
                parts.Add(kv.Key + " avg " + (s.Sum / _frames).ToString("0.00", c) + " max " + s.MaxFrame.ToString("0.0", c) + " calls " + s.Calls.ToString(c) + " longest " + s.Longest.ToString("0.0", c));
            }
            string line = "Frame window (" + _frames.ToString(c) + " frames): mod total avg " + (_sumTotal / _frames).ToString("0.00", c) + " ms, max " + _maxTotal.ToString("0.0", c)
                + " ms, " + _slowFrames.ToString(c) + " frames over " + SlowFrameMs.ToString("0", c) + " ms"
                + (parts.Count > 0 ? "; " + string.Join("; ", parts) : "") + (extra.Length > 0 ? "; " + extra : "");
            _stats.Clear();
            _frames = 0; _slowFrames = 0; _sumTotal = 0; _maxTotal = 0;
            _windowStart = now;
            return line;
        }
    }
}

namespace GoodForBusiness.Logic
{
    /// <summary>When the launch search must wait for the ground probe grid.</summary>
    public static class ProbeGridWait
    {
        /// <summary>
        /// Wait only while a grid can still come: the probe is active, the grid is not ready, and the builds have not all failed.
        /// After the build gave up, the capped scan runs: a slime still gets its own spread point.
        /// </summary>
        public static bool Pending(bool probeActive, bool gridReady, bool buildGaveUp) => probeActive && !gridReady && !buildGaveUp;
    }
}
