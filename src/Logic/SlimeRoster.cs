using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Text;
using GoodForBusiness.Core;

namespace GoodForBusiness.Logic
{
    public enum SlimePlace { Ship, Deck, Outside, Facility, Away }

    /// <summary>One slime on the roster page. Plain data, filled from synced state on every peer.</summary>
    public sealed class SlimeRow
    {
        public SlimeType Kind { get; set; }
        public bool Grown { get; set; }
        public bool TooBig { get; set; }
        public int Stage { get; set; }
        public int MaxStage { get; set; } = 3;
        public float Health { get; set; }
        public int MaxHealth { get; set; }
        public int Fed { get; set; }
        /// <summary>The fed total for the next size. For a baby it is the growth cost. At the top size it is the top threshold.</summary>
        public long FedGoal { get; set; }
        public SlimePlace Place { get; set; }
    }

    /// <summary>The text of the <c>slimes list</c> page. Pure: no game types.</summary>
    public static class SlimeRoster
    {
        public const string Command = "slimes list";
        public const int BarWidth = 10;
        public const int MaxLine = 50;

        public static string StageWord(SlimeRow r) => !r.Grown ? "baby" : r.TooBig ? "too big" : "grown";

        public static string PlaceWord(SlimePlace p)
        {
            switch (p)
            {
                case SlimePlace.Ship: return "ship";
                case SlimePlace.Deck: return "deck";
                case SlimePlace.Facility: return "facility";
                case SlimePlace.Away: return "away";
                default: return "outside";
            }
        }

        public static string NameOf(SlimeType kind)
        {
            var entry = SlimeLore.ForKind(kind);
            if (entry == null) return kind + " Slime";
            var words = entry.Title.ToLowerInvariant().Split(' ');
            return string.Join(" ", words.Select(w => w.Length == 0 ? w : char.ToUpperInvariant(w[0]) + w.Substring(1)));
        }

        public static string SizeText(SlimeRow r)
            => "size " + (r.Grown ? Math.Max(0, r.Stage) + 1 : 0).ToString(CultureInfo.InvariantCulture)
               + " of " + (Math.Max(0, r.MaxStage) + 1).ToString(CultureInfo.InvariantCulture);

        public static string HealthBar(float hp, int max, int width = BarWidth)
        {
            if (max <= 0) return "health -";
            float clamped = Math.Max(0f, Math.Min(hp, max));
            int fill = (int)Math.Round(clamped / max * width, MidpointRounding.AwayFromZero);
            if (clamped > 0f && fill == 0) fill = 1;
            fill = Math.Max(0, Math.Min(width, fill));
            return "health [" + new string('#', fill) + new string('-', width - fill) + "] "
                   + ((int)Math.Round(clamped, MidpointRounding.AwayFromZero)).ToString(CultureInfo.InvariantCulture)
                   + "/" + max.ToString(CultureInfo.InvariantCulture);
        }

        public static string FedText(SlimeRow r)
        {
            string s = "fed " + r.Fed.ToString(CultureInfo.InvariantCulture) + " / " + r.FedGoal.ToString(CultureInfo.InvariantCulture);
            return r.Grown && r.Stage >= r.MaxStage ? s + " (full)" : s;
        }

        /// <summary>Three short lines, each under <see cref="MaxLine"/> characters.</summary>
        public static string[] RowLines(SlimeRow r) => new[]
        {
            NameOf(r.Kind) + " - " + StageWord(r) + " - " + PlaceWord(r.Place),
            "  " + SizeText(r) + ", " + FedText(r),
            "  " + HealthBar(r.Health, r.Grown ? r.MaxHealth : 0),
        };

        public static string RowText(SlimeRow r) => string.Join("\n", RowLines(r));

        /// <summary>Slimes per page. Each row is 3 lines, so 4 rows plus the header fit the terminal.</summary>
        public const int PageSize = 4;

        public static int PageCount(int count) => Math.Max(1, (count + PageSize - 1) / PageSize);

        /// <summary>Puts a 1-based page number into 1..PageCount.</summary>
        public static int ClampPage(int page, int count) => Math.Max(1, Math.Min(page, PageCount(count)));

        /// <summary>Splits rows into pages of <see cref="PageSize"/>, in the input order. No rows gives one empty page.</summary>
        public static List<T[]> Paginate<T>(IReadOnlyList<T> rows)
        {
            var pages = new List<T[]>();
            int n = PageCount(rows.Count);
            for (int i = 0; i < n; i++)
            {
                int start = i * PageSize;
                int len = Math.Max(0, Math.Min(PageSize, rows.Count - start));
                var page = new T[len];
                for (int j = 0; j < len; j++) page[j] = rows[start + j];
                pages.Add(page);
            }
            return pages;
        }

        public static string PageHeader(int page, int count)
        {
            if (count <= 0) return "No slimes yet.";
            return count.ToString(CultureInfo.InvariantCulture) + (count == 1 ? " slime" : " slimes")
                   + " - page " + ClampPage(page, count).ToString(CultureInfo.InvariantCulture)
                   + " of " + PageCount(count).ToString(CultureInfo.InvariantCulture);
        }

        /// <summary>Reads "slimes list" (page 1) or "slimes list N". Anything else gives null.</summary>
        public static int? ParsePage(string? typed)
        {
            if (typed == null) return null;
            var words = typed.Split(new[] { ' ', '\t', '\n', '\r' }, StringSplitOptions.RemoveEmptyEntries);
            if (words.Length < 2 || words.Length > 3) return null;
            if (!words[0].Equals("slimes", StringComparison.OrdinalIgnoreCase) || !words[1].Equals("list", StringComparison.OrdinalIgnoreCase)) return null;
            if (words.Length == 2) return 1;
            if (int.TryParse(words[2], NumberStyles.None, CultureInfo.InvariantCulture, out int n) && n >= 1) return n;
            return null;
        }

        public static string ListText(IEnumerable<SlimeRow> rows, int page = 1)
        {
            var list = rows.ToList();
            page = ClampPage(page, list.Count);
            var sb = new StringBuilder("YOUR SLIMES\n").Append(PageHeader(page, list.Count)).Append("\n\n");
            foreach (var r in list.Skip((page - 1) * PageSize).Take(PageSize)) sb.Append(RowText(r)).Append("\n\n");
            int pages = PageCount(list.Count);
            if (page < pages) sb.Append("Type slimes list ").Append(page + 1).Append(" for the next page.\n");
            if (page > 1) sb.Append("Type slimes list ").Append(page - 1).Append(" for the previous page.\n");
            return sb.Append("Type slimes to read the field notes.\n\n").ToString();
        }

        public static string DetailText(SlimeRow r, string loreText) => RowText(r) + "\n\n" + loreText;
    }
}
