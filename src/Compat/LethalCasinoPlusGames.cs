using System;
using System.Collections;
using System.Collections.Generic;
using System.Reflection;
using GoodForBusiness.Logic;
using UnityEngine;

namespace GoodForBusiness.Compat
{
    /// <summary>
    /// The machines of Lethal Casino Plus (LittleMarkoG.LethalCasinoPlus). It has no patches. The Plus host runs all the logic and sends a
    /// Snapshot (Plugin.Instance.State) every 0.2 s. The host reads that and compares it with the last one: a new round is a start, a round
    /// that ended is a result. All by reflection. A member that is missing is logged once and that game stops reacting.
    /// Plus machine ids: 0 Mines, 1 Crash, 2 HiLo, 3 Towers, 4 Plinko, 5 Dice, 6 Coin Flip, 8 Death Roulette, 11 Fortune Wheel,
    /// 12 Key Master, 13 Cyclone, 14 Claw, 15 Coin Pusher, 16 Stacker, 17 Dance. 9 Jukebox and 10 TV have no win or loss.
    /// </summary>
    internal static class LethalCasinoPlusGames
    {
        public const string Guid = "LittleMarkoG.LethalCasinoPlus";
        private const string PluginType = "LethalCasinoPlus.Plugin";
        private const float PollSeconds = 0.2f;

        private static readonly string[] Names =
        {
            "Plus Mines", "Plus Crash", "Plus HiLo", "Plus Towers", "Plus Plinko", "Plus Dice", "Plus Coin Flip", "", "Plus Death Roulette",
            "", "", "Plus Fortune Wheel", "Plus Key Master", "Plus Cyclone", "Plus Claw", "Plus Coin Pusher", "Plus Stacker", "Plus Dance",
        };

        private sealed class Round
        {
            public long Id = long.MinValue;
            public bool Active;
            public int Stake;
            public bool Reported;
            public readonly PlusTableRound Flow = new PlusTableRound();
        }

        private static readonly Dictionary<int, Round> Rounds = new Dictionary<int, Round>();
        private static readonly Dictionary<string, long> LastSound = new Dictionary<string, long>();
        private static readonly Dictionary<(Type, string), FieldInfo?> Cache = new Dictionary<(Type, string), FieldInfo?>();
        private static Type? _plugin;
        private static FieldInfo? _instance, _state, _world, _machines;
        private static bool _first = true;
        private static float _next;
        private static long _pusherDrops = -1;
        private static bool _looked;

        internal static readonly GoodForBusiness.Logic.SoftMods.SoftLink Link = SoftMods.For(GoodForBusiness.Logic.SoftMods.ModSpecs.CasinoPlus);
        public static bool Loaded => Link.Ready;

        public static void Reset()
        {
            Rounds.Clear();
            LastSound.Clear();
            _first = true;
            _pusherDrops = -1;
        }

        // ---- Reading ----

        private static object? Get(object? o, string game, string name, bool critical = true)
        {
            if (o == null) return null;
            var t = o.GetType();
            if (!Cache.TryGetValue((t, name), out var f))
            {
                f = t.GetField(name, Reflect.All);
                Cache[(t, name)] = f;
            }
            if (f == null)
            {
                if (critical) CasinoWatch.Missing(game, name); else CasinoWatch.Soft(game, name);
                return null;
            }
            return f.GetValue(o);
        }

        private static int Int(object? o, string game, string name) => Get(o, game, name) is IConvertible c ? Convert.ToInt32(c) : 0;
        private static long Long(object? o, string game, string name) => Get(o, game, name) is IConvertible c ? Convert.ToInt64(c) : 0L;
        private static bool Bool(object? o, string game, string name) => Get(o, game, name) is bool b && b;
        private static ulong? Owner(object? o, string game)
        {
            var v = Get(o, game, "Owner", false);
            if (v is ulong u && u != ulong.MaxValue) return u;
            return null;
        }

        private static bool Resolve()
        {
            if (_looked) return _plugin != null;
            _looked = true;
            try
            {
                _plugin = Link.TypeOf(PluginType);
                if (_plugin == null) { CasinoWatch.Missing("Casino Plus", "type " + PluginType); return false; }
                _instance = _plugin.GetField("Instance", Reflect.All);
                _state = _plugin.GetField("State", Reflect.All);
                _world = _plugin.GetField("World", Reflect.All);
                if (_instance == null) CasinoWatch.Missing("Casino Plus", "Plugin.Instance");
                if (_state == null) CasinoWatch.Missing("Casino Plus", "Plugin.State");
                if (_instance == null || _state == null) _plugin = null;
            }
            catch (Exception e)
            {
                CasinoWatch.Missing("Casino Plus", e.GetType().Name);
                _plugin = null;
            }
            return _plugin != null;
        }

        internal static int ReadableGames()
        {
            if (!Resolve()) return 0;
            var instance = _instance!.GetValue(null);
            var snapshot = instance != null ? _state!.GetValue(instance) : null;
            if (snapshot == null) return 0;
            int count = 0;
            foreach (var name in new[] { "Tables", "Crash", "Wheel", "Arcades", "DeathRoulette", "Pusher" })
                if (Reflect.Get(snapshot, name) != null) count++;
            return count;
        }

        private static Transform? Machine(int id)
        {
            try
            {
                var inst = _instance?.GetValue(null);
                var world = _world != null ? _world.GetValue(inst) : null;
                if (world == null) return null;
                _machines ??= world.GetType().GetField("Machines", Reflect.All);
                if (_machines == null) { CasinoWatch.Missing("Casino Plus", "CasinoWorld.Machines"); return null; }
                return _machines.GetValue(world) is Transform[] arr && id >= 0 && id < arr.Length ? arr[id] : null;
            }
            catch (Exception e) { Link.Fail("reading the hall failed (" + e.GetType().Name + ": " + e.Message + ")"); return null; }
        }

        /// <summary>
        /// Where a machine stands. Plus 1.8.34 builds Death Roulette (id 8) as a container "Russian roulette room and dark passage" at local
        /// zero of the hall root, so its transform is the hall origin. The table is at hall-local (7.3, -1.6, 27.05).
        /// </summary>
        private static readonly Vector3 DeathRouletteLocal = new Vector3(7.3f, -1.6f, 27.05f);

        /// <summary>
        /// Where a slime watches Death Roulette from: the hall in front of the doorway, never inside the dark room. The room has no roof
        /// that CasinoWatch.Inside accepts, so touring skipped it (play test: 35 picks, none the roulette). Hall-local, Plus 1.8.34.
        /// </summary>
        private static readonly Vector3 DeathRouletteWatchLocal = new Vector3(7.18f, -1.6f, 19.13f);

        private static Vector3? Anchor(int id)
        {
            var t = Machine(id);
            if (t == null) return null;
            return id == 8 ? t.TransformPoint(DeathRouletteLocal) : t.position;
        }

        private static (float, float, float)? Tup(Vector3? v) => v.HasValue ? (v.Value.x, v.Value.y, v.Value.z) : ((float, float, float)?)null;

        private static (float, float, float)? HallRoot()
        {
            try
            {
                var inst = _instance?.GetValue(null);
                var world = _world != null ? _world.GetValue(inst) : null;
                if (world == null) return null;
                var f = world.GetType().GetField("Root", Reflect.All);
                var v = f?.GetValue(world);
                var tr = v as Transform ?? (v as Component)?.transform ?? (v as GameObject)?.transform;
                return tr != null ? Tup(tr.position) : null;
            }
            catch (Exception e) { Link.Fail("reading the hall failed (" + e.GetType().Name + ": " + e.Message + ")"); return null; }
        }

        private static Vector3? PlayerPos(ulong? owner)
        {
            var round = StartOfRound.Instance;
            if (owner == null || round == null || round.allPlayerScripts == null) return null;
            foreach (var p in round.allPlayerScripts)
                if (p != null && p.isPlayerControlled && p.actualClientId == owner.Value) return p.transform.position;
            return null;
        }

        public static void CollectGames(List<CasinoGame> into)
        {
            if (!Loaded || !Resolve()) return;
            var hall = HallRoot();
            var ids = new List<int>();
            var games = new List<(string, (float, float, float)?)>();
            for (int id = 0; id < Names.Length; id++)
            {
                if (Names[id].Length == 0) continue;
                ids.Add(id);
                games.Add((Names[id], Tup(Anchor(id))));
            }
            var kept = CasinoPlace.Spots(games, hall, out var dropped);
            foreach (int i in kept)
            {
                int id = ids[i];
                var root = Machine(id);
                if (id == 8 && root != null)
                    into.Add(new CasinoGame { Name = Names[id], Pos = root.TransformPoint(DeathRouletteWatchLocal), Root = root, Watch = true });
                else into.Add(new CasinoGame { Name = Names[id], Pos = Anchor(id)!.Value, Root = root });
            }
            foreach (var name in dropped)
                if (CasinoWatch.Members.ShouldLog(name, "tour position")) ModLog.Info("Casino game " + name + ": no machine position, not a tour target.");
        }

        private static void Emit(int id, CasinoEventKind kind, ulong? player, int bet = 0, int payout = 0, bool jackpot = false, bool won = false, int step = 0)
        {
            var pick = CasinoPlace.Pick(Tup(Anchor(id)), HallRoot(), Tup(PlayerPos(player)));
            if (pick.Source != CasinoPlaceSource.Machine && CasinoWatch.Members.ShouldLog(Names[id], "position"))
                ModLog.Warn("Casino game " + Names[id] + (pick.Source == CasinoPlaceSource.Player
                    ? ": no machine position, the slime reacts at the player."
                    : ": no machine and no player position, the event is skipped."));
            if (pick.Source == CasinoPlaceSource.None) return;
            var p = pick.Pos;
            CasinoWatch.Report("plus:" + id, new CasinoGameEvent
            {
                Game = Names[id], X = p.x, Y = p.y, Z = p.z, Kind = kind, Player = player, Bet = bet, Payout = payout, Jackpot = jackpot, Won = won, Step = step,
            });
        }

        // ---- The poll ----

        public static void Poll(float now)
        {
            if (now < _next || !Loaded || !GoodForBusinessPlugin.ModConfig.CasinoReactToGames.Value || !Resolve()) return;
            _next = now + PollSeconds;
            try
            {
                var inst = _instance!.GetValue(null);
                var snap = inst != null ? _state!.GetValue(inst) : null;
                if (snap == null) return;
                string g = "Casino Plus";
                ReadTables(snap);
                ReadCrash(snap);
                ReadWheel(snap);
                ReadArcades(snap);
                ReadDeathRoulette(snap);
                ReadPusher(snap);
                ReadSounds(snap);
                _first = false;
                _ = g;
            }
            catch (Exception e)
            {
                CasinoWatch.Missing("Casino Plus", "snapshot (" + e.GetType().Name + ")");
                Link.Fail("reading the snapshot failed (" + e.GetType().Name + ": " + e.Message + ")");
            }
        }

        private static Round R(int id)
        {
            if (!Rounds.TryGetValue(id, out var r)) Rounds[id] = r = new Round();
            return r;
        }

        private static double SoftDouble(object? o, string game, string name) => Get(o, game, name, false) is IConvertible c ? Convert.ToDouble(c) : 0.0;
        private static int SoftInt(object? o, string game, string name) => Get(o, game, name, false) is IConvertible c ? Convert.ToInt32(c) : 0;

        private static bool Usable(string game) => !CasinoWatch.Members.IsBroken(game);

        private static void ReadTables(object snap)
        {
            if (!(Get(snap, "Plus tables", "Tables") is IEnumerable tables)) return;
            foreach (var t in tables)
            {
                if (t == null) continue;
                int id = Int(t, "Plus tables", "Game");
                if (id < 0 || id >= Names.Length || Names[id].Length == 0 || id == 1 || id == 8) continue;
                string game = Names[id];
                if (!Usable(game)) continue;
                var hand = Get(t, game, "Hand");
                if (hand == null) continue;
                bool active = Bool(hand, game, "Active");
                long round = Long(hand, game, "RoundId");
                int stake = Int(hand, game, "Stake");
                var r = R(id);
                var owner = Owner(t, game);
                if (stake > 0) r.Stake = stake;
                // Dice, Plinko and Coin Flip finish inside the start call: the poll never sees Active. BusyUntil marks the roll.
                double busy = SoftDouble(t, game, "BusyUntil");
                double serverTime = Get(snap, game, "ServerTime") is double st ? st : 0.0;
                var ev = r.Flow.Update(_first, round, active, stake, busy, serverTime);
                if ((ev & TableRoundEvents.Start) != 0) Emit(id, CasinoEventKind.Start, owner);
                if ((ev & TableRoundEvents.Running) != 0) Emit(id, CasinoEventKind.Running, owner, step: SoftInt(hand, game, "Step"));
                if ((ev & TableRoundEvents.Result) != 0)
                {
                    int payout = Int(hand, game, "Payout");
                    // Plus floors stake x multiplier, so 10 x 1.08 pays 10. The multiplier says it was a win. A Mines loss keeps its multiplier but pays 0.
                    bool won = CasinoReaction.WonByMultiplier(SoftDouble(hand, game, "Multiplier"), payout);
                    Emit(id, CasinoEventKind.Result, owner, stake > 0 ? stake : r.Stake, payout, won: won, step: SoftInt(hand, game, "Step"));
                }
            }
        }

        private static void ReadCrash(object snap)
        {
            const string game = "Plus Crash";
            const int id = 1;
            var c = Get(snap, game, "Crash");
            if (c == null || !Usable(game)) return;
            long cid = Long(c, game, "Id");
            double start = Get(c, game, "StartAt") is double s ? s : 0;
            double end = Get(c, game, "EndAt") is double e ? e : 0;
            double now = Get(snap, game, "ServerTime") is double n ? n : 0;
            bool ended = Bool(c, game, "Ended");
            bool running = start > 0 && now >= start && now < end && !ended;
            var r = R(id);
            if (_first) { r.Id = cid; r.Active = running; return; }
            if (running)
            {
                if (!r.Active || cid != r.Id) { r.Id = cid; Emit(id, CasinoEventKind.Start, null); }
                Emit(id, CasinoEventKind.Running, null);
            }
            r.Active = running;
        }

        private static void ReadWheel(object snap)
        {
            const string game = "Plus Fortune Wheel";
            const int id = 11;
            var w = Get(snap, game, "Wheel");
            if (w == null || !Usable(game)) return;
            long round = Long(w, game, "RoundId");
            int phase = Int(w, game, "Phase");
            int stake = Int(w, game, "Stake");
            var owner = Owner(w, game);
            var r = R(id);
            if (_first) { r.Id = round; r.Reported = true; r.Active = phase == 1 || phase == 4; return; }
            if (stake > 0) r.Stake = stake;
            if (phase == 1 || phase == 4)
            {
                if (round != r.Id || !r.Active) { r.Id = round; r.Reported = false; Emit(id, CasinoEventKind.Start, owner); }
                Emit(id, CasinoEventKind.Running, owner);
                r.Active = true;
                return;
            }
            r.Active = false;
            if (phase == 3 && round == r.Id && !r.Reported)
            {
                r.Reported = true;
                // Outcome 2 is the 100x slice.
                Emit(id, CasinoEventKind.Result, owner, stake > 0 ? stake : r.Stake, Int(w, game, "GrossReturn"), Int(w, game, "Outcome") == 2, won: true);
            }
        }

        private static void ReadArcades(object snap)
        {
            if (!(Get(snap, "Plus arcades", "Arcades") is IEnumerable list)) return;
            foreach (var a in list)
            {
                if (a == null) continue;
                int id = Int(a, "Plus arcades", "Machine");
                if (id < 12 || id >= Names.Length || id == 15 || Names[id].Length == 0) continue;
                string game = Names[id];
                if (!Usable(game)) continue;
                bool active = Bool(a, game, "Active");
                long round = Long(a, game, "RoundId");
                int phase = Int(a, game, "Phase");
                int stake = Int(a, game, "Stake");
                var owner = Owner(a, game);
                var r = R(id);
                if (stake > 0) r.Stake = stake;
                if (_first) { r.Id = round; r.Active = active; r.Reported = true; continue; }
                if (active && phase != 3)
                {
                    if (round != r.Id || !r.Active) { r.Id = round; r.Reported = false; Emit(id, CasinoEventKind.Start, owner); }
                    Emit(id, CasinoEventKind.Running, owner);
                    r.Active = true;
                }
                if (phase == 3 && round == r.Id && !r.Reported && r.Active)
                {
                    r.Reported = true;
                    int payout = Int(a, game, "Payout");
                    int prize = Int(a, game, "PrizeValue");
                    bool won = Bool(a, game, "Won");
                    int bet = stake > 0 ? stake : r.Stake;
                    // A refund is neither a win nor a loss.
                    if (!(payout == bet && !won && prize == 0))
                        Emit(id, CasinoEventKind.Result, owner, bet, payout + prize, id == 16 && payout + prize >= 100, won);
                }
                if (phase == 3 || !active) r.Active = false;
            }
        }

        private static void ReadDeathRoulette(object snap)
        {
            const string game = "Plus Death Roulette";
            const int id = 8;
            var d = Get(snap, game, "DeathRoulette");
            if (d == null || !Usable(game)) return;
            long round = Long(d, game, "RoundId");
            bool active = Bool(d, game, "Active");
            int phase = Get(d, game, "Phase") is IConvertible c ? Convert.ToInt32(c) : 0;
            int prize = Int(d, game, "PrizeValue");
            var owner = Owner(d, game);
            var r = R(id);
            if (_first) { r.Id = round; r.Active = active; r.Reported = true; return; }
            if (active)
            {
                if (round != r.Id || !r.Active) { r.Id = round; r.Reported = false; Emit(id, CasinoEventKind.Start, owner); }
                Emit(id, CasinoEventKind.Running, owner);
                r.Active = true;
            }
            // Phase 5: the player died. Phase 6: the dealer died.
            if ((phase == 5 || phase == 6) && round == r.Id && !r.Reported)
            {
                r.Reported = true;
                if (prize <= 0) prize = 150;
                if (phase == 6) Emit(id, CasinoEventKind.Result, owner, prize / 3, prize, won: true);
                else Emit(id, CasinoEventKind.Result, owner, prize, 0);
            }
            if (!active && (phase == 0 || phase == 7)) r.Active = false;
        }

        private static void ReadPusher(object snap)
        {
            const string game = "Plus Coin Pusher";
            var p = Get(snap, game, "Pusher");
            if (p == null || !Usable(game)) return;
            long drops = Long(p, game, "PaidDrops");
            if (_pusherDrops >= 0 && drops > _pusherDrops) Emit(15, CasinoEventKind.Running, null);
            _pusherDrops = drops;
        }

        private static void ReadSounds(object snap)
        {
            if (!(Get(snap, "Plus sounds", "Sounds") is IEnumerable sounds)) return;
            string epoch = Get(snap, "Plus sounds", "Epoch", false) as string ?? "";
            foreach (var s in sounds)
            {
                if (s == null) continue;
                long sid = Long(s, "Plus sounds", "Id");
                // Ids rise within one epoch. The first poll only learns where they are.
                LastSound.TryGetValue(epoch, out long last);
                if (sid <= last && LastSound.ContainsKey(epoch)) continue;
                LastSound[epoch] = Math.Max(last, sid);
                if (_first) continue;
                int machine = Int(s, "Plus sounds", "Machine");
                if (machine != 1 && machine != 15) continue; // the other games report from their own state
                string game = Names[machine];
                if (!Usable(game)) continue;
                int kind = Int(s, "Plus sounds", "Kind");
                int value = Int(s, "Plus sounds", "Value");
                if (machine == 15)
                {
                    // A coin pusher loss is never final: only wins react. Five scrap pays one drop.
                    if (kind == 1 || kind == 3) Emit(15, CasinoEventKind.Result, null, 5, value, kind == 3, true);
                    continue;
                }
                var crash = Get(snap, game, "Crash");
                int stake = crash != null ? Int(crash, game, "Stake") : 0;
                if (kind == 2) Emit(1, CasinoEventKind.Result, null, stake > 0 ? stake : 10, 0);
                else if (kind == 1 || kind == 3) Emit(1, CasinoEventKind.Result, null, stake, value, kind == 3, true);
            }
        }
    }
}
