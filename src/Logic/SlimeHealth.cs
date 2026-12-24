using System;
using System.Collections.Generic;
using System.Globalization;

namespace GoodForBusiness.Logic
{
    /// <summary>Health of a grown slime per size stage. Stage 0 is the first grown size.</summary>
    public static class SlimeHealth
    {
        public const string DefaultHealthPerSizeStage = "4,6,9,12";

        public static int[] Default => Parse(DefaultHealthPerSizeStage);

        /// <summary>Skips bad and non-positive entries. Falls back to the default when none are left.</summary>
        public static int[] Parse(string? text)
        {
            var list = new List<int>();
            if (text != null)
            {
                foreach (var part in text.Split(','))
                {
                    if (int.TryParse(part.Trim(), NumberStyles.Integer, CultureInfo.InvariantCulture, out var n) && n > 0)
                        list.Add(n);
                }
            }
            if (list.Count > 0) return list.ToArray();
            return Parse(DefaultHealthPerSizeStage);
        }

        public static bool IsValid(string? text)
        {
            if (text == null) return false;
            foreach (var part in text.Split(','))
                if (!(int.TryParse(part.Trim(), NumberStyles.Integer, CultureInfo.InvariantCulture, out var n) && n > 0))
                    return false;
            return true;
        }

        /// <summary>Clamps the stage to the table.</summary>
        public static int ForStage(int[] table, int stage)
        {
            if (table == null || table.Length == 0) table = Parse(DefaultHealthPerSizeStage);
            return table[Math.Max(0, Math.Min(stage, table.Length - 1))];
        }
    }
}
