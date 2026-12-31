using System;
using System.Collections.Generic;
using System.Reflection;
using GameNetcodeStuff;
using GoodForBusiness.Logic;
using HarmonyLib;
using Unity.Netcode;
using UnityEngine;

namespace GoodForBusiness.Compat
{
    /// <summary>
    /// The games of Lethal Casino (mrgrm7.LethalCasino), read by Harmony prefixes on their ClientRpc methods. All by reflection.
    /// Every game is one small adapter: it resolves its type and members when patching. A missing member is logged once, and that
    /// game stops reacting (it is still watched). The other games keep working. Nothing here throws.
    ///
    /// A ClientRpc method runs twice on the host: once to send, once from the receive handler. Only the second has the execute stage.
    /// The prefix acts on that one, and only on the host, so each result is read once and clients never read the casino.
    /// </summary>
    internal static class LethalCasinoGames
    {
        public const string Slots = "Slot Machine";
        public const string Blackjack = "Blackjack";
        public const string Roulette = "Roulette";
        public const string Wheel = "The Wheel";
        private const string Ns = "LethalCasino.Custom.";

        private static FieldInfo? _stage;
        private static int _execute = 1;
        private static readonly Dictionary<(string, string), FieldInfo?> Fields = new Dictionary<(string, string), FieldInfo?>();
        private static readonly Dictionary<(int, ulong), int> BlackjackBets = new Dictionary<(int, ulong), int>();
        private static readonly Dictionary<(int, ulong), int> RouletteBets = new Dictionary<(int, ulong), int>();
        private static readonly Dictionary<int, PlayerControllerB?> WheelPlayer = new Dictionary<int, PlayerControllerB?>();
        private static readonly Type?[] Types = new Type?[4];
        private static readonly string[] TypeNames = { "SlotMachine", "Blackjack", "Roulette", "TheWheel" };
        private static bool _patched;

        internal static int GameTypes => Array.FindAll(Types, t => t != null).Length;

        // ---- Patching ----

        public static void TryPatch(Harmony harmony)
        {
            if (!LethalCasino.Loaded) return;
            try
            {
                ResolveStage();
                _patched = true;
                var slots = Resolve(0, Slots);
                Hook(harmony, Slots, slots, "StartGambleClientRpc", nameof(SlotStart));
                Hook(harmony, Slots, slots, "UpdateScrapValueClientRpc", nameof(SlotResult));
                Hook(harmony, Slots, slots, "DoneGamble", nameof(SlotEnd));
                var bj = Resolve(1, Blackjack);
                Hook(harmony, Blackjack, bj, "StartGameClientRpc", nameof(BjStart));
                Hook(harmony, Blackjack, bj, "DealCardClientRpc", nameof(BjDeal));
                Hook(harmony, Blackjack, bj, "JoinGameSuccessfulClientRpc", nameof(BjJoin));
                Hook(harmony, Blackjack, bj, "ShowWarningMessageClientRpc", nameof(BjResult));
                Hook(harmony, Blackjack, bj, "ResetGameStateClientRpc", nameof(BjEnd));
                var ro = Resolve(2, Roulette);
                Hook(harmony, Roulette, ro, "PlaceBetClientRpc", nameof(RoBet));
                Hook(harmony, Roulette, ro, "ClearBetsClientRpc", nameof(RoClear));
                Hook(harmony, Roulette, ro, "SpinWheelClientRpc", nameof(RoStart));
                Hook(harmony, Roulette, ro, "DisplayResultsClientRpc", nameof(RoResult));
                Hook(harmony, Roulette, ro, "FinalCleanupClientRpc", nameof(RoEnd));
                var wh = Resolve(3, Wheel);
                Hook(harmony, Wheel, wh, "SpinWheelClientRpc", nameof(WheelStart));
                Hook(harmony, Wheel, wh, "UpdateScrapValueClientRpc", nameof(WheelDeduct));
                Hook(harmony, Wheel, wh, "DisplayResultsClientRpc", nameof(WheelResult));
                // Read once now so a renamed field is logged at start, not in the middle of a game.
                Field(slots, Slots, "gamblingPlayer", true);
                Field(slots, Slots, "resultOutcome", false);
                Field(wh, Wheel, "minimumItemValue", false);
                ModLog.Debug("Casino Slimes can read the Lethal Casino games.");
            }
            catch (Exception e)
            {
                _patched = false;
                LethalCasino.Link.Fail($"patching the games failed ({e.GetType().Name}: {e.Message})");
            }
        }

        private static Type? Resolve(int index, string game)
        {
            var t = LethalCasino.Link.TypeOf(Ns + TypeNames[index]);
            Types[index] = t;
            if (t == null) CasinoWatch.Missing(game, "type " + Ns + TypeNames[index]);
            return t;
        }

        private static void ResolveStage()
        {
            _stage = typeof(NetworkBehaviour).GetField("__rpc_exec_stage", Reflect.All);
            if (_stage == null || !_stage.FieldType.IsEnum) return;
            foreach (var name in new[] { "Execute", "Client" })
                foreach (var n in Enum.GetNames(_stage.FieldType))
                    if (n == name)
                    {
                        _execute = Convert.ToInt32(Enum.Parse(_stage.FieldType, n));
                        return;
                    }
        }

        private static void Hook(Harmony harmony, string game, Type? type, string method, string prefix)
        {
            if (type == null) return;
            try
            {
                var target = type.GetMethod(method, Reflect.All | BindingFlags.DeclaredOnly);
                if (target == null) { CasinoWatch.Missing(game, method); return; }
                var pre = typeof(LethalCasinoGames).GetMethod(prefix, BindingFlags.Static | BindingFlags.NonPublic);
                harmony.Patch(target, prefix: new HarmonyMethod(pre));
            }
            catch (Exception e)
            {
                CasinoWatch.Missing(game, method + " (" + e.GetType().Name + ")");
            }
        }

        private static FieldInfo? Field(Type? type, string game, string name, bool critical)
        {
            if (type == null) return null;
            if (Fields.TryGetValue((type.Name, name), out var f)) return f;
            f = type.GetField(name, Reflect.All);
            Fields[(type.Name, name)] = f;
            if (f == null) { if (critical) CasinoWatch.Missing(game, name); else CasinoWatch.Soft(game, name); }
            return f;
        }

        /// <summary>True on the host, in the receive handler: the one call per result.</summary>
        private static bool Run(object instance)
        {
            try
            {
                if (!CasinoWatch.IsHost || !GoodForBusinessPlugin.ModConfig.CasinoReactToGames.Value) return false;
                if (_stage == null) return false;
                return Convert.ToInt32(_stage.GetValue(instance)) == _execute;
            }
            catch (Exception e) { LethalCasino.Link.Fail($"reading the RPC stage failed ({e.GetType().Name}: {e.Message})"); return false; }
        }

        private static Vector3? Pos(object instance, PlayerControllerB? player)
        {
            var m = instance is Component c ? Tup(c.transform.position) : null;
            var pl = player != null ? Tup(player.transform.position) : null;
            var pick = CasinoPlace.Pick(m, null, pl);
            if (pick.Source == CasinoPlaceSource.None) return null;
            return new Vector3(pick.Pos.x, pick.Pos.y, pick.Pos.z);
        }

        private static (float, float, float)? Tup(Vector3 v) => (v.x, v.y, v.z);

        private static void Emit(object instance, string game, CasinoEventKind kind, PlayerControllerB? player, int bet = 0, int payout = 0, bool jackpot = false)
        {
            var pos = Pos(instance, player);
            if (pos == null) return;
            var p = pos.Value;
            var e = new CasinoGameEvent
            {
                Game = game, X = p.x, Y = p.y, Z = p.z, Kind = kind, Bet = bet, Payout = payout, Jackpot = jackpot,
                Player = player != null ? (ulong?)player.actualClientId : null,
            };
            CasinoWatch.Report(game + "@" + ((Component)instance).GetInstanceID(), e);
        }

        private static PlayerControllerB? ToPlayer(NetworkBehaviourReference r)
            => r.TryGet(out PlayerControllerB p) ? p : null;

        private static int ScrapOf(NetworkBehaviourReference r)
            => r.TryGet(out GrabbableObject g) && g != null ? g.scrapValue : 0;

        private static int Id(object o) => ((Component)o).GetInstanceID();

        // ---- Slot machine ----

        private static void SlotStart(object __instance, NetworkBehaviourReference playerRef)
        {
            try
            {
                if (!Run(__instance)) return;
                Emit(__instance, Slots, CasinoEventKind.Start, ToPlayer(playerRef));
            }
            catch (Exception e) { Fail(Slots, "StartGambleClientRpc", e); }
        }

        private static void SlotResult(object __instance, NetworkBehaviourReference item, int newValue)
        {
            try
            {
                if (!Run(__instance)) return;
                var f = Field(Types[0], Slots, "resultOutcome", false);
                bool jackpot = f != null && f.GetValue(__instance) as string == "three_sevens";
                var pf = Field(Types[0], Slots, "gamblingPlayer", true);
                var player = pf != null ? pf.GetValue(__instance) as PlayerControllerB : null;
                // The prefix runs before the scrap takes its new value, so the item still holds the bet.
                Emit(__instance, Slots, CasinoEventKind.Result, player, ScrapOf(item), newValue, jackpot);
            }
            catch (Exception e) { Fail(Slots, "UpdateScrapValueClientRpc", e); }
        }

        // DoneGamble is a plain method that every peer runs for itself.
        private static void SlotEnd(object __instance)
        {
            try
            {
                if (!CasinoWatch.IsHost) return;
                Emit(__instance, Slots, CasinoEventKind.End, null);
            }
            catch (Exception e) { Fail(Slots, "DoneGamble", e); }
        }

        // ---- Blackjack ----

        private static void BjStart(object __instance)
        {
            try { if (Run(__instance)) Emit(__instance, Blackjack, CasinoEventKind.Start, null); }
            catch (Exception e) { Fail(Blackjack, "StartGameClientRpc", e); }
        }

        private static void BjDeal(object __instance)
        {
            try { if (Run(__instance)) Emit(__instance, Blackjack, CasinoEventKind.Running, null); }
            catch (Exception e) { Fail(Blackjack, "DealCardClientRpc", e); }
        }

        private static void BjJoin(object __instance, NetworkBehaviourReference playerRef, int betAmount)
        {
            try
            {
                if (!Run(__instance)) return;
                var p = ToPlayer(playerRef);
                if (p != null) BlackjackBets[(Id(__instance), p.actualClientId)] = betAmount;
            }
            catch (Exception e) { Fail(Blackjack, "JoinGameSuccessfulClientRpc", e); }
        }

        private static void BjResult(object __instance, NetworkBehaviourReference playerRef, string header, string body)
        {
            try
            {
                if (header != "Blackjack Results" || !Run(__instance)) return;
                var p = ToPlayer(playerRef);
                var (won, lost) = CasinoResultText.Parse(body);
                if (!CasinoResultText.HasResult(body)) return;
                int bet = 0;
                if (p != null) BlackjackBets.TryGetValue((Id(__instance), p.actualClientId), out bet);
                // No bet seen (the player joined before this mod patched): a loss lost the bet, a win doubled it.
                if (bet <= 0) bet = Math.Max(won, lost);
                Emit(__instance, Blackjack, CasinoEventKind.Result, p, bet, CasinoResultText.Payout(bet, won, lost));
            }
            catch (Exception e) { Fail(Blackjack, "ShowWarningMessageClientRpc", e); }
        }

        private static void BjEnd(object __instance)
        {
            try
            {
                if (!Run(__instance)) return;
                int id = Id(__instance);
                var gone = new List<(int, ulong)>();
                foreach (var k in BlackjackBets.Keys) if (k.Item1 == id) gone.Add(k);
                foreach (var k in gone) BlackjackBets.Remove(k);
                Emit(__instance, Blackjack, CasinoEventKind.End, null);
            }
            catch (Exception e) { Fail(Blackjack, "ResetGameStateClientRpc", e); }
        }

        // ---- Roulette ----

        private static void RoBet(object __instance, NetworkBehaviourReference playerRef, NetworkBehaviourReference scrapRef)
        {
            try
            {
                if (!Run(__instance)) return;
                var p = ToPlayer(playerRef);
                if (p == null) return;
                var key = (Id(__instance), p.actualClientId);
                RouletteBets.TryGetValue(key, out int sum);
                RouletteBets[key] = sum + ScrapOf(scrapRef);
            }
            catch (Exception e) { Fail(Roulette, "PlaceBetClientRpc", e); }
        }

        private static void RoClear(object __instance, NetworkBehaviourReference playerRef)
        {
            try
            {
                if (!Run(__instance)) return;
                var p = ToPlayer(playerRef);
                if (p != null) RouletteBets.Remove((Id(__instance), p.actualClientId));
            }
            catch (Exception e) { Fail(Roulette, "ClearBetsClientRpc", e); }
        }

        private static void RoStart(object __instance)
        {
            try { if (Run(__instance)) Emit(__instance, Roulette, CasinoEventKind.Start, null); }
            catch (Exception e) { Fail(Roulette, "SpinWheelClientRpc", e); }
        }

        private static void RoResult(object __instance, NetworkBehaviourReference playerRef, string resultTextBody)
        {
            try
            {
                if (!Run(__instance)) return;
                var p = ToPlayer(playerRef);
                var (won, lost) = CasinoResultText.Parse(resultTextBody);
                if (!CasinoResultText.HasResult(resultTextBody)) return;
                int bet = 0;
                if (p != null) RouletteBets.TryGetValue((Id(__instance), p.actualClientId), out bet);
                if (bet <= 0) bet = Math.Max(won, lost);
                Emit(__instance, Roulette, CasinoEventKind.Result, p, bet, CasinoResultText.Payout(bet, won, lost));
            }
            catch (Exception e) { Fail(Roulette, "DisplayResultsClientRpc", e); }
        }

        private static void RoEnd(object __instance)
        {
            try
            {
                if (!Run(__instance)) return;
                int id = Id(__instance);
                var gone = new List<(int, ulong)>();
                foreach (var k in RouletteBets.Keys) if (k.Item1 == id) gone.Add(k);
                foreach (var k in gone) RouletteBets.Remove(k);
                Emit(__instance, Roulette, CasinoEventKind.End, null);
            }
            catch (Exception e) { Fail(Roulette, "FinalCleanupClientRpc", e); }
        }

        // ---- The Wheel ----

        private static void WheelStart(object __instance)
        {
            try
            {
                if (!Run(__instance)) return;
                WheelPlayer.TryGetValue(Id(__instance), out var p);
                Emit(__instance, Wheel, CasinoEventKind.Start, p);
            }
            catch (Exception e) { Fail(Wheel, "SpinWheelClientRpc", e); }
        }

        // The stake is taken just before the spin. The item is still in the player's hand.
        private static void WheelDeduct(object __instance, NetworkBehaviourReference item, bool disablePoofsOnZero)
        {
            try
            {
                if (!disablePoofsOnZero || !Run(__instance)) return;
                if (item.TryGet(out GrabbableObject g) && g != null) WheelPlayer[Id(__instance)] = g.playerHeldBy;
            }
            catch (Exception e) { Fail(Wheel, "UpdateScrapValueClientRpc", e); }
        }

        private static void WheelResult(object __instance, NetworkBehaviourReference playerRef, int resultValue)
        {
            try
            {
                if (!Run(__instance)) return;
                var f = Field(Types[3], Wheel, "minimumItemValue", false);
                int bet = f != null && f.GetValue(__instance) is int b ? b : 25;
                var p = ToPlayer(playerRef);
                Emit(__instance, Wheel, CasinoEventKind.Result, p, bet, resultValue, resultValue >= 500);
                Emit(__instance, Wheel, CasinoEventKind.End, p);
            }
            catch (Exception e) { Fail(Wheel, "DisplayResultsClientRpc", e); }
        }

        private static void Fail(string game, string member, Exception e)
        {
            ModFault.Report("LethalCasinoGames." + game + "." + member, e);
            CasinoWatch.Missing(game, member + " (" + e.GetType().Name + ")");
        }

        // ---- Where the games stand ----

        public static void CollectGames(List<CasinoGame> into)
        {
            if (!_patched) return;
            string[] names = { Slots, Blackjack, Roulette, Wheel };
            for (int i = 0; i < Types.Length; i++)
            {
                var t = Types[i];
                if (t == null) continue;
                foreach (var o in UnityEngine.Object.FindObjectsOfType(t))
                    if (o is Component c && c != null && CasinoPlace.Usable((c.transform.position.x, c.transform.position.y, c.transform.position.z)))
                        into.Add(new CasinoGame { Name = names[i], Pos = c.transform.position, Root = c.transform });
            }
        }
    }
}
