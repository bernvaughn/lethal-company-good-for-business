using System;
using System.Collections.Generic;
using GameNetcodeStuff;
using GoodForBusiness.Logic;
using Unity.Netcode;
using UnityEngine;

namespace GoodForBusiness.Compat
{
    /// <summary>A casino game that a slime can watch: its name and where it stands.</summary>
    internal struct CasinoGame
    {
        public string Name;
        public Vector3 Pos;
        public Transform? Root;
    }

    /// <summary>A game that runs now. The slimes watch it until a result, an end, or the expiry.</summary>
    internal sealed class CasinoActive
    {
        public string Key = "";
        public string Game = "";
        public Vector3 Pos;
        public ulong? Player;
        public float Until;
        public Transform? Root;
    }

    /// <summary>
    /// The hub for Lethal Casino and Lethal Casino Plus. The game readers report neutral events here. The host reads the building,
    /// the games that run and the players inside. Everything is by reflection and never throws. Without the casino mods, it does nothing.
    /// </summary>
    internal static class CasinoWatch
    {
        public const string BuildingTypeName = "LethalCasino.Custom.CasinoBuilding";
        public const string HallName = "Casino Plus Expanded Hall";
        private const float StartSeconds = 25f;
        private const float RunningSeconds = 4f;

        /// <summary>Games that cannot be read. One log line per game and member.</summary>
        public static readonly CasinoMemberLog Members = new CasinoMemberLog();

        /// <summary>Raised on the host for every game event.</summary>
        public static event Action<CasinoGameEvent>? OnEvent;

        private static readonly Dictionary<string, CasinoActive> Active = new Dictionary<string, CasinoActive>();
        private static readonly HashSet<string> Seen = new HashSet<string>();
        private static Type? _buildingType;
        private static Component? _building;
        private static Bounds? _bounds;
        private static Bounds? _solidBounds;
        private static float _nextLook;
        private static List<CasinoGame> _games = new List<CasinoGame>();
        private static float _nextGames;
        private static System.Reflection.FieldInfo? _insideFlag;
        private static bool _insideFlagLooked;

        private static bool Debug => GoodForBusinessPlugin.ModConfig.DebugLogging.Value;

        /// <summary>Logs a missing member once. The game then stops reacting (it is still watched).</summary>
        public static void Missing(string game, string member)
        {
            var line = Members.Missing(game, member);
            if (line != null) GoodForBusinessPlugin.Log.LogWarning("[GoodForBusiness] " + line);
        }

        /// <summary>Logs a missing member once but keeps reacting. For a detail the reaction can live without.</summary>
        public static void Soft(string game, string member)
        {
            if (Members.ShouldLog(game, member))
                GoodForBusinessPlugin.Log.LogWarning($"[GoodForBusiness] Casino game {game}: {member} was not found. The slime reacts without it.");
        }

        public static bool IsHost => NetworkManager.Singleton != null && NetworkManager.Singleton.IsServer;

        // ---- Events ----

        /// <summary>Called by a game reader on the host. Updates the active games, then raises the event. Never throws.</summary>
        public static void Report(string key, CasinoGameEvent e)
        {
            try
            {
                if (!IsHost) return;
                if (e.Kind == CasinoEventKind.Result && Members.IsBroken(e.Game)) { /* watched, not reacted to */ }
                else if (Debug && Seen.Add(e.Game + "/" + e.Kind))
                    GoodForBusinessPlugin.Log.LogInfo($"[GoodForBusiness] Casino event {e.Game} {e.Kind} bet {e.Bet} payout {e.Payout} at {e.X:0.0},{e.Y:0.0},{e.Z:0.0}.");
                var pos = new Vector3(e.X, e.Y, e.Z);
                if (e.Kind == CasinoEventKind.Start || e.Kind == CasinoEventKind.Running)
                {
                    if (!Active.TryGetValue(key, out var a)) Active[key] = a = new CasinoActive { Key = key, Game = e.Game };
                    a.Pos = pos;
                    a.Player = e.Player ?? a.Player;
                    a.Until = Time.time + (e.Kind == CasinoEventKind.Start ? StartSeconds : RunningSeconds);
                }
                if (e.Kind == CasinoEventKind.Result && Members.IsBroken(e.Game)) { Active.Remove(key); return; }
                try { OnEvent?.Invoke(e); }
                catch (Exception ex) { GoodForBusinessPlugin.Log.LogWarning($"[GoodForBusiness] Casino event handler failed: {ex.Message}"); }
                if (e.Kind == CasinoEventKind.Result || e.Kind == CasinoEventKind.End) Active.Remove(key);
            }
            catch (Exception ex)
            {
                GoodForBusinessPlugin.Log.LogWarning($"[GoodForBusiness] Casino event failed: {ex.Message}");
            }
        }

        /// <summary>Called every frame on the host. Polls Plus, drops expired games.</summary>
        public static void Tick()
        {
            if (!IsHost) return;
            try
            {
                float now = Time.time;
                List<string>? gone = null;
                foreach (var kv in Active)
                    if (kv.Value.Until < now) (gone ??= new List<string>()).Add(kv.Key);
                if (gone != null) foreach (var k in gone) Active.Remove(k);
                LethalCasinoPlusGames.Poll(now);
            }
            catch (Exception ex)
            {
                GoodForBusinessPlugin.Log.LogWarning($"[GoodForBusiness] Casino tick failed: {ex.Message}");
            }
        }

        public static IEnumerable<CasinoActive> ActiveGames => Active.Values;

        /// <summary>The nearest game that runs, and its distance to a point. False when none runs.</summary>
        public static bool NearestActive(Vector3 from, out CasinoActive? best, out float dist)
        {
            best = null;
            dist = float.MaxValue;
            foreach (var a in Active.Values)
            {
                float d = Vector3.Distance(from, a.Pos);
                if (d < dist) { dist = d; best = a; }
            }
            return best != null;
        }

        // ---- The building ----

        private static void Look()
        {
            if (Time.time < _nextLook) return;
            _nextLook = Time.time + 2f;
            try
            {
                if (!LethalCasino.Loaded) { _building = null; _bounds = null; return; }
                _buildingType ??= Reflect.FindTypeAnywhere(BuildingTypeName);
                if (_buildingType == null) return;
                if (_building == null) _building = UnityEngine.Object.FindObjectOfType(_buildingType) as Component;
                if (_building == null) { _bounds = null; _solidBounds = null; return; }
                Bounds? solid = null;
                foreach (var c in _building.GetComponentsInChildren<Collider>(true))
                {
                    if (c == null || c.isTrigger || !c.enabled) continue;
                    if (solid.HasValue) { var x = solid.Value; x.Encapsulate(c.bounds); solid = x; } else solid = c.bounds;
                }
                _solidBounds = solid;
                Bounds? b = null;
                foreach (var c in _building.GetComponentsInChildren<Collider>(true))
                {
                    if (c == null || !c.isTrigger) continue;
                    if (b.HasValue) { var x = b.Value; x.Encapsulate(c.bounds); b = x; } else b = c.bounds;
                }
                // The Plus hall is a child of the building and reaches beyond its trigger.
                foreach (var t in _building.GetComponentsInChildren<Transform>(true))
                {
                    if (t == null || t.name != HallName) continue;
                    foreach (var r in t.GetComponentsInChildren<Renderer>(true))
                    {
                        if (r == null) continue;
                        if (b.HasValue) { var x = b.Value; x.Encapsulate(r.bounds); b = x; } else b = r.bounds;
                    }
                    break;
                }
                _bounds = b;
            }
            catch (Exception ex)
            {
                if (Members.ShouldLog("Casino building", ex.GetType().Name))
                    GoodForBusinessPlugin.Log.LogWarning($"[GoodForBusiness] Could not read the casino building ({ex.GetType().Name}: {ex.Message}).");
            }
        }

        /// <summary>True when the casino building exists on this moon.</summary>
        public static bool Present { get { Look(); return _building != null; } }

        public static Bounds? Bounds { get { Look(); return _building != null ? _bounds : null; } }

        /// <summary>The box of the building's solid (non-trigger) colliders: the walls and roof. Null when it has none.</summary>
        public static Bounds? SolidBounds { get { Look(); return _building != null ? _solidBounds : null; } }

        public static bool Inside(Vector3 p)
        {
            var b = Bounds;
            if (!b.HasValue) return false;
            var x = b.Value;
            return p.x >= x.min.x && p.x <= x.max.x && p.z >= x.min.z && p.z <= x.max.z && p.y >= x.min.y - 1.5f && p.y <= x.max.y + 3f;
        }

        private static bool FlagInside(PlayerControllerB p)
        {
            try
            {
                if (!_insideFlagLooked)
                {
                    _insideFlagLooked = true;
                    _insideFlag = Reflect.FindTypeAnywhere("LethalCasino.Custom.CustomPlayerController")?.GetField("isInsideCasino", Reflect.All);
                }
                if (_insideFlag == null) return false;
                var comp = p.GetComponent(_insideFlag.DeclaringType);
                return comp != null && _insideFlag.GetValue(comp) is bool b && b;
            }
            catch (Exception) { return false; }
        }

        /// <summary>The living players inside the casino, the Plus hall included.</summary>
        public static List<PlayerControllerB> PlayersInside()
        {
            var list = new List<PlayerControllerB>();
            var round = StartOfRound.Instance;
            if (round == null || round.allPlayerScripts == null || !Present) return list;
            foreach (var p in round.allPlayerScripts)
                if (p != null && p.isPlayerControlled && !p.isPlayerDead && (Inside(p.transform.position) || FlagInside(p))) list.Add(p);
            return list;
        }

        /// <summary>True when a living player is outside, not on the ship, and within the range of the casino.</summary>
        public static bool PlayerGoing(float range)
        {
            var b = Bounds;
            var round = StartOfRound.Instance;
            if (!b.HasValue || round == null || round.allPlayerScripts == null) return false;
            foreach (var p in round.allPlayerScripts)
            {
                if (p == null || !p.isPlayerControlled || p.isPlayerDead || p.isInHangarShipRoom || p.isInsideFactory) continue;
                if (Inside(p.transform.position)) continue;
                var near = b.Value.ClosestPoint(p.transform.position);
                near.y = p.transform.position.y;
                if (Vector3.Distance(near, p.transform.position) <= range) return true;
            }
            return false;
        }

        /// <summary>
        /// The point just outside the casino on the face nearest a point (the ship). The casino has no door transform in its code,
        /// so the nearest face stands for the entrance.
        /// </summary>
        public static Vector3? EntrancePoint(Vector3 toward)
        {
            var b = Bounds;
            if (!b.HasValue) return null;
            var x = b.Value;
            var close = x.ClosestPoint(toward);
            var dir = toward - close;
            dir.y = 0f;
            if (dir.sqrMagnitude < 0.01f) dir = toward - x.center;
            dir.y = 0f;
            dir = dir.sqrMagnitude < 0.01f ? Vector3.forward : dir.normalized;
            var p = close + dir * 2.5f;
            p.y = Mathf.Max(x.min.y, p.y);
            return p;
        }

        // ---- All games, played or not ----

        public static IReadOnlyList<CasinoGame> Games()
        {
            if (Time.time >= _nextGames)
            {
                _nextGames = Time.time + 3f;
                var list = new List<CasinoGame>();
                try
                {
                    LethalCasinoGames.CollectGames(list);
                    LethalCasinoPlusGames.CollectGames(list);
                }
                catch (Exception) { /* keep what we have */ }
                _games = list;
            }
            return _games;
        }

        /// <summary>The nearest game to a point within a range, played or not. False when none.</summary>
        public static bool NearestGame(Vector3 from, float range, out CasinoGame best, out float dist)
        {
            best = default;
            dist = float.MaxValue;
            bool found = false;
            foreach (var g in Games())
            {
                float d = Vector3.Distance(from, g.Pos);
                if (d <= range && d < dist) { dist = d; best = g; found = true; }
            }
            return found;
        }

        public static PlayerControllerB? PlayerById(ulong? id)
        {
            var round = StartOfRound.Instance;
            if (!id.HasValue || round == null || round.allPlayerScripts == null) return null;
            foreach (var p in round.allPlayerScripts)
                if (p != null && p.isPlayerControlled && p.actualClientId == id.Value) return p;
            return null;
        }

        /// <summary>Forget everything. Called when a round ends.</summary>
        public static void Reset()
        {
            Active.Clear();
            _building = null;
            _bounds = null;
            _nextLook = 0f;
            _games = new List<CasinoGame>();
            _nextGames = 0f;
            LethalCasinoPlusGames.Reset();
        }
    }
}
