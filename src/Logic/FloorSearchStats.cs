using System;
using System.Collections.Generic;
using System.Globalization;

namespace GoodForBusiness.Logic
{
    /// <summary>How one floor jump search ask was answered.</summary>
    public enum FloorAnswer { Full, Cache, Skipped }

    /// <summary>Why a floor jump search ask was skipped without a search.</summary>
    public enum FloorSkip { Idle, Wait, Backoff, FrameCap }

    /// <summary>Counted floor jump search work, for the Frame window line and the landing line. Two sets: the open window and the whole landing.</summary>
    public sealed class FloorSearchStats
    {
        public static readonly string[] Terms = { "none", "Casino", "Porter", "Forager", "Scavenger", "trip" };

        public sealed class Counts
        {
            public int Asked, Full, Cache, Idle, Wait, Backoff, FrameCap, EndedByLimit, Same, Differs, Route, Stuck;
            public readonly int[] ByMode = new int[8];
            public readonly int[] ByTerm = new int[Terms.Length];

            public int Skipped => Idle + Wait + Backoff + FrameCap;

            public string Text()
            {
                var c = CultureInfo.InvariantCulture;
                var modes = new List<string>();
                for (int i = 0; i < ByMode.Length; i++) if (ByMode[i] > 0) modes.Add("mode" + i.ToString(c) + " " + ByMode[i].ToString(c));
                var terms = new List<string>();
                for (int i = 0; i < ByTerm.Length; i++) if (ByTerm[i] > 0) terms.Add(Terms[i] + " " + ByTerm[i].ToString(c));
                return "floor search asked " + Asked.ToString(c) + " (route " + Route.ToString(c) + ", stuck " + Stuck.ToString(c) + "), full " + Full.ToString(c)
                    + ", from cache " + Cache.ToString(c) + ", skipped " + Skipped.ToString(c) + " (idle " + Idle.ToString(c) + ", wait " + Wait.ToString(c)
                    + ", backoff " + Backoff.ToString(c) + ", frame cap " + FrameCap.ToString(c) + "), ended by limit " + EndedByLimit.ToString(c)
                    + ", same answer " + Same.ToString(c) + " of " + (Same + Differs).ToString(c)
                    + (modes.Count > 0 ? ", by mode " + string.Join(" ", modes) : "") + (terms.Count > 0 ? ", by job " + string.Join(" ", terms) : "");
            }
        }

        public Counts Window { get; private set; } = new Counts();
        public Counts Landing { get; private set; } = new Counts();
        private readonly Dictionary<ulong, long> _last = new Dictionary<ulong, long>();

        private void Each(Action<Counts> act) { act(Window); act(Landing); }

        /// <summary>One ask that passed the idle rule. Reason, mode index and job term are split out.</summary>
        public void Ask(bool stuck, int mode, int term) => Each(c =>
        {
            c.Asked++;
            if (stuck) c.Stuck++; else c.Route++;
            if (mode >= 0 && mode < c.ByMode.Length) c.ByMode[mode]++;
            if (term >= 0 && term < c.ByTerm.Length) c.ByTerm[term]++;
        });

        public void Skip(FloorSkip why, bool counted = true) => Each(c =>
        {
            if (counted) c.Asked++;
            switch (why)
            {
                case FloorSkip.Idle: c.Idle++; break;
                case FloorSkip.Wait: c.Wait++; break;
                case FloorSkip.Backoff: c.Backoff++; break;
                default: c.FrameCap++; break;
            }
        });

        public void Answer(FloorAnswer how) => Each(c => { if (how == FloorAnswer.Full) c.Full++; else if (how == FloorAnswer.Cache) c.Cache++; });
        public void EndedByLimit() => Each(c => c.EndedByLimit++);

        /// <summary>Notes the picked spot of a slime (-1 for none). Counts whether it equals that slime's last answer.</summary>
        public void Picked(ulong id, long answer)
        {
            bool same = _last.TryGetValue(id, out var prev) && prev == answer;
            _last[id] = answer;
            Each(c => { if (same) c.Same++; else c.Differs++; });
        }

        public string TakeWindow() { var t = Window.Text(); Window = new Counts(); return t; }
        public string TakeLanding() { var t = Landing.Text(); Landing = new Counts(); return t; }
        public void ResetAnswers() => _last.Clear();
    }
}
