using System;
using System.Collections.Generic;
using System.Globalization;

namespace GoodForBusiness.Logic
{
    /// <summary>What the next try at a refused destination does.</summary>
    public enum JumpPlan { Normal, Wider, OnFoot }

    /// <summary>
    /// Host only. Counts identical super jump refusals per destination so a slime never repeats the same refused jump for ever.
    /// Two identical refusals: the next try uses a wider ring. A refused wider try: no jump to that place for a while, so the slime walks
    /// or the job gives it up. A started flight clears the count.
    /// </summary>
    public sealed class JumpRefusals
    {
        public const int IdenticalLimit = 2;
        public const float HoldSeconds = 120f;
        public const string NoSpot = "no clear landing spot";
        public const string NoArc = "no clear arc";
        public const string Aboard = "the destination is aboard";
        public const string Crosses = "CrossesFacility";
        public const string TooFar = "too far";

        private sealed class Entry
        {
            public string Why = "";
            public int Count;
            public JumpPlan Plan;
            public float Until;
        }

        private readonly Dictionary<(int, int), Entry> _entries = new Dictionary<(int, int), Entry>();

        /// <summary>The refusal category that counts, or null for a reason that is not about the destination (gate busy, cooldown, too close, under attack).</summary>
        public static string? Category(string why)
        {
            if (why.StartsWith(NoSpot, StringComparison.Ordinal)) return NoSpot;
            if (why.StartsWith(NoArc, StringComparison.Ordinal)) return NoArc;
            if (why == Aboard || why == Crosses || why == TooFar) return why;
            return null;
        }

        private static (int, int) KeyOf(float x, float z) => ((int)MathF.Round(x), (int)MathF.Round(z));

        /// <summary>The plan for the next try at this destination.</summary>
        public JumpPlan PlanFor(float x, float z, float now)
        {
            if (!_entries.TryGetValue(KeyOf(x, z), out var e)) return JumpPlan.Normal;
            if (e.Plan == JumpPlan.OnFoot && now >= e.Until) { _entries.Remove(KeyOf(x, z)); return JumpPlan.Normal; }
            return e.Plan;
        }

        public bool IsHeld(float x, float z, float now) => PlanFor(x, z, now) == JumpPlan.OnFoot;

        /// <summary>Seconds left on the hold, or 0.</summary>
        public float HeldLeft(float x, float z, float now)
            => _entries.TryGetValue(KeyOf(x, z), out var e) && e.Plan == JumpPlan.OnFoot ? Math.Max(0f, e.Until - now) : 0f;

        /// <summary>Notes one refusal. Returns the plan for the next try. An uncounted reason changes nothing.</summary>
        public JumpPlan Note(float x, float z, string why, float now)
        {
            var cat = Category(why);
            if (cat == null) return PlanFor(x, z, now);
            var key = KeyOf(x, z);
            if (!_entries.TryGetValue(key, out var e)) _entries[key] = e = new Entry();
            if (e.Plan == JumpPlan.OnFoot && now < e.Until) return JumpPlan.OnFoot;
            if (e.Plan == JumpPlan.Wider)
            {
                // The wider try failed, whatever the reason.
                e.Plan = JumpPlan.OnFoot;
                e.Until = now + HoldSeconds;
                return e.Plan;
            }
            if (e.Why != cat) { e.Why = cat; e.Count = 0; e.Plan = JumpPlan.Normal; }
            e.Count++;
            if (e.Count >= IdenticalLimit) e.Plan = JumpPlan.Wider;
            return e.Plan;
        }

        /// <summary>A flight started to this destination: forget its refusals.</summary>
        public void Clear(float x, float z) => _entries.Remove(KeyOf(x, z));

        public void Reset() => _entries.Clear();

        /// <summary>The one log line for a change of plan.</summary>
        public static string PlanLine(string kind, string why, JumpPlan plan)
        {
            string head = "Slime super jump refused " + IdenticalLimit.ToString(CultureInfo.InvariantCulture) + " times (" + kind + "): " + why + "; ";
            return plan == JumpPlan.Wider
                ? head + "trying a wider ring of landing spots."
                : head + "no more jumps to that place for " + HoldSeconds.ToString("0", CultureInfo.InvariantCulture) + " s, on foot or another plan.";
        }
    }

    /// <summary>The "why" text of a super jump, for the log.</summary>
    public static class SuperJumpPurpose
    {
        public const string PlayerInNeed = "to a player in need";

        /// <summary>
        /// "to a player in need" only for a Rescue or Medic jump that has a hurt or trapped player. Otherwise the real purpose.
        /// </summary>
        public static string Label(bool rescueOrMedic, bool playerInNeed, bool distractTargetLive, bool toDoor, string? doorLabel,
            bool returning, string? homeDoorLabel)
        {
            if (rescueOrMedic && playerInNeed) return PlayerInNeed;
            if (distractTargetLive) return "to a monster to distract";
            if (toDoor) return DoorLanding.ToDoor(doorLabel ?? "main entrance");
            if (returning) return homeDoorLabel != null ? DoorLanding.Home(homeDoorLabel) : "going home";
            return "to its destination";
        }
    }
}
