using System;
using System.Collections.Generic;
using System.Globalization;
using System.Text;

namespace GoodForBusiness.Logic
{
    public enum ThreatStance { Cautious, Ignore, Flee }

    /// <summary>
    /// A slime on a job is only afraid of a monster that is after it. Pure rules, no game types.
    /// The game code reads the answer and moves the slime.
    /// </summary>
    public static class JobCourage
    {
        /// <summary>A hit this recent counts as "just hit". Same as the monster attack grace time.</summary>
        public const float HitRecentSeconds = 2f;
        /// <summary>A fleeing slime goes back to its job after this long out of the monster's reach.</summary>
        public const float ResumeSeconds = 3f;
        /// <summary>A fleeing slime goes back to its job after this long, whatever the monster does.</summary>
        public const float MaxFleeSeconds = 12f;
        /// <summary>Out of reach means farther than the monster's reach times this.</summary>
        public const float OutOfReachFactor = 3f;

        /// <summary>Cautious for an idle slime or with the setting off. On a job: flee when targeted or just hit, else ignore.</summary>
        public static ThreatStance Stance(bool brave, bool onJob, bool targeted, bool hitRecently)
        {
            if (!brave || !onJob) return ThreatStance.Cautious;
            return targeted || hitRecently ? ThreatStance.Flee : ThreatStance.Ignore;
        }

        /// <summary>True when a fleeing slime goes back to its job.</summary>
        public static bool Resume(bool stillTargeted, float secondsOutOfReach, float secondsFleeing)
        {
            if (stillTargeted) return false;
            return secondsOutOfReach >= ResumeSeconds || secondsFleeing >= MaxFleeSeconds;
        }

        public static string IgnoreLine(string monster, string kind, float distance)
            => "Slime ignores (" + monster + ", " + kind + "): not targeted, " + distance.ToString("0.0", CultureInfo.InvariantCulture) + " m";

        public static string FleeLine(string monster, string kind, string reason = "targeted")
            => "Slime flees (" + monster + ", " + kind + "): " + reason;

        public enum HitAction { KeepJobFlee, StepAway }

        /// <summary>
        /// What a slime does when a monster hits it. On a job (with BraveOnJobs) it flees and keeps its job. Otherwise it steps away
        /// from the attacker, even when the monster did not target it. Any size, any monster.
        /// </summary>
        public static HitAction OnMonsterHit(bool brave, bool onJob) => brave && onJob ? HitAction.KeepJobFlee : HitAction.StepAway;

        public static string ResumeLine(string kind, string job)
            => "Slime resumes (" + kind + "): " + job;

        /// <summary>The count of jobs per slime kind for one landing.</summary>
        public static readonly JobTally Tally = new JobTally();

        /// <summary>The Porter run may time out only when its slime made no progress to its goal.</summary>
        public const float ProgressMeters = 2f;
    }

    /// <summary>Counts the active seconds of a run. A pause or a long gap between ticks does not count.</summary>
    public struct RunClock
    {
        public const float MaxStepSeconds = 1.5f;
        private float _last;
        private bool _started;
        public float Active { get; private set; }

        public void Reset() { _last = 0f; _started = false; Active = 0f; }

        public void Tick(float now, bool paused = false)
        {
            if (_started && !paused)
            {
                float dt = now - _last;
                if (dt > 0f && dt <= MaxStepSeconds) Active += dt;
            }
            _last = now;
            _started = true;
        }
    }

    /// <summary>Jobs started, finished and abandoned per slime kind.</summary>
    public sealed class JobTally
    {
        private sealed class Row
        {
            public int Started, Finished, Abandoned, Pulled;
            public readonly SortedDictionary<string, int> Why = new SortedDictionary<string, int>(StringComparer.Ordinal);
        }

        private readonly SortedDictionary<string, Row> _rows = new SortedDictionary<string, Row>(StringComparer.Ordinal);

        private Row For(string kind)
        {
            if (!_rows.TryGetValue(kind, out var r)) _rows[kind] = r = new Row();
            return r;
        }

        /// <summary>Makes a zero row, so the line shows a kind that had a chance to work and did not start.</summary>
        public void Seen(string kind) => For(kind);

        public void Start(string kind) => For(kind).Started++;

        public void Finish(string kind) => For(kind).Finished++;

        /// <summary>The ship took off and pulled the slime aboard with its load. This is not a delivered trip.</summary>
        public void PulledAtTakeOff(string kind) => For(kind).Pulled++;

        /// <summary>Kinds whose line says "delivered", and counts a take-off pull apart.</summary>
        public static bool CountsPulls(string kind) => kind == "Scavenger";

        public void Abandon(string kind, string why)
        {
            var r = For(kind);
            r.Abandoned++;
            why = string.IsNullOrEmpty(why) ? "unknown" : why;
            r.Why.TryGetValue(why, out int n);
            r.Why[why] = n + 1;
        }

        public int DoorsOnFoot { get; private set; }
        public int DoorsByFallback { get; private set; }

        /// <summary>A slime reached a facility door: on foot, or by the fallback jump to the door.</summary>
        public void DoorReached(bool byFallback)
        {
            if (byFallback) DoorsByFallback++;
            else DoorsOnFoot++;
        }

        public void Reset() { _rows.Clear(); DoorsOnFoot = DoorsByFallback = 0; }

        public string Line()
        {
            string doors = "; doors reached: on foot " + DoorsOnFoot + ", by fallback " + DoorsByFallback;
            if (_rows.Count == 0) return "Jobs this landing: none" + doors;
            var sb = new StringBuilder("Jobs this landing: ");
            bool first = true;
            foreach (var pair in _rows)
            {
                if (!first) sb.Append("; ");
                first = false;
                var r = pair.Value;
                sb.Append(pair.Key).Append(" started ").Append(r.Started);
                if (CountsPulls(pair.Key)) sb.Append(", delivered ").Append(r.Finished).Append(", pulled aboard at take-off ").Append(r.Pulled);
                else sb.Append(", finished ").Append(r.Finished);
                sb.Append(", abandoned ").Append(r.Abandoned);
                if (r.Why.Count > 0)
                {
                    sb.Append(" (");
                    bool f2 = true;
                    foreach (var w in r.Why)
                    {
                        if (!f2) sb.Append(", ");
                        f2 = false;
                        sb.Append(w.Key).Append(' ').Append(w.Value);
                    }
                    sb.Append(')');
                }
            }
            return sb.Append(doors).ToString();
        }
    }
}
