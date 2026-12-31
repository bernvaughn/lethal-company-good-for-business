using System;
using System.Collections.Generic;

namespace GoodForBusiness.Logic
{
    /// <summary>
    /// One time budget per frame for all work that may wait: AI intervals, heavy searches, timed checks and danger scans.
    /// Motion (hop arcs, super jump charge-up, tumble, bounce, launch flights) never asks it. A job that cannot run keeps its
    /// place in the queue. At least one job runs per frame, and a job that has waited its limit runs anyway.
    /// </summary>
    public sealed class ThinkBudget
    {
        public const double ThinkMs = 3.0;
        /// <summary>A waiter that was not asked for this many frames is dropped from the queue.</summary>
        public const int StaleFrames = 3;
        /// <summary>Longest waits, in frames, by kind of work (60 frames is one second).</summary>
        public const int HopDecisionWait = 6, AiIntervalWait = 3, DangerScanWait = 15, TimedCheckWait = 30;

        private readonly List<(ulong key, int first, int seen)> _queue = new List<(ulong, int, int)>();
        private int _frame = -1, _ranThisFrame;

        public ThinkBudget(double budgetMs = ThinkMs) { BudgetMs = budgetMs; }

        /// <summary>The ms shared by every job of a frame. Search turns charge the same budget.</summary>
        public FrameBudget Budget { get; } = new FrameBudget();
        public double BudgetMs { get; }
        public int Waiting => _queue.Count;

        /// <summary>A queue key for a slime and a kind of work. Keep the kind below 16.</summary>
        public static ulong Key(ulong id, int kind) => (id << 4) | (uint)(kind & 15);

        public double Remaining(int frame) => Budget.Remaining(frame, BudgetMs);

        /// <summary>True when the job may run now. The caller then runs it and calls <see cref="End"/>.</summary>
        public bool TryBegin(ulong key, int frame, int maxWaitFrames)
        {
            if (frame != _frame)
            {
                _frame = frame;
                _ranThisFrame = 0;
                for (int i = _queue.Count - 1; i >= 0; i--)
                    if (frame - _queue[i].seen > StaleFrames) _queue.RemoveAt(i);
            }
            int pos = -1;
            for (int i = 0; i < _queue.Count; i++)
            {
                if (_queue[i].key != key) continue;
                pos = i;
                break;
            }
            if (pos < 0)
            {
                _queue.Add((key, frame, frame));
                pos = _queue.Count - 1;
            }
            else _queue[pos] = (key, _queue[pos].first, frame);
            bool overdue = frame - _queue[pos].first >= maxWaitFrames;
            bool canRun = _ranThisFrame == 0 || Budget.Remaining(frame, BudgetMs) > 0.0;
            if (!overdue && (pos != 0 || !canRun)) return false;
            _queue.RemoveAt(pos);
            _ranThisFrame++;
            return true;
        }

        /// <summary>Charges the time of a finished job to this frame.</summary>
        public void End(int frame, double ms) => Budget.Spend(frame, ms);

        /// <summary>A job that is no longer wanted leaves the queue.</summary>
        public void Cancel(ulong key)
        {
            for (int i = 0; i < _queue.Count; i++)
            {
                if (_queue[i].key != key) continue;
                _queue.RemoveAt(i);
                return;
            }
        }
    }
}
