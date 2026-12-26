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

        public static string ListText(IEnumerable<SlimeRow> rows)
        {
            var list = rows.ToList();
            var sb = new StringBuilder("YOUR SLIMES\n\n");
            if (list.Count == 0) sb.Append("No slimes yet.\n\n");
            foreach (var r in list) sb.Append(RowText(r)).Append("\n\n");
            return sb.Append("Type slimes to read the field notes.\n\n").ToString();
        }

        public static string DetailText(SlimeRow r, string loreText) => RowText(r) + "\n\n" + loreText;
    }
}
