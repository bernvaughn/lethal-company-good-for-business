using System.Collections.Generic;
using System.Linq;
using GoodForBusiness.Core;

namespace GoodForBusiness.Logic
{
    /// <summary>One hatch and what the host decided about its tip.</summary>
    public sealed class HatchDecision
    {
        public HatchDecision(SlimeType kind, bool shown, string reason) { Kind = kind; Shown = shown; Reason = reason; }
        public SlimeType Kind { get; }
        public bool Shown { get; }
        public string Reason { get; }
    }

    /// <summary>The new-kind tip rule and its text. Pure: no game types.</summary>
    public static class HatchNotice
    {
        public const float GapSeconds = 6f;
        public const int MaxTips = 3;
        public const string SummaryHeader = "New slime kinds";

        /// <summary>
        /// One decision per hatch, in order. <paramref name="aliveBefore"/> counts the living slimes of each kind
        /// before the batch (babies, grown, in orbit and away included; dead ones and eggs excluded).
        /// </summary>
        public static (List<HatchDecision> Decisions, List<SlimeType> Announced) Decide(
            IReadOnlyDictionary<SlimeType, int> aliveBefore, IReadOnlyList<SlimeType> hatched, bool settingOn)
        {
            var decisions = new List<HatchDecision>();
            var announced = new List<SlimeType>();
            var seen = new HashSet<SlimeType>();
            foreach (var kind in hatched)
            {
                aliveBefore.TryGetValue(kind, out int alive);
                bool earlier = !seen.Add(kind);
                if (!settingOn) decisions.Add(new HatchDecision(kind, false, "setting off"));
                else if (alive > 0) decisions.Add(new HatchDecision(kind, false, "kind already present: " + alive + " alive"));
                else if (earlier) decisions.Add(new HatchDecision(kind, false, "kind already present: hatched earlier in this batch"));
                else { decisions.Add(new HatchDecision(kind, true, "new kind")); announced.Add(kind); }
            }
            return (decisions, announced);
        }

        public static string Body(SlimeType kind)
        {
            var name = SlimeRoster.NameOf(kind);
            return ("A " + name + " has hatched. " + SlimeLore.HatchLine(kind)).TrimEnd();
        }

        /// <summary>The tips to show in order. At most <see cref="MaxTips"/>; the last one lists the rest.</summary>
        public static List<(string Header, string Body)> Tips(IReadOnlyList<SlimeType> kinds)
        {
            var tips = new List<(string, string)>();
            if (kinds.Count <= MaxTips)
            {
                foreach (var k in kinds) tips.Add((SlimeRoster.NameOf(k), Body(k)));
                return tips;
            }
            for (int i = 0; i < MaxTips - 1; i++) tips.Add((SlimeRoster.NameOf(kinds[i]), Body(kinds[i])));
            var rest = kinds.Skip(MaxTips - 1).Select(SlimeRoster.NameOf);
            tips.Add((SummaryHeader, "Also hatched: " + string.Join(", ", rest) + "."));
            return tips;
        }

        public static string LogLine(HatchDecision d)
            => "Hatch: " + SlimeRoster.NameOf(d.Kind).Replace(" Slime", "") + ", "
               + (d.Shown ? "tip shown" : "no tip (" + d.Reason + ")");
    }
}
