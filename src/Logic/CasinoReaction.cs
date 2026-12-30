
namespace GoodForBusiness.Logic
{
    /// <summary>What a game is doing. Start and Running are the same for the slime: it watches.</summary>
    public enum CasinoEventKind { Start = 0, Running = 1, Result = 2, End = 3 }

    /// <summary>One neutral event from any casino game. No game types, so a test can build one.</summary>
    public struct CasinoGameEvent
    {
        public string Game;
        public float X, Y, Z;
        /// <summary>The player's client id, or null when the game does not tell.</summary>
        public ulong? Player;
        public CasinoEventKind Kind;
        public int Bet;
        public int Payout;
        public bool Jackpot;
        /// <summary>The game itself says the player won.</summary>
        public bool Won;
        /// <summary>How far the game has gone (Mines: safe tiles so far).</summary>
        public int Step;
    }

    /// <summary>How a slime reacts. The order is the strength.</summary>
    public enum CasinoReact { None = 0, Watch = 1, SmallWin = 2, BigWin = 3, Jackpot = 4, Loss = 5, BigLoss = 6 }

    /// <summary>One slime that reacts, for the result log line.</summary>
    public readonly struct ReactingSlime
    {
        public readonly float Distance;
        public readonly bool Seen;
        public readonly bool Resting;
        public ReactingSlime(float distance, bool seen, bool resting) { Distance = distance; Seen = seen; Resting = resting; }
    }

    /// <summary>Pure rules: a game event becomes one reaction, how long it lasts and a small random delay.</summary>
    public static class CasinoReaction
    {
        public const float BigWinRatio = 3f;
        public const float JackpotRatio = 10f;
        public const int BigLossAmount = 100;
        public const int UnknownBigWin = 100;
        public const int UnknownJackpot = 500;
        public const float MaxDelaySeconds = 0.4f;
        public const float WatchSeconds = 2f;
        public const float ScaredSeconds = 3f;
        public const float BigLossSeconds = 6f;
        public const float SmallWinSeconds = 4f;
        public const float BigWinSeconds = 6f;
        public const float JackpotSeconds = 8f;

        /// <summary>"2 slime(s) react (4.2 m, 11.0 m seen)" or "0 slime(s) react". Seen: farther than WatchMeters, with a clear line. Rest: resting.</summary>
        public static string ReactLine(System.Collections.Generic.IReadOnlyList<ReactingSlime> slimes)
        {
            if (slimes == null || slimes.Count == 0) return "0 slime(s) react";
            var parts = new System.Collections.Generic.List<string>();
            foreach (var s in slimes)
                parts.Add(s.Distance.ToString("0.0", System.Globalization.CultureInfo.InvariantCulture) + " m" + (s.Seen ? " seen" : "") + (s.Resting ? " resting" : ""));
            return $"{slimes.Count} slime(s) react ({string.Join(", ", parts)})";
        }

        public static bool IsWin(CasinoReact r) => r == CasinoReact.SmallWin || r == CasinoReact.BigWin || r == CasinoReact.Jackpot;
        public static bool IsLoss(CasinoReact r) => r == CasinoReact.Loss || r == CasinoReact.BigLoss;

        /// <summary>The reaction to a result. Bet 0 or less means the bet is unknown: the win is sized by the payout alone.</summary>
        public static CasinoReact ForResult(int bet, int payout, bool jackpotFlag) => ForResult(bet, payout, jackpotFlag, false);

        /// <summary>A multiplier above 1 with a paid hand is a win. A Mines loss keeps its multiplier but pays 0.</summary>
        public static bool WonByMultiplier(double multiplier, int payout) => payout > 0 && multiplier > 1.0 + 1e-9;

        /// <summary>As above. A won flag lifts a payout equal to the bet (rounding) to a small win. A lower payout stays a loss.</summary>
        public static CasinoReact ForResult(int bet, int payout, bool jackpotFlag, bool wonFlag)
        {
            if (jackpotFlag && payout > 0) return CasinoReact.Jackpot;
            if (bet <= 0)
            {
                if (payout >= UnknownJackpot) return CasinoReact.Jackpot;
                if (payout >= UnknownBigWin) return CasinoReact.BigWin;
                return payout > 0 ? CasinoReact.SmallWin : CasinoReact.None;
            }
            if (payout > bet)
            {
                float ratio = payout / (float)bet;
                if (ratio >= JackpotRatio) return CasinoReact.Jackpot;
                if (ratio >= BigWinRatio) return CasinoReact.BigWin;
                return CasinoReact.SmallWin;
            }
            if (payout < bet)
                return (bet - payout >= BigLossAmount || (bet >= BigLossAmount && payout <= 0)) ? CasinoReact.BigLoss : CasinoReact.Loss;
            if (wonFlag && payout > 0) return CasinoReact.SmallWin;
            return CasinoReact.None; // a tie or a refund
        }

        public static CasinoReact Decide(CasinoGameEvent e)
        {
            switch (e.Kind)
            {
                case CasinoEventKind.Start:
                case CasinoEventKind.Running:
                    return CasinoReact.Watch;
                case CasinoEventKind.Result:
                    return ForResult(e.Bet, e.Payout, e.Jackpot, e.Won);
                default:
                    return CasinoReact.None;
            }
        }

        /// <summary>How long the face or dance lasts, in seconds. </summary>
        public static float Seconds(CasinoReact r)
        {
            switch (r)
            {
                case CasinoReact.Watch: return WatchSeconds;
                case CasinoReact.SmallWin: return SmallWinSeconds;
                case CasinoReact.BigWin: return BigWinSeconds;
                case CasinoReact.Jackpot: return JackpotSeconds;
                case CasinoReact.Loss: return ScaredSeconds;
                case CasinoReact.BigLoss: return BigLossSeconds;
                default: return 0f;
            }
        }

        /// <summary>The chime level for a reaction: 0 none, 1 small, 2 big, 3 jackpot.</summary>
        public static int ChimeLevel(CasinoReact r)
        {
            switch (r)
            {
                case CasinoReact.SmallWin: return 1;
                case CasinoReact.BigWin: return 2;
                case CasinoReact.Jackpot: return 3;
                default: return 0;
            }
        }

        /// <summary>A random delay of 0 to 0.4 s for one slime. The roll is 0..1.</summary>
        public static float Delay(double roll)
        {
            if (double.IsNaN(roll) || roll < 0) roll = 0;
            if (roll > 1) roll = 1;
            return (float)(roll * MaxDelaySeconds);
        }

        /// <summary>
        /// True when the event is the one this slime reacts to: it is within range, and no other active game is nearer.
        /// Distances are in metres. NearestActive is the distance to the nearest active game, or a negative number when unknown.
        /// </summary>
        public static bool IsNearestGame(float distanceToEvent, float nearestActive, float meters) => IsNearestGame(distanceToEvent, nearestActive, meters, false);

        /// <summary>As above. A slime whose visit watches this very game (a sight spot too far for WatchMeters) reacts at any distance.</summary>
        public static bool IsNearestGame(float distanceToEvent, float nearestActive, float meters, bool watched)
            => IsNearestGame(distanceToEvent, nearestActive, meters, watched, false);

        /// <summary>As above. A slime inside the casino that sees the game or the playing player reacts at any distance, unless a nearer game runs.</summary>
        public static bool IsNearestGame(float distanceToEvent, float nearestActive, float meters, bool watched, bool seen)
        {
            bool nearest = nearestActive < 0f || distanceToEvent <= nearestActive + 0.01f;
            return watched || ((distanceToEvent <= meters || seen) && nearest);
        }
    }
}
