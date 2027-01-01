using System;
using GoodForBusiness.Core;

namespace GoodForBusiness.Logic
{
    /// <summary>Builds the scan tag sub-text of a slime. Pure, so a test can walk every kind and stage.</summary>
    public static class ScanLines
    {
        /// <summary>The longest line that fits the scan tag. "Lucky feeds start when grown" fitted in the play test of build 6616a3e.</summary>
        public const int MaxLineChars = 28;

        /// <param name="item">True for a baby held as an item: it shows the plain growth text.</param>
        /// <param name="cookLine">The Cooking Slime line, or empty. Only a grown creature shows it.</param>
        /// <param name="spitsChips">True when the chip range of this stage is above 0.</param>
        public static string Build(SlimeType kind, bool item, bool grown, int stage, int fed, int cost, int[] extra, int doorLimit,
            bool paysChips, bool eatsKeys, bool spitsChips, string cookLine)
        {
            bool plain = item || !grown;
            string text = plain
                ? Growth.ScanText(kind, fed, cost, grown)
                : SizeStages.ScanText(fed, stage, cost, extra, doorLimit);
            if (kind == SlimeType.Casino)
            {
                bool tooBig = !item && grown && SizeStages.IsTooBig(stage, doorLimit, SizeStages.MaxStage(extra));
                string line = CasinoRules.LuckyScanLine(grown, tooBig, paysChips, eatsKeys, spitsChips);
                if (line.Length > 0) text += "\n" + line;
            }
            if (!item && grown && kind == SlimeType.Cooking && !string.IsNullOrEmpty(cookLine)) text += "\n" + cookLine;
            return text;
        }
    }
}
