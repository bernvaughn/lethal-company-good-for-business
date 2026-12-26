using System;
using System.Collections.Generic;
using System.Globalization;

namespace GoodForBusiness.Logic
{
    /// <summary>
    /// Size stages of a grown slime. Stage 0 is the first grown size and costs the slime's growth cost.
    /// Each stage above it costs extra scrap on top. From the door limit stage upward the slime is too big for the ship door.
    /// Pure logic, no game types.
    /// </summary>
    public static class SizeStages
    {
        public const string DefaultCosts = "300,500,800";
        public const string DefaultScales = "4,6,9,12";
        public const int DefaultDoorLimit = 2;

        /// <summary>Width of a baby slime body in metres. Shown width is this times the scale.</summary>
        public const float BabyWidth = 0.22f;
        /// <summary>A stage that fits is drawn at most this much of the door width.</summary>
        public const float FitsMargin = 0.05f;
        /// <summary>A too-big stage is drawn at least 1.2 times the door width.</summary>
        public const float TooBigMargin = 0.20f;

        /// <summary>Extra scrap per stage above stage 0. Skips bad and non-positive entries. Falls back to the default.</summary>
        public static int[] ParseCosts(string? text)
        {
            var list = new List<int>();
            if (text != null)
                foreach (var part in text.Split(','))
                    if (int.TryParse(part.Trim(), NumberStyles.Integer, CultureInfo.InvariantCulture, out var n) && n > 0) list.Add(n);
            return list.Count > 0 ? list.ToArray() : ParseCosts(DefaultCosts);
        }

        public static bool IsValid(string? text) => SlimeHealth.IsValid(text);

        /// <summary>Baby multiples per stage. Skips bad entries. Falls back to the default.</summary>
        public static float[] ParseScales(string? text)
        {
            var list = new List<float>();
            if (text != null)
                foreach (var part in text.Split(','))
                    if (float.TryParse(part.Trim(), NumberStyles.Float, CultureInfo.InvariantCulture, out var f) && f >= 1f && !float.IsInfinity(f)) list.Add(f);
            return list.Count > 0 ? list.ToArray() : ParseScales(DefaultScales);
        }

        public static bool IsValidScales(string? text)
        {
            if (text == null) return false;
            foreach (var part in text.Split(','))
                if (!(float.TryParse(part.Trim(), NumberStyles.Float, CultureInfo.InvariantCulture, out var f) && f >= 1f && !float.IsInfinity(f))) return false;
            return true;
        }

        /// <summary>The highest stage. Stage 0 plus one stage per extra cost.</summary>
        public static int MaxStage(int[] extra) => extra == null ? 0 : extra.Length;

        public static bool IsMaxStage(int stage, int[] extra) => stage >= MaxStage(extra);

        /// <summary>Total scrap fed that reaches this stage. Stage 0 is the growth cost.</summary>
        public static long Threshold(int stage, int growCost, int[] extra)
        {
            long total = Math.Max(1, growCost);
            int top = Math.Min(Math.Max(0, stage), MaxStage(extra));
            for (int i = 0; i < top; i++) total += Math.Max(1, extra[i]);
            return total;
        }

        /// <summary>The highest stage this fed total reaches. Never below 0 and never above the top stage.</summary>
        public static int StageFor(int fed, int growCost, int[] extra)
        {
            int stage = 0;
            for (int s = 1; s <= MaxStage(extra); s++)
            {
                if (fed >= Threshold(s, growCost, extra)) stage = s;
                else break;
            }
            return stage;
        }

        /// <summary>Total fed needed for the next stage. At the top stage it is the top threshold.</summary>
        public static long NextThreshold(int stage, int growCost, int[] extra)
            => Threshold(IsMaxStage(stage, extra) ? MaxStage(extra) : stage + 1, growCost, extra);

        /// <summary>True when the slime is too big for the door. A limit below 0 or above the top stage means never.</summary>
        public static bool IsTooBig(int stage, int limitStage, int maxStage)
            => limitStage >= 0 && limitStage <= maxStage && stage >= limitStage;

        /// <summary>Baby multiples for a stage. Clamped to the table, so a short table repeats its last entry.</summary>
        public static float ScaleFor(float[] table, int stage)
        {
            if (table == null || table.Length == 0) table = ParseScales(DefaultScales);
            return table[Math.Max(0, Math.Min(stage, table.Length - 1))];
        }

        /// <summary>Medic bite above stage 0: the fed total drops to the start of the stage below.</summary>
        public static int FedAfterBite(int stage, int growCost, int[] extra)
        {
            long t = Threshold(Math.Max(0, stage - 1), growCost, extra);
            return t > int.MaxValue ? int.MaxValue : (int)t;
        }

        /// <summary>Width of the door opening from the two jamb hit points along the lateral axis. 0 when unknown.</summary>
        public static float DoorWidthFromHits(float left, float right)
        {
            float w = Math.Abs(right - left);
            return float.IsNaN(w) || float.IsInfinity(w) ? 0f : w;
        }

        /// <summary>The scale to draw. Applies the door clamp so a fitting stage is narrower than the door and a too-big stage is wider.</summary>
        public static float ClampedScale(float scale, bool tooBig, float doorWidth)
        {
            float width = SlimeSize.ClampForDoor(scale * BabyWidth, !tooBig, doorWidth, tooBig ? TooBigMargin : FitsMargin);
            return width / BabyWidth;
        }

        /// <summary>Scan text of a grown creature above its first stage, or at it.</summary>
        public static string ScanText(int fed, int stage, int growCost, int[] extra, int limitStage = -1)
        {
            if (IsMaxStage(stage, extra)) return "fully grown";
            string text = $"size {stage + 1} of {MaxStage(extra) + 1}, fed {fed} / {NextThreshold(stage, growCost, extra)}";
            int max = MaxStage(extra);
            if (!IsTooBig(stage, limitStage, max) && IsTooBig(stage + 1, limitStage, max)) text += ", next size: too big for the ship";
            return text;
        }

        /// <summary>
        /// True when this feed takes a slime that fits the ship to a too-big stage. A baby counts as fitting
        /// and only grows once the fed total reaches the growth cost.
        /// </summary>
        public static bool BecomesTooBig(int currentStage, bool grown, int fed, int add, int growCost, int[] extra, int limitStage)
        {
            int max = MaxStage(extra);
            if (add <= 0) return false;
            if (grown && IsTooBig(currentStage, limitStage, max)) return false;
            long total = (long)fed + add;
            if (!grown && total < Math.Max(1, growCost)) return false;
            int after = StageFor((int)Math.Min(total, int.MaxValue), growCost, extra);
            return IsTooBig(after, limitStage, max);
        }
    }
}
