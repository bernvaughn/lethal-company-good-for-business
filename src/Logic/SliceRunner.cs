using System;
using System.Collections;

namespace GoodForBusiness.Logic
{
    /// <summary>
    /// Runs a long job a little each frame. The job is an iterator: every <c>yield</c> is a safe place to stop.
    /// The caller pumps it once per frame with a time budget. A step that has started always finishes, so a slice
    /// can pass the budget by one step.
    /// </summary>
    public sealed class SliceRunner
    {
        private readonly IEnumerator _job;

        /// <summary>A job yields this when it waits for something else: the pump ends for this frame at once.</summary>
        public static readonly object Pause = new object();

        /// <summary>The marker <see cref="Wait"/> returns.</summary>
        public sealed class Waiting
        {
            public readonly string Label;
            public Waiting(string label) { Label = label; }
        }

        /// <summary>A named <see cref="Pause"/>: the pump ends for this frame, and the log names the step.</summary>
        public static object Wait(string label) => new Waiting(label);

        public SliceRunner(IEnumerator job) { _job = job; }

        public bool Done { get; private set; }
        public Exception? Error { get; private set; }
        /// <summary>Total ms spent inside the job.</summary>
        public double TotalMs { get; private set; }
        /// <summary>How many pumps ran at least one step.</summary>
        public int Frames { get; private set; }
        public double LongestMs { get; private set; }
        /// <summary>The longest single step (the work between two yields), in ms, and its label. A job can name a step by yielding a string; otherwise it is "step N".</summary>
        public double LongestStepMs { get; private set; }
        public string LongestStep { get; private set; } = "";
        /// <summary>The longest step of the last pump only, and its label. Reset at the start of every pump.</summary>
        public double LastPumpStepMs { get; private set; }
        public string LastPumpStep { get; private set; } = "";
        private int _steps;

        /// <summary>Runs steps until the budget is spent or the job ends. Returns true when the job is done. An exception ends the job and lands in <see cref="Error"/>.</summary>
        public bool Pump(Func<double> nowMs, double budgetMs)
        {
            if (Done) return true;
            if (budgetMs <= 0.0) return false;
            double start = nowMs();
            LastPumpStepMs = 0.0;
            LastPumpStep = "";
            try
            {
                while (true)
                {
                    double t0 = nowMs();
                    bool more = _job.MoveNext();
                    double stepMs = nowMs() - t0;
                    _steps++;
                    string label = more ? (_job.Current as string ?? (_job.Current as Waiting)?.Label ?? ("step " + _steps)) : "final step (after the last yield)";
                    if (stepMs > LongestStepMs) { LongestStepMs = stepMs; LongestStep = label; }
                    if (stepMs > LastPumpStepMs) { LastPumpStepMs = stepMs; LastPumpStep = label; }
                    if (!more) { Done = true; break; }
                    if (ReferenceEquals(_job.Current, Pause) || _job.Current is Waiting || nowMs() - start >= budgetMs) break;
                }
            }
            catch (Exception e) { Error = e; Done = true; }
            double spent = nowMs() - start;
            TotalMs += spent;
            Frames++;
            if (spent > LongestMs) LongestMs = spent;
            return Done;
        }

        /// <summary>The log fields: work, frames and the longest slice.</summary>
        public string Summary() => FormattableString.Invariant($"work {TotalMs:0} ms over {Frames} frame(s), longest slice {LongestMs:0.0} ms, longest step {LongestStepMs:0.0} ms ({LongestStep})");
    }

    /// <summary>
    /// One time budget per frame, shared by every job that runs in that frame. A claimant (a named user of the budget) asks
    /// <see cref="Grant"/> for its share and reports what it used with <see cref="Spend"/>. The grants of one frame never pass the total.
    /// A claimant that used time in the last frame keeps a fair share in this frame, so the first caller cannot starve the others.
    /// </summary>
    public sealed class FrameBudget
    {
        private int _frame = -1;
        private double _spent;
        private readonly System.Collections.Generic.Dictionary<string, double> _lastUsed = new System.Collections.Generic.Dictionary<string, double>();
        private readonly System.Collections.Generic.Dictionary<string, double> _nowUsed = new System.Collections.Generic.Dictionary<string, double>();
        private readonly System.Collections.Generic.Dictionary<string, double> _grants = new System.Collections.Generic.Dictionary<string, double>();
        private readonly System.Collections.Generic.HashSet<string> _seen = new System.Collections.Generic.HashSet<string>();

        private void Roll(int frame)
        {
            if (frame == _frame) return;
            // Claimants active in the frame just ended (or the one before it) count as busy.
            _lastUsed.Clear();
            if (frame == _frame + 1) foreach (var kv in _nowUsed) _lastUsed[kv.Key] = kv.Value;
            _nowUsed.Clear();
            _grants.Clear();
            _seen.Clear();
            _frame = frame;
            _spent = 0.0;
        }

        /// <summary>The ms left for this frame. A new frame starts again at the full budget.</summary>
        public double Remaining(int frame, double totalMs)
        {
            Roll(frame);
            return Math.Max(0.0, totalMs - _spent);
        }

        /// <summary>Records ms spent in this frame.</summary>
        public void Spend(int frame, double ms)
        {
            Roll(frame);
            _spent += ms;
        }

        /// <summary>
        /// The ms this claimant may use now. A claimant that asks again in the same frame gets the rest of its first grant.
        /// Alone, it gets all of what is left. When others used time in the last frame, it gets an equal share of what is left,
        /// and it never gets more than what is left after the shares of the others that have not asked yet.
        /// </summary>
        public double Grant(int frame, string key, double totalMs)
        {
            Roll(frame);
            double left = Math.Max(0.0, totalMs - _spent);
            if (_grants.TryGetValue(key, out double mine))
            {
                double used = _nowUsed.TryGetValue(key, out double u) ? u : 0.0;
                return Math.Max(0.0, Math.Min(left, mine - used));
            }
            int waiting = 0; // busy claimants that have not asked in this frame
            foreach (var other in _lastUsed.Keys) if (other != key && !_seen.Contains(other)) waiting++;
            double share = left / (waiting + 1);
            _seen.Add(key);
            _grants[key] = share;
            return share;
        }

        /// <summary>Records ms a claimant spent in this frame. The time counts against the shared total.</summary>
        public void Spend(int frame, string key, double ms)
        {
            Spend(frame, ms);
            _nowUsed[key] = (_nowUsed.TryGetValue(key, out double u) ? u : 0.0) + ms;
        }
    }
}
