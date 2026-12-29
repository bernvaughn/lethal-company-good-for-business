using System;
using System.Linq;
using System.Text;
using GoodForBusiness.Core;

namespace GoodForBusiness.Logic
{
    /// <summary>What a typed <c>slime ...</c> line asks for. <see cref="Kind"/> is null for the Field Notes page.</summary>
    public readonly struct SlimeCommandResult
    {
        public SlimeCommandResult(SlimeType? kind) { Kind = kind; }
        public SlimeType? Kind { get; }
        public bool IsList => Kind == null;
    }

    /// <summary>
    /// Reads <c>slime &lt;kind&gt;</c> and <c>info slime &lt;kind&gt;</c>. Any other line is not ours (null),
    /// so the game and other mods keep their words.
    /// </summary>
    public static class SlimeCommand
    {
        public const string Word = "slime";

        /// <summary>The full command that opens an entry.</summary>
        public static string For(SlimeLoreEntry e) => Word + " " + e.Keyword;

        public static SlimeCommandResult? Parse(string? typed)
        {
            if (string.IsNullOrWhiteSpace(typed)) return null;
            var clean = new StringBuilder();
            foreach (var c in typed!.ToLowerInvariant())
                clean.Append(char.IsLetterOrDigit(c) || char.IsWhiteSpace(c) ? c : ' ');
            var words = clean.ToString().Split(new[] { ' ', '\t', '\n', '\r' }, StringSplitOptions.RemoveEmptyEntries).ToList();
            if (words.Count > 0 && words[0] == "info") words.RemoveAt(0);
            if (words.Count == 0 || words[0] != Word) return null;
            if (words.Count == 1) return new SlimeCommandResult(null);
            if (words[1] == "egg" || words[1] == "eggs") return null;
            var rest = words.Skip(1).ToList();
            var entry = SlimeLore.Find(rest[0]) ?? (rest.Count > 1 ? SlimeLore.Find(string.Concat(rest)) : null);
            return new SlimeCommandResult(entry?.Kind);
        }
    }
}
