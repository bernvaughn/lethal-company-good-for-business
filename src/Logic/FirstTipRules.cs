using System.Collections.Generic;
using System.Linq;
using GoodForBusiness.Core;

namespace GoodForBusiness.Logic
{
    public enum FirstTip { Egg, Hatch, Feed, Grown, TooBig, Lucky }

    /// <summary>The once-only rule for the first-hour tips. One record belongs to one player in one save.</summary>
    public sealed class FirstTipRecord
    {
        private readonly HashSet<FirstTip> _seen = new HashSet<FirstTip>();

        public bool Has(FirstTip tip) => _seen.Contains(tip);

        /// <summary>True when the tip must show now. A shown tip is marked. A tip is never marked while the setting is off.</summary>
        public bool Decide(FirstTip tip, bool settingOn, out string reason)
        {
            if (!settingOn) { reason = "ShowFirstTimeTips is off"; return false; }
            if (!_seen.Add(tip)) { reason = "already shown"; return false; }
            reason = "first time";
            return true;
        }

        public string Write() => string.Join(",", _seen.OrderBy(t => (int)t).Select(t => t.ToString()));

        public static FirstTipRecord Read(string? text)
        {
            var record = new FirstTipRecord();
            if (string.IsNullOrWhiteSpace(text)) return record;
            foreach (var part in text!.Split(','))
                if (System.Enum.TryParse<FirstTip>(part.Trim(), out var tip) && System.Enum.IsDefined(typeof(FirstTip), tip))
                    record._seen.Add(tip);
            return record;
        }
    }

    public static class FirstTipText
    {
        public static string Header(FirstTip tip)
        {
            switch (tip)
            {
                case FirstTip.Egg: return "Slime egg";
                case FirstTip.Hatch: return "A baby slime!";
                case FirstTip.Feed: return "Yum!";
                case FirstTip.Grown: return "A grown slime!";
                case FirstTip.Lucky: return "Feeling lucky!";
                default: return "Too big!";
            }
        }

        public static string Body(FirstTip tip, SlimeType kind)
        {
            switch (tip)
            {
                case FirstTip.Egg: return "A slime egg. Keep it on the ship: it hatches after a few take-offs. Look at it to see when.";
                case FirstTip.Hatch: return "Feed a baby slime scrap: hold an item and press E.";
                case FirstTip.Feed: return "Keep feeding it: a baby grows up once it has eaten enough.";
                case FirstTip.Lucky: return "A worthless item or a key gets a random value. Part can come out as chips; the rest feeds the slime.";
                case FirstTip.Grown:
                    var entry = SlimeLore.ForKind(kind);
                    var command = entry != null ? SlimeCommand.For(entry) : "slime";
                    return "Type " + command + " at the terminal to learn its job.";
                default: return "Too big for the ship door! It stays outside, rides in orbit and gets a new job.";
            }
        }

        public static string LogLine(FirstTip tip, bool shown, string reason) =>
            "First tip " + tip + ": " + (shown ? "shown" : "skipped") + " (" + reason + ").";
    }

    /// <summary>Which first-time tip a hand feed shows. The host picks the code; the client only maps it.</summary>
    public static class FeedTipRules
    {
        public const int None = 0;
        public const int Baby = 1;
        public const int Lucky = 2;

        /// <summary>grownBefore is read on the host before the feed is applied, so a baby that grows on this feed is still a baby feed.</summary>
        public static int Pick(bool grownBefore, bool lucky, bool cooked)
        {
            if (cooked) return None;
            if (lucky) return Lucky;
            return grownBefore ? None : Baby;
        }

        public static FirstTip? ToShow(int code, bool feederIsLocal)
        {
            if (!feederIsLocal) return null;
            if (code == Baby) return FirstTip.Feed;
            if (code == Lucky) return FirstTip.Lucky;
            return null;
        }
    }
}
