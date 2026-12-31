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
        private int _steps;

        /// <summary>Runs steps until the budget is spent or the job ends. Returns true when the job is done. An exception ends the job and lands in <see cref="Error"/>.</summary>
        public bool Pump(Func<double> nowMs, double budgetMs)
        {
            if (Done) return true;
            if (budgetMs <= 0.0) return false;
            double start = nowMs();
            try
            {
                while (true)
                {
                    double t0 = nowMs();
                    bool more = _job.MoveNext();
                    double stepMs = nowMs() - t0;
                    _steps++;
                    if (stepMs > LongestStepMs) { LongestStepMs = stepMs; LongestStep = more ? (_job.Current as string ?? ("step " + _steps)) : "final step (after the last yield)"; }
                    if (!more) { Done = true; break; }
                    if (ReferenceEquals(_job.Current, Pause) || nowMs() - start >= budgetMs) break;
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

    /// <summary>One time budget per frame, shared by every job that runs in that frame.</summary>
    public sealed class FrameBudget
    {
        private int _frame = -1;
        private double _spent;

        /// <summary>The ms left for this frame. A new frame starts again at the full budget.</summary>
        public double Remaining(int frame, double totalMs)
        {
            if (frame != _frame) { _frame = frame; _spent = 0.0; }
            return Math.Max(0.0, totalMs - _spent);
        }

        /// <summary>Records ms spent in this frame.</summary>
        public void Spend(int frame, double ms)
        {
            if (frame != _frame) { _frame = frame; _spent = 0.0; }
            _spent += ms;
        }
    }
}
