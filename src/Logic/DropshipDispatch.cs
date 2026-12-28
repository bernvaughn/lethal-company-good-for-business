using System.Collections.Generic;
using System.Globalization;

namespace GoodForBusiness.Logic
{
    public enum DropshipWay { Walk, Leap, Launch }

    public struct DropshipEta
    {
        /// <summary>Seconds on foot. Null when there is no nav path.</summary>
        public float? Walk, Leap, Launch;
        public float TimeLeft;
        public bool TooBig, LeapOn;
    }

    public struct DropshipPlan
    {
        public DropshipWay Way;
        public float Eta;
        /// <summary>Even the best way misses the timer.</summary>
        public bool Late;
    }

    /// <summary>Pure rules for who goes to the dropship and how. No game types.</summary>
    public static class DropshipDispatch
    {
        public const float Margin = 3f;
        public const float StuckSeconds = 4f;

        /// <summary>A too-big Porter leaps. A grown one walks when that fits, else it launches. A walk that cannot make it is never chosen when a faster way exists.</summary>
        public static DropshipPlan Choose(DropshipEta e)
        {
            bool Fits(float? t) => t.HasValue && t.Value + Margin <= e.TimeLeft;
            if (e.TooBig && e.LeapOn && e.Leap.HasValue && (Fits(e.Leap) || !Fits(e.Walk)))
                return new DropshipPlan { Way = DropshipWay.Leap, Eta = e.Leap.Value, Late = !Fits(e.Leap) };
            if (Fits(e.Walk)) return new DropshipPlan { Way = DropshipWay.Walk, Eta = e.Walk!.Value };
            DropshipPlan best = default;
            bool any = false;
            void Try(DropshipWay w, float? t)
            {
                if (!t.HasValue || (any && t.Value >= best.Eta)) return;
                best = new DropshipPlan { Way = w, Eta = t.Value, Late = !Fits(t) };
                any = true;
            }
            Try(DropshipWay.Walk, e.Walk);
            if (e.TooBig && e.LeapOn) Try(DropshipWay.Leap, e.Leap);
            if (!e.TooBig) Try(DropshipWay.Launch, e.Launch);
            if (!any) return new DropshipPlan { Way = DropshipWay.Walk, Eta = float.PositiveInfinity, Late = true };
            return best;
        }

        /// <summary>True when a second Porter must go: the first is late, has not moved 2 m in 4 s, was refused or failed.</summary>
        public static bool NeedBackup(float? primaryEta, float timeLeft, float stuckSeconds, bool refused, bool failed)
            => refused || failed || stuckSeconds >= StuckSeconds || (primaryEta.HasValue && primaryEta.Value + Margin > timeLeft);

        /// <summary>The index of the smallest ETA. A too-big Porter wins a tie. Null when there is no offer.</summary>
        public static int? PickBest(IReadOnlyList<(float eta, bool tooBig)> offers, int skip = -1)
        {
            int? best = null;
            for (int i = 0; i < offers.Count; i++)
            {
                if (i == skip) continue;
                if (!best.HasValue || offers[i].eta < offers[best.Value].eta || (offers[i].eta == offers[best.Value].eta && offers[i].tooBig && !offers[best.Value].tooBig)) best = i;
            }
            return best;
        }

        /// <summary>Slow-walk speed, in m/s, when the slime has not moved yet: a hop of about 3 m every 1.5 s.</summary>
        public const float DefaultSpeed = 1.5f;

        public static float WalkSeconds(float pathMeters, float speed) => pathMeters / System.Math.Max(0.3f, speed);

        /// <summary>The wait before opening: the usual delay, cut so the Porter still has time to arrive.</summary>
        public static float OpenDelay(float delay, float timeLeft, float eta) => System.Math.Max(0f, System.Math.Min(delay, timeLeft - Margin - eta));

        public static string PlanLine(string who, DropshipPlan p, float timeLeft)
            => who + " goes to the dropship: " + p.Way.ToString().ToLowerInvariant() + ", ETA " + F(p.Eta) + " s, time left " + F(timeLeft) + " s" + (p.Late ? ", late" : "");

        private static string F(float v) => v.ToString("0.0", CultureInfo.InvariantCulture);
    }

    /// <summary>Counts the dropships of one landing: seen, who opened them, and which left shut.</summary>
    public sealed class DropshipTally
    {
        public int Seen, ByPorter, ByPlayer;
        private readonly List<string> _unopened = new List<string>();

        public int Unopened => _unopened.Count;
        public void NoteSeen() => Seen++;
        public void NoteOpened(bool byPorter) { if (byPorter) ByPorter++; else ByPlayer++; }
        public void NoteUnopened(string reason) => _unopened.Add(reason);
        public void Reset() { Seen = ByPorter = ByPlayer = 0; _unopened.Clear(); }

        public string Line()
            => "Dropships this landing: " + Seen + " seen, " + ByPorter + " opened by a Porter, " + ByPlayer + " opened by a player, " + Unopened + " left unopened"
               + (Unopened > 0 ? " (" + string.Join("; ", _unopened) + ")" : "") + ".";
    }
}
