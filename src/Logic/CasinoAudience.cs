using System;
using System.Collections.Generic;

namespace GoodForBusiness.Logic
{
    /// <summary>A game that a player plays now, as the audience sees it.</summary>
    public readonly struct AudienceGame
    {
        public readonly string Key;
        public readonly float X, Z;
        public AudienceGame(string key, float x, float z) { Key = key; X = x; Z = z; }
    }

    /// <summary>A grown Casino Slime that may be sent to a game.</summary>
    public readonly struct AudienceSlime
    {
        public readonly ulong Id;
        public readonly float X, Z;
        public AudienceSlime(ulong id, float x, float z) { Id = id; X = x; Z = z; }
    }

    /// <summary>
    /// Which Casino Slime watches which played game, and who counts as watching. Pure. A session is the time a player plays a game: it opens on
    /// a round event and ends after SessionIdleSeconds with no round.
    /// </summary>
    public static class CasinoAudience
    {
        /// <summary>A session with no round event for this long is over, and its slimes go back to touring.</summary>
        public const float SessionIdleSeconds = 20f;
        /// <summary>Most slimes sent to one game. A refused spot passes the slot to the next nearest slime.</summary>
        public const int MaxPerGame = 3;
        /// <summary>A slime this close to its game watches it at once, with no walk.</summary>
        public const float WatchAtOnceMeters = 4f;

        public static bool Expired(float now, float lastEvent) => now - lastEvent >= SessionIdleSeconds;

        /// <summary>The one rule for the pose, the result reaction and the lucky charm: sent to the game, or near it with a clear line.</summary>
        public static bool IsWatcher(bool assignedHere, float flatMeters, float watchMeters, bool clearLine)
            => assignedHere || (flatMeters <= watchMeters && clearLine);

        public static bool WatchesAtOnce(float flatMeters) => flatMeters <= WatchAtOnceMeters;

        private static float Dist(float ax, float az, float bx, float bz)
        {
            float dx = ax - bx, dz = az - bz;
            return (float)Math.Sqrt(dx * dx + dz * dz);
        }

        /// <summary>
        /// The game for each slime. An old assignment stays while its game is played and its spot was not refused. A game with nobody gets the
        /// nearest free slime first (one each), then the nearest free slimes fill up to MaxPerGame. A game with nobody may take a slime from a
        /// game that has two or more. Returns slime id to game key.
        /// </summary>
        public static Dictionary<ulong, string> Assign(IReadOnlyList<AudienceGame> games, IReadOnlyList<AudienceSlime> slimes,
            IReadOnlyDictionary<ulong, string> current, ISet<(ulong, string)> refused)
        {
            var result = new Dictionary<ulong, string>();
            var count = new Dictionary<string, int>();
            foreach (var g in games) count[g.Key] = 0;
            var gameAt = new Dictionary<string, AudienceGame>();
            foreach (var g in games) gameAt[g.Key] = g;
            foreach (var s in slimes)
                if (current.TryGetValue(s.Id, out var key) && count.ContainsKey(key) && !refused.Contains((s.Id, key)) && count[key] < MaxPerGame)
                { result[s.Id] = key; count[key]++; }
            // A game with nobody takes one slime from a game that has two or more.
            foreach (var g in games)
            {
                if (count[g.Key] > 0) continue;
                AudienceSlime? best = null; float bestD = float.MaxValue;
                foreach (var s in slimes)
                {
                    if (!result.TryGetValue(s.Id, out var at) || count[at] < 2 || refused.Contains((s.Id, g.Key))) continue;
                    float d = Dist(s.X, s.Z, g.X, g.Z);
                    if (d < bestD) { bestD = d; best = s; }
                }
                if (best.HasValue) { count[result[best.Value.Id]]--; result[best.Value.Id] = g.Key; count[g.Key]++; }
            }
            for (int pass = 0; pass < 2; pass++)
            {
                int cap = pass == 0 ? 1 : MaxPerGame;
                var pairs = new List<(float d, ulong id, string key)>();
                foreach (var s in slimes)
                {
                    if (result.ContainsKey(s.Id)) continue;
                    foreach (var g in games)
                        if (!refused.Contains((s.Id, g.Key))) pairs.Add((Dist(s.X, s.Z, g.X, g.Z), s.Id, g.Key));
                }
                pairs.Sort((a, b) => { int c = a.d.CompareTo(b.d); return c != 0 ? c : a.id.CompareTo(b.id); });
                foreach (var p in pairs)
                {
                    if (result.ContainsKey(p.id) || count[p.key] >= cap) continue;
                    result[p.id] = p.key; count[p.key]++;
                }
            }
            return result;
        }
    }
}
