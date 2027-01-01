using System.Collections.Generic;
using System.Text;
using GoodForBusiness.Compat;
using GoodForBusiness.Core;
using GoodForBusiness.Logic;
using UnityEngine;

namespace GoodForBusiness.Slimes
{
    /// <summary>A player plays a game. It opens on a round event and ends CasinoAudience.SessionIdleSeconds after the last one.</summary>
    internal sealed class CasinoSession
    {
        public string Key = "";
        public string Game = "";
        public Vector3 Pos;
        public ulong? Player;
        public float LastEvent;
        /// <summary>The result of the latest round came in.</summary>
        public bool Ended;
        public int Step;
    }

    /// <summary>
    /// Host only. Keeps the play sessions, sends grown Casino Slimes to them and says which slimes watch which game. One rule (CasinoAudience.IsWatcher)
    /// serves the pose, the result reaction and the lucky charm. It runs on a round start and on the 0.6 s watch tick, never per frame.
    /// </summary>
    internal static class CasinoAudienceHost
    {
        private static readonly Dictionary<string, CasinoSession> Sessions = new Dictionary<string, CasinoSession>();
        private static Dictionary<ulong, string> _assigned = new Dictionary<ulong, string>();
        private static Dictionary<ulong, string> _watchers = new Dictionary<ulong, string>();
        private static readonly HashSet<(ulong, string)> Refused = new HashSet<(ulong, string)>();
        private static readonly Dictionary<ulong, string> Posing = new Dictionary<ulong, string>();
        private static string _audienceLine = "";

        public static void Reset()
        {
            Sessions.Clear(); Refused.Clear(); Posing.Clear();
            _assigned = new Dictionary<ulong, string>(); _watchers = new Dictionary<ulong, string>(); _audienceLine = "";
        }

        public static bool Any => Sessions.Count > 0;

        public static bool Eligible(SlimeNetworkSync s)
            => s != null && s.IsSpawned && s.IsServer && s.SlimeKind == SlimeType.Casino && !(s.Goo != null && s.Goo.isEnemyDead);

        private static bool Assignable(SlimeNetworkSync s)
            => s.Grown.Value && !s.IsHeldAny && s.Goo != null && !s.Goo.IsTooBig && s.Goo.Casino != null && s.Goo.Casino.Active && CasinoWatch.Inside(s.transform.position);

        /// <summary>A game event from a reader. Opens or refreshes the session. A new round sends the slimes at once.</summary>
        public static void Note(string key, CasinoGameEvent e, Vector3 pos, ulong? player, bool newRound)
        {
            if (!Sessions.TryGetValue(key, out var s)) Sessions[key] = s = new CasinoSession { Key = key };
            s.Game = e.Game;
            s.Pos = pos;
            s.Player = player ?? s.Player;
            s.LastEvent = Time.time;
            s.Step = e.Step;
            if (e.Kind == CasinoEventKind.Start || e.Kind == CasinoEventKind.Running) s.Ended = false;
            else if (e.Kind == CasinoEventKind.Result) s.Ended = true;
            if (!newRound) return;
            Refresh(Time.time);
            if (ModLog.DebugOn)
            {
                var sb = new StringBuilder();
                int n = 0;
                foreach (var kv in _watchers)
                {
                    if (kv.Value != key) continue;
                    var slime = Find(kv.Key);
                    if (slime == null) continue;
                    float d = Flat(slime.transform.position, s.Pos);
                    if (n++ > 0) sb.Append(", ");
                    sb.Append($"#{kv.Key} {d:0} m ({(_assigned.ContainsKey(kv.Key) ? "assigned" : "near+sight")})");
                }
                ModLog.Debug($"Casino round start: {e.Game} at ({pos.x:0.0}, {pos.z:0.0}), player {PlayerName(s.Player)}; posing {n} slime(s){(n > 0 ? ": " + sb : "")}.");
            }
        }

        private static string PlayerName(ulong? id)
        {
            var round = StartOfRound.Instance;
            if (id.HasValue && round != null && round.allPlayerScripts != null)
                foreach (var p in round.allPlayerScripts) if (p != null && p.actualClientId == id.Value) return p.playerUsername;
            return "unknown";
        }

        private static SlimeNetworkSync? Find(ulong id)
        {
            foreach (var s in SlimeNetworkSync.All) if (s != null && s.NetworkObjectId == id) return s;
            return null;
        }

        private static float Flat(Vector3 a, Vector3 b)
        {
            float dx = a.x - b.x, dz = a.z - b.z;
            return Mathf.Sqrt(dx * dx + dz * dz);
        }

        /// <summary>The session of a game by name. Null when none is open.</summary>
        public static CasinoSession? SessionOf(string game)
        {
            foreach (var s in Sessions.Values) if (s.Game == game) return s;
            return null;
        }

        /// <summary>The session this slime was sent to. Null when it tours.</summary>
        public static CasinoSession? AssignedTo(ulong slimeId)
            => _assigned.TryGetValue(slimeId, out var key) && Sessions.TryGetValue(key, out var s) ? s : null;

        /// <summary>The session this slime watches now: sent there, or near it with a clear line while it runs.</summary>
        public static CasinoSession? WatchedBy(ulong slimeId)
            => _watchers.TryGetValue(slimeId, out var key) && Sessions.TryGetValue(key, out var s) ? s : null;

        public static bool Watches(ulong slimeId, CasinoSession session) => _watchers.TryGetValue(slimeId, out var key) && key == session.Key;

        /// <summary>A watcher that is not sent to a running game holds where it stands until the round ends. Returns that game.</summary>
        public static CasinoSession? PausedFor(ulong slimeId)
        {
            var s = WatchedBy(slimeId);
            return s != null && CasinoWatch.IsActive(s.Key) && !_assigned.ContainsKey(slimeId) ? s : null;
        }

        /// <summary>The slime could not take a spot at its game. The next nearest slime takes the slot.</summary>
        public static void Refuse(ulong slimeId, string key)
        {
            Refused.Add((slimeId, key));
            _assigned.Remove(slimeId);
        }

        /// <summary>Ends old sessions, sends the free slimes to the played games and works out who watches what.</summary>
        public static void Refresh(float now)
        {
            List<string>? gone = null;
            foreach (var kv in Sessions)
                if (CasinoAudience.Expired(now, kv.Value.LastEvent) && !CasinoWatch.IsActive(kv.Key)) (gone ??= new List<string>()).Add(kv.Key);
            if (gone != null)
                foreach (var k in gone)
                {
                    if (ModLog.DebugOn) ModLog.Debug($"Casino session at {Sessions[k].Game} ended: no round for {CasinoAudience.SessionIdleSeconds:0} s.");
                    Sessions.Remove(k);
                    Refused.RemoveWhere(r => r.Item2 == k);
                }
            if (Sessions.Count == 0) { _assigned.Clear(); _watchers.Clear(); _audienceLine = ""; return; }
            var games = new List<AudienceGame>();
            foreach (var s in Sessions.Values) games.Add(new AudienceGame(s.Key, s.Pos.x, s.Pos.z));
            var slimes = new List<AudienceSlime>();
            var all = new List<SlimeNetworkSync>();
            foreach (var s in SlimeNetworkSync.All)
            {
                if (!Eligible(s)) continue;
                all.Add(s);
                if (Assignable(s)) slimes.Add(new AudienceSlime(s.NetworkObjectId, s.transform.position.x, s.transform.position.z));
            }
            _assigned = CasinoAudience.Assign(games, slimes, _assigned, Refused);
            LogAudience(all);
            float meters = GoodForBusinessPlugin.ModConfig.CasinoWatchMeters.Value;
            var watchers = new Dictionary<ulong, string>();
            foreach (var s in all)
            {
                ulong id = s.NetworkObjectId;
                if (_assigned.TryGetValue(id, out var key)) { watchers[id] = key; continue; }
                if (s.IsHeldAny) continue;
                CasinoSession? best = null;
                float bestD = float.MaxValue;
                foreach (var g in Sessions.Values)
                {
                    if (!Playing(g)) continue;
                    float d = Vector3.Distance(s.transform.position, g.Pos);
                    if (d <= meters && d < bestD && SeesEvent(s.transform.position, g.Pos, g.Player)) { best = g; bestD = d; }
                }
                if (best != null) watchers[id] = best.Key;
            }
            _watchers = watchers;
        }

        private static void LogAudience(List<SlimeNetworkSync> all)
        {
            if (!ModLog.DebugOn) return;
            var parts = new List<string>();
            foreach (var g in Sessions.Values)
            {
                var sb = new StringBuilder();
                int n = 0;
                foreach (var s in all)
                {
                    if (!_assigned.TryGetValue(s.NetworkObjectId, out var key) || key != g.Key) continue;
                    float d = Flat(s.transform.position, g.Pos);
                    if (n++ > 0) sb.Append(", ");
                    sb.Append($"#{s.NetworkObjectId} ({d:0} m, {(CasinoAudience.WatchesAtOnce(d) ? "at once" : "walk")})");
                }
                parts.Add($"{g.Game} gets {(n > 0 ? sb.ToString() : "nobody")}, full {n}/{CasinoAudience.MaxPerGame}");
            }
            string line = "Casino audience: " + string.Join("; ", parts);
            if (line == _audienceLine) return;
            _audienceLine = line;
            ModLog.Debug(line + ".");
        }

        /// <summary>The watch tick. Refreshes the audience, sends the pose to the watchers of every running game and logs each pose that ended.</summary>
        public static void Tick(float now, bool reactOn)
        {
            if (Sessions.Count == 0 && Posing.Count == 0) return;
            if (!reactOn) { Sessions.Clear(); Refused.Clear(); _assigned.Clear(); _watchers.Clear(); Posing.Clear(); return; }
            Refresh(now);
            var current = new Dictionary<ulong, string>();
            foreach (var kv in _watchers)
            {
                if (!Sessions.TryGetValue(kv.Value, out var g) || !CasinoWatch.IsActive(g.Key)) continue;
                var s = Find(kv.Key);
                if (s == null) continue;
                current[kv.Key] = g.Key;
                s.HostCasinoReact(CasinoReact.Watch, g.Pos, 0f, g.Step);
            }
            if (Posing.Count > 0)
            {
                List<ulong>? ended = null;
                foreach (var kv in Posing) if (!current.ContainsKey(kv.Key)) (ended ??= new List<ulong>()).Add(kv.Key);
                if (ended != null)
                    foreach (var id in ended)
                    {
                        if (ModLog.DebugOn) ModLog.Debug($"Casino Slime #{id} pose end at {GameOf(Posing[id])}: {EndReason(id, Posing[id])}.");
                        Posing.Remove(id);
                    }
            }
            foreach (var kv in current) Posing[kv.Key] = kv.Value;
        }

        /// <summary>A round runs, or its event came a moment ago (a second result of the same round still counts).</summary>
        private static bool Playing(CasinoSession g) => CasinoWatch.IsActive(g.Key) || Time.time - g.LastEvent < 2f;

        private static string GameOf(string key) => Sessions.TryGetValue(key, out var s) ? s.Game : key;

        private static string EndReason(ulong id, string key)
        {
            if (!Sessions.TryGetValue(key, out var g)) return "session over";
            if (!CasinoWatch.IsActive(key)) return g.Ended ? "result" : "round expired";
            var s = Find(id);
            if (s == null || s.IsHeldAny) return "picked up";
            return Flat(s.transform.position, g.Pos) > GoodForBusinessPlugin.ModConfig.CasinoWatchMeters.Value ? "out of range" : "no clear line";
        }

        /// <summary>True when a slime inside the casino has a clear line from its top to the game or to the playing player.</summary>
        private static bool SeesEvent(Vector3 slime, Vector3 game, ulong? player)
        {
            if (!CasinoWatch.Inside(slime)) return false;
            var from = slime + Vector3.up * 1.2f;
            if (Clear(from, game + Vector3.up * 1.2f)) return true;
            if (player.HasValue)
                foreach (var p in CasinoWatch.PlayersInside())
                    if (p.actualClientId == player.Value && Clear(from, p.transform.position + Vector3.up * 1.5f)) return true;
            return false;
        }

        private static bool Clear(Vector3 a, Vector3 b)
            => !Physics.Linecast(a, b, out var hit, ~0, QueryTriggerInteraction.Ignore) || hit.collider == null || hit.collider.GetComponentInParent<SlimeNetworkSync>() != null;
    }
}
