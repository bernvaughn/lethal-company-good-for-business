using System;

namespace GoodForBusiness.Logic
{
    /// <summary>Pure rules for the egg hatch timer. The days count the take-offs left before the egg hatches.</summary>
    public static class EggTimer
    {
        public const int DaysMax = 99;
        public const int DefaultMin = 1;
        public const int DefaultMax = 3;

        /// <summary>
        /// Reads the two settings. A value below 0 or above <see cref="DaysMax"/> uses that setting's default.
        /// A minimum above the maximum uses the maximum for both. The warning names each setting it changed.
        /// </summary>
        public static (int Min, int Max) Range(int min, int max, out string? warning)
        {
            var parts = new System.Collections.Generic.List<string>();
            if (min < 0 || min > DaysMax)
            {
                parts.Add($"HatchMinDays {min} is out of range (0 to {DaysMax}). Using {DefaultMin}.");
                min = DefaultMin;
            }
            if (max < 0 || max > DaysMax)
            {
                parts.Add($"HatchMaxDays {max} is out of range (0 to {DaysMax}). Using {DefaultMax}.");
                max = DefaultMax;
            }
            if (min > max)
            {
                parts.Add($"HatchMinDays {min} is above HatchMaxDays {max}. Using {max} for both.");
                min = max;
            }
            warning = parts.Count == 0 ? null : string.Join(" ", parts);
            return (min, max);
        }

        /// <summary>A whole number from min to max. <paramref name="roll"/> is any random number.</summary>
        public static int Roll(int min, int max, int roll)
        {
            if (max < min) max = min;
            long r = roll < 0 ? -(long)roll : roll;
            return min + (int)(r % (max - min + 1));
        }

        /// <summary>One take-off. Only an egg in the ship room counts down. The floor is 0.</summary>
        public static int Tick(int days, bool inShipRoom)
        {
            if (!inShipRoom || days <= 0) return Math.Max(days, 0);
            return days - 1;
        }

        public static bool IsDue(int days) => days == 0;

        /// <summary>The short hatch text. Empty while the number has not synced.</summary>
        public static string PromptLine(int days)
        {
            if (days < 0) return "";
            if (days <= 1) return "hatches at take-off";
            return $"hatches in {days} days";
        }

        public static string GrabTip(int days)
        {
            var line = PromptLine(days);
            return line.Length == 0 ? "Grab : [E]" : "Grab : [E]\nSlime egg: " + line;
        }

        public static string ScanLine(int scrapValue, int days)
        {
            var line = PromptLine(days);
            var value = $"Value: ${scrapValue}";
            return line.Length == 0 ? value : value + "\n" + char.ToUpperInvariant(line[0]) + line.Substring(1);
        }
    }
}
