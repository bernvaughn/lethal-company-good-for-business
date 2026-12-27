using System.Text.RegularExpressions;

namespace GoodForBusiness.Logic
{
    /// <summary>
    /// Reads the result text of Blackjack and Roulette: "Won ■X" and "Lost ■Y". Pure. The casino writes the square sign before the amount.
    /// Both numbers are 0 when the text has none.
    /// </summary>
    public static class CasinoResultText
    {
        private static readonly Regex WonRx = new Regex(@"Won\s*[■\$]?\s*(\d+)", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant);
        private static readonly Regex LostRx = new Regex(@"Lost\s*[■\$]?\s*(\d+)", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant);

        public static (int Won, int Lost) Parse(string? text)
        {
            if (string.IsNullOrEmpty(text)) return (0, 0);
            return (First(WonRx, text!), First(LostRx, text!));
        }

        /// <summary>True when the text has a Won or Lost amount at all.</summary>
        public static bool HasResult(string? text)
        {
            if (string.IsNullOrEmpty(text)) return false;
            return WonRx.IsMatch(text!) || LostRx.IsMatch(text!);
        }

        /// <summary>The payout for a bet: the bet back plus what was won, minus what was lost. Never below 0.</summary>
        public static int Payout(int bet, int won, int lost)
        {
            long p = (long)bet + won - lost;
            return p < 0 ? 0 : p > int.MaxValue ? int.MaxValue : (int)p;
        }

        private static int First(Regex rx, string text)
        {
            var m = rx.Match(text);
            if (!m.Success) return 0;
            return int.TryParse(m.Groups[1].Value, out int v) ? v : 0;
        }
    }
}
