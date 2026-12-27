using System;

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
    }

    /// <summary>How a slime reacts. The order is the strength.</summary>
    public enum CasinoReact { None = 0, Watch = 1, SmallWin = 2, BigWin = 3, Jackpot = 4, Loss = 5, BigLoss = 6 }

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
        public const float SmallWinSeconds = 2f;
        public const float BigWinSeconds = 4f;

        public static bool IsWin(CasinoReact r) => r == CasinoReact.SmallWin || r == CasinoReact.BigWin || r == CasinoReact.Jackpot;
        public static bool IsLoss(CasinoReact r) => r == CasinoReact.Loss || r == CasinoReact.BigLoss;

        /// <summary>The reaction to a result. Bet 0 or less means the bet is unknown: the win is sized by the payout alone.</summary>
        public static CasinoReact ForResult(int bet, int payout, bool jackpotFlag)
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
                    return ForResult(e.Bet, e.Payout, e.Jackpot);
                default:
                    return CasinoReact.None;
            }
        }

        /// <summary>How long the face or dance lasts, in seconds. The jackpot is the full dance.</summary>
        public static float Seconds(CasinoReact r)
        {
            switch (r)
            {
                case CasinoReact.Watch: return WatchSeconds;
                case CasinoReact.SmallWin: return SmallWinSeconds;
                case CasinoReact.BigWin: return BigWinSeconds;
                case CasinoReact.Jackpot: return SlimeDance.Seconds;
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

        /// <summary>A result beats a watch. A bigger result beats a smaller one of the same kind.</summary>
        public static bool Overrides(CasinoReact incoming, CasinoReact current)
            => incoming != CasinoReact.None && (current == CasinoReact.None || current == CasinoReact.Watch || incoming != CasinoReact.Watch);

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
        public static bool IsNearestGame(float distanceToEvent, float nearestActive, float meters)
            => distanceToEvent <= meters && (nearestActive < 0f || distanceToEvent <= nearestActive + 0.01f);
    }
}
