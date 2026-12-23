using System;
using System.Collections.Generic;
using System.Globalization;
using System.Text;

namespace GoodForBusiness.Logic
{
    /// <summary>Parses the per-moon rarity override string, for example "Titan:40,Rend:0".</summary>
    public static class MoonRarityOverrides
    {
        /// <summary>
        /// Parse "Moon:Rarity" entries split by commas. Bad entries are skipped and a message
        /// is added to <paramref name="warnings"/>. For a duplicate moon the last entry wins.
        /// </summary>
        public static List<KeyValuePair<string, int>> Parse(string? text, List<string> warnings)
        {
            var result = new List<KeyValuePair<string, int>>();
            if (string.IsNullOrWhiteSpace(text)) return result;

            foreach (var raw in text!.Split(','))
            {
                var entry = raw.Trim();
                if (entry.Length == 0) continue;

                int colon = entry.LastIndexOf(':');
                if (colon < 0)
                {
                    warnings.Add($"Ignored rarity override '{entry}': expected Moon:Rarity.");
                    continue;
                }

                var name = entry.Substring(0, colon).Trim();
                var number = entry.Substring(colon + 1).Trim();
                if (name.Length == 0)
                {
                    warnings.Add($"Ignored rarity override '{entry}': the moon name is empty.");
                    continue;
                }
                if (!int.TryParse(number, NumberStyles.Integer, CultureInfo.InvariantCulture, out var rarity))
                {
                    warnings.Add($"Ignored rarity override '{entry}': '{number}' is not a whole number.");
                    continue;
                }
                if (rarity < ConfigRules.RarityMin)
                {
                    warnings.Add($"Ignored rarity override '{entry}': rarity cannot be negative.");
                    continue;
                }

                int existing = result.FindIndex(p => string.Equals(p.Key, name, StringComparison.OrdinalIgnoreCase));
                if (existing >= 0)
                {
                    warnings.Add($"Duplicate rarity override for '{name}'. The last entry wins.");
                    result.RemoveAt(existing);
                }
                result.Add(new KeyValuePair<string, int>(name, rarity));
            }
            return result;
        }

        /// <summary>
        /// Turn a moon name into the form used by the LevelTypes enum names.
        /// "41 Experimentation" gives "ExperimentationLevel". "Titan" gives "TitanLevel".
        /// </summary>
        public static string CanonicalLevelName(string? name)
        {
            if (name == null) return string.Empty;
            int start = 0;
            while (start < name.Length && (char.IsDigit(name[start]) || char.IsWhiteSpace(name[start]))) start++;

            var sb = new StringBuilder();
            for (int i = start; i < name.Length; i++)
                if (char.IsLetterOrDigit(name[i])) sb.Append(name[i]);

            if (sb.Length == 0) return string.Empty;
            var s = sb.ToString();
            return s.EndsWith("Level", StringComparison.OrdinalIgnoreCase) ? s : s + "Level";
        }
    }
}
