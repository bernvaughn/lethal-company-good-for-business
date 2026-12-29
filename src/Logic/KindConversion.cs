using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using GoodForBusiness.Core;

namespace GoodForBusiness.Logic
{
    /// <summary>
    /// Pure rules for turning a slime of an unavailable kind (off in config, or its mod is missing)
    /// into a random available kind when a save loads.
    /// </summary>
    public static class KindConversion
    {
        public static bool IsUnavailable(KindState state) => state != KindState.On;

        public static string Reason(KindState state)
            => state == KindState.OffMissingMod ? "required mod missing" : "turned off in config";

        /// <summary>A weighted pick among available kinds. None means leave the slime as it is.</summary>
        public static SlimeType PickReplacement(IReadOnlyList<(SlimeType Kind, bool Enabled, int Weight)> table, int roll)
            => EggKinds.Pick(table, roll);

        /// <summary>A stable seed (FNV-1a), so the same save item gets the same new kind on every load.</summary>
        public static int Seed(string? saveFile, string what, int raw, float x, float y, float z)
        {
            uint h = 2166136261;
            void Mix(int v)
            {
                for (int i = 0; i < 4; i++) { h ^= (uint)((v >> (8 * i)) & 0xFF); h *= 16777619; }
            }
            foreach (var c in (saveFile ?? "") + "|" + what) Mix(c);
            Mix(raw);
            Mix((int)Math.Round(x * 10f));
            Mix((int)Math.Round(y * 10f));
            Mix((int)Math.Round(z * 10f));
            return (int)(h & 0x7FFFFFFF);
        }

        /// <summary>Maps a baby's fed total. A baby that has not grown keeps its fraction of the stage 0 cost.</summary>
        public static int MapBabyFed(int fed, bool grown, int oldCost, int newCost, int[] oldExtra, int[] newExtra)
        {
            if (fed < 0) fed = 0;
            if (grown)
            {
                int stage = SizeStages.StageFor(fed, oldCost, oldExtra);
                return MapGrownFed(fed, stage, oldCost, newCost, oldExtra, newExtra);
            }
            oldCost = Math.Max(1, oldCost);
            newCost = Math.Max(1, newCost);
            long mapped = (long)fed * newCost / oldCost;
            if (mapped > newCost - 1) mapped = newCost - 1;
            return (int)Math.Max(0, mapped);
        }

        /// <summary>Keeps the size stage and the fraction of progress to the next stage.</summary>
        public static int MapGrownFed(int fed, int stage, int oldCost, int newCost, int[] oldExtra, int[] newExtra)
        {
            int top = SizeStages.MaxStage(newExtra);
            if (stage < 0) stage = 0;
            if (stage > top) stage = top;
            long oldLo = SizeStages.Threshold(stage, oldCost, oldExtra);
            long newLo = SizeStages.Threshold(stage, newCost, newExtra);
            if (stage >= top)
                return (int)Math.Min(int.MaxValue, newLo + Math.Max(0, fed - oldLo));
            long oldHi = SizeStages.Threshold(stage + 1, oldCost, oldExtra);
            long newHi = SizeStages.Threshold(stage + 1, newCost, newExtra);
            double span = Math.Max(1, oldHi - oldLo);
            double frac = Math.Max(0.0, Math.Min((fed - oldLo) / span, 0.999999));
            long result = newLo + (long)Math.Floor(frac * (newHi - newLo));
            if (result >= newHi) result = newHi - 1;
            if (result < newLo) result = newLo;
            return (int)result;
        }

        /// <summary>Changes the kind and maps the fed total. Resets state that only fits another kind.</summary>
        public static GrownSlimeRecord Convert(GrownSlimeRecord r, SlimeType to, int oldCost, int newCost, int[] oldExtra, int[] newExtra)
        {
            r.Fed = MapGrownFed(r.Fed, r.SizeStage, oldCost, newCost, oldExtra, newExtra);
            r.Kind = SlimeKinds.Name(to);
            if (to != SlimeType.Cooking) r.CookHeld = null;
            return r;
        }

        /// <summary>The form is "egg", "baby" or "size stage N" (N counts from 1).</summary>
        public static string LogLine(SlimeType from, KindState why, SlimeType to, string form)
            => $"Kind unavailable: {from} ({Reason(why)}) -> {to}, {form}";

        public static string StageForm(int stage) => $"size stage {stage + 1}";

        /// <summary>One line for the players. Eggs count as slimes. Zero gives null.</summary>
        public static string? Notice(IReadOnlyDictionary<SlimeType, int> countsByOldKind)
        {
            var rows = countsByOldKind.Where(p => p.Value > 0).OrderBy(p => (int)p.Key).ToList();
            if (rows.Count == 0) return null;
            int total = rows.Sum(p => p.Value);
            var sb = new StringBuilder();
            for (int i = 0; i < rows.Count; i++)
            {
                if (i > 0) sb.Append(i == rows.Count - 1 ? " and " : ", ");
                sb.Append(rows[i].Value).Append(' ').Append(rows[i].Key);
            }
            if (total == 1) return $"{sb} slime became another kind";
            return $"{sb} slimes became other kinds";
        }
    }
}
