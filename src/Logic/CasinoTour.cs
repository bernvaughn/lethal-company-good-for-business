using System;
using System.Collections.Generic;

namespace GoodForBusiness.Logic
{
    /// <summary>Picks the next game a Casino Slime visits when nobody plays. Pure.</summary>
    public static class CasinoTour
    {
        public const float DwellMinSeconds = 12f;
        public const float DwellMaxSeconds = 25f;
        /// <summary>The slime picks among this many of the nearest games.</summary>
        public const int Nearest = 3;

        public static float Dwell(double roll)
        {
            if (double.IsNaN(roll) || roll < 0) roll = 0;
            if (roll > 1) roll = 1;
            return DwellMinSeconds + (float)roll * (DwellMaxSeconds - DwellMinSeconds);
        }

        /// <summary>The index of the next game: never the last one (unless it is the only one), one of the nearest few at random. -1 for none.</summary>
        public static int Next(IReadOnlyList<(float x, float z)> games, int last, (float x, float z) from, Random rng)
        {
            if (games == null || games.Count == 0) return -1;
            if (games.Count == 1) return 0;
            var order = new List<int>();
            for (int i = 0; i < games.Count; i++) if (i != last) order.Add(i);
            order.Sort((a, b) => Dist(games[a], from).CompareTo(Dist(games[b], from)));
            int n = Math.Min(Nearest, order.Count);
            return order[rng.Next(n)];
        }

        /// <summary>Seconds to rest when no game can be reached. 20 to 30.</summary>
        public const float RestMinSeconds = 20f;
        public const float RestMaxSeconds = 30f;
        /// <summary>Seconds the slime has to reach a tour spot.</summary>
        public const float ReachSeconds = 20f;

        public static float Rest(double roll)
        {
            if (double.IsNaN(roll) || roll < 0) roll = 0;
            if (roll > 1) roll = 1;
            return RestMinSeconds + (float)roll * (RestMaxSeconds - RestMinSeconds);
        }

        private static float Dist((float x, float z) a, (float x, float z) b)
        {
            float dx = a.x - b.x, dz = a.z - b.z;
            return dx * dx + dz * dz;
        }
    }

    /// <summary>Why the last tour game ended.</summary>
    public enum TourEnd { None, DwellOver, NoFreeSpot, Stalled, NotReached, PlayerLeft }

    public static class TourEndText
    {
        public static string Of(TourEnd e)
        {
            switch (e)
            {
                case TourEnd.DwellOver: return "dwell over";
                case TourEnd.NoFreeSpot: return "no free spot";
                case TourEnd.Stalled: return "stalled";
                case TourEnd.NotReached: return "not reached in time";
                case TourEnd.PlayerLeft: return "player took over";
                default: return "start";
            }
        }
    }

    /// <summary>
    /// One round of the tour. A game that fails stays out of the round. When every game failed, the slime rests for 20 to 30 s,
    /// logs it once, and tries all games again. A player who starts a game ends the rest. Pure.
    /// </summary>
    public sealed class CasinoTourRound
    {
        private readonly List<(float x, float z)> _failed = new List<(float x, float z)>();
        private readonly List<string> _reasons = new List<string>();
        private float _restUntil;
        public bool Resting { get; private set; }
        public TourEnd LastEnd { get; private set; }
        /// <summary>True once after a rest ended: the runner clears its refused spots.</summary>
        public bool RetryDue { get; private set; }

        public bool TakeRetry() { bool r = RetryDue; RetryDue = false; return r; }

        public bool Failed((float x, float z) game)
        {
            foreach (var f in _failed) if (Math.Abs(f.x - game.x) < 1f && Math.Abs(f.z - game.z) < 1f) return true;
            return false;
        }

        public void Fail((float x, float z) game, TourEnd why)
        {
            LastEnd = why;
            if (Failed(game)) return;
            _failed.Add(game);
            _reasons.Add(TourEndText.Of(why));
        }

        /// <summary>The slime reached a spot: the round starts again.</summary>
        public void Reached() { _failed.Clear(); _reasons.Clear(); }

        public void DwellOver() { LastEnd = TourEnd.DwellOver; }

        public void PlayerStarted()
        {
            LastEnd = TourEnd.PlayerLeft;
            Resting = false;
            _failed.Clear(); _reasons.Clear();
        }

        public void Reset() { _failed.Clear(); _reasons.Clear(); Resting = false; RetryDue = false; LastEnd = TourEnd.None; }

        /// <summary>The index of the next game, or -1 while resting or with no game. line is set only on a real choice or when the rest starts.</summary>
        public int Choose(IReadOnlyList<(float x, float z)> games, int last, (float x, float z) from, float now, Random rng, out string? line, ISet<(float x, float z)>? claimed = null)
        {
            line = null;
            if (games == null || games.Count == 0) return -1;
            if (Resting)
            {
                if (now < _restUntil) return -1;
                Resting = false; RetryDue = true;
                _failed.Clear(); _reasons.Clear();
            }
            var free = new List<(float x, float z)>();
            var map = new List<int>();
            int freeLast = -1;
            var held = new List<int>();
            for (int i = 0; i < games.Count; i++)
            {
                if (Failed(games[i])) continue;
                if (claimed != null && claimed.Contains(games[i])) { held.Add(i); continue; }
                if (i == last) freeLast = free.Count;
                free.Add(games[i]); map.Add(i);
            }
            int skipped = held.Count;
            if (free.Count == 0)
            {
                skipped = 0;
                foreach (int i in held)
                {
                    if (i == last) freeLast = free.Count;
                    free.Add(games[i]); map.Add(i);
                }
            }
            if (free.Count == 0)
            {
                float rest = CasinoTour.Rest(rng.NextDouble());
                Resting = true;
                _restUntil = now + rest;
                line = $"touring: no game reachable ({_failed.Count} tried: {string.Join(", ", _reasons)}); resting at ({from.x:0.0}, {from.z:0.0}) facing the room, next try in {rest:0} s";
                return -1;
            }
            int pick = map[CasinoTour.Next(free, freeLast, from, rng)];
            line = $"touring: next game at ({games[pick].x:0.0}, {games[pick].z:0.0}) (last ended: {TourEndText.Of(LastEnd)}, skipped {skipped} claimed)";
            return pick;
        }
    }
}
