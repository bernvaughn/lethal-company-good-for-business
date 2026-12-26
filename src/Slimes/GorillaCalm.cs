using System.Collections.Generic;
using GoodForBusiness.Compat;
using GoodForBusiness.Core;
using GoodForBusiness.Logic;
using Unity.Netcode;
using UnityEngine;

namespace GoodForBusiness.Slimes
{
    /// <summary>
    /// Host only. Holds the calm timers for gorillas, watches the bananas a Banana Slime made, and runs the aura of a
    /// too-big Banana Slime. The gorilla patches in LethalGorilla read IsCalm. Clients get a mark through one ClientRpc.
    /// </summary>
    public class GorillaCalm : MonoBehaviour
    {
        private const float TickSeconds = 0.25f;
        private const float RestSeconds = 10f;

        private enum BananaState { Idle, Held, Dropped }

        private sealed class Tracked
        {
            public BananaState State;
            public float DroppedAt;
        }

        private static readonly CalmTimers Timers = new CalmTimers();
        private static readonly Dictionary<ulong, Tracked> Bananas = new Dictionary<ulong, Tracked>();
        private static readonly HashSet<ulong> Shown = new HashSet<ulong>();
        private static readonly HashSet<ulong> AuraNow = new HashSet<ulong>();
        private float _next;

        public static bool IsHost => NetworkManager.Singleton != null && NetworkManager.Singleton.IsServer;

        public static bool IsCalm(ulong gorillaId) => Timers.IsCalm(gorillaId, Time.time);

        /// <summary>A player hit a calm gorilla. Banana calm ends. The aura skips it for CalmSeconds.</summary>
        public static void OnHit(ulong gorillaId)
        {
            float block = GoodForBusinessPlugin.ModConfig.BananaCalmSeconds.Value;
            Timers.Hit(gorillaId, Time.time, block);
            if (GoodForBusinessPlugin.ModConfig.DebugLogging.Value)
                GoodForBusinessPlugin.Log.LogInfo($"[GoodForBusiness] Gorilla {gorillaId} was hit while calm. Calm ends, the aura skips it for {block:0} s.");
        }

        /// <summary>The host marks a banana as made by a Banana Slime. It counts once a player holds it and sets it down.</summary>
        public static void Tag(ulong bananaNetworkId) => Bananas[bananaNetworkId] = new Tracked();

        public static void Reset()
        {
            Timers.Clear();
            Bananas.Clear();
            Shown.Clear();
            AuraNow.Clear();
        }

        private void Update()
        {
            if (Time.time < _next) return;
            _next = Time.time + TickSeconds;
            var cfg = GoodForBusinessPlugin.ModConfig;
            if (!cfg.EnableMod.Value || !IsHost || !LethalGorilla.CalmWorks)
            {
                if (Bananas.Count > 0 || Shown.Count > 0) Reset();
                return;
            }
            try { Tick(cfg); }
            catch (System.Exception e)
            {
                LethalGorilla.Break($"{e.GetType().Name}: {e.Message}");
            }
        }

        private static void Tick(Configuration.PluginConfig cfg)
        {
            float now = Time.time;
            var gorillas = LethalGorilla.Gorillas();
            if (gorillas.Count == 0 && Shown.Count == 0 && Bananas.Count == 0) return;
            if (gorillas.Count > 0)
            {
                CheckBananas(gorillas, cfg, now);
                RunAura(gorillas, cfg, now);
            }
            Timers.Expire(now);
            Publish(gorillas, cfg, now);
        }

        private static void CheckBananas(List<EnemyAI> gorillas, Configuration.PluginConfig cfg, float now)
        {
            var spawned = NetworkManager.Singleton.SpawnManager.SpawnedObjects;
            List<ulong>? gone = null;
            foreach (var kv in Bananas)
            {
                if (!spawned.TryGetValue(kv.Key, out var no) || no == null || !no.IsSpawned)
                {
                    (gone ??= new List<ulong>()).Add(kv.Key);
                    continue;
                }
                var grab = no.GetComponent<GrabbableObject>();
                if (grab == null) continue;
                var t = kv.Value;
                if (grab.isHeld)
                {
                    t.State = BananaState.Held;
                    continue;
                }
                if (t.State == BananaState.Held)
                {
                    t.State = BananaState.Dropped;
                    t.DroppedAt = now;
                }
                if (t.State != BananaState.Dropped) continue;
                if (now - t.DroppedAt > RestSeconds)
                {
                    t.State = BananaState.Idle;
                    continue;
                }
                var near = new List<GorillaNear>(gorillas.Count);
                foreach (var g in gorillas)
                    near.Add(new GorillaNear(g.NetworkObjectId, Vector3.Distance(g.transform.position, grab.transform.position), Timers.IsCalm(g.NetworkObjectId, now)));
                int pick = BananaRules.PickGiven(near);
                if (pick < 0) continue;
                var gorilla = gorillas[pick];
                if (LethalGorilla.IsTamed(gorilla)) continue;
                Timers.CalmByBanana(gorilla.NetworkObjectId, now, cfg.BananaCalmSeconds.Value);
                if (cfg.DebugLogging.Value)
                    GoodForBusinessPlugin.Log.LogInfo($"[GoodForBusiness] Gorilla {gorilla.NetworkObjectId} ate a Banana Slime banana and is calm for {cfg.BananaCalmSeconds.Value:0} s.");
                (gone ??= new List<ulong>()).Add(kv.Key);
                SendMark(gorilla, true, true);
                Shown.Add(gorilla.NetworkObjectId);
                no.Despawn(true);
            }
            if (gone != null) foreach (var id in gone) Bananas.Remove(id);
        }

        private static void RunAura(List<EnemyAI> gorillas, Configuration.PluginConfig cfg, float now)
        {
            float meters = cfg.BananaPeaceMeters.Value;
            AuraNow.Clear();
            if (meters <= 0f) return;
            foreach (var goo in GooSpawner.Live.ToArray())
            {
                if (goo == null || !goo.IsSpawned || goo.isEnemyDead || goo.Kind != SlimeType.Banana || !goo.IsTooBig) continue;
                foreach (var g in gorillas)
                {
                    if (!BananaRules.InPeace(Vector3.Distance(g.transform.position, goo.transform.position), meters)) continue;
                    if (LethalGorilla.IsTamed(g)) continue;
                    ulong id = g.NetworkObjectId;
                    if (Timers.RefreshAura(id, now)) AuraNow.Add(id);
                }
            }
        }

        // Tell clients about calm that began or ended. One log line per new aura calm.
        private static void Publish(List<EnemyAI> gorillas, Configuration.PluginConfig cfg, float now)
        {
            var alive = new HashSet<ulong>();
            foreach (var g in gorillas)
            {
                ulong id = g.NetworkObjectId;
                alive.Add(id);
                bool calm = Timers.IsCalm(id, now) && !LethalGorilla.IsTamed(g);
                if (calm && !Shown.Contains(id))
                {
                    Shown.Add(id);
                    SendMark(g, true, false);
                    if (AuraNow.Contains(id) && !Timers.IsCalmByBanana(id, now) && cfg.DebugLogging.Value)
                        GoodForBusinessPlugin.Log.LogInfo($"[GoodForBusiness] Gorilla {id} is calm near a too-big Banana Slime (within {cfg.BananaPeaceMeters.Value:0} m).");
                }
                else if (!calm && Shown.Contains(id))
                {
                    Shown.Remove(id);
                    SendMark(g, false, false);
                }
            }
            Shown.RemoveWhere(id => !alive.Contains(id));
        }

        private static void SendMark(EnemyAI gorilla, bool calm, bool ate)
        {
            SlimeNetworkSync? sync = null;
            foreach (var goo in GooSpawner.Live)
                if (goo != null && goo.Sync != null && goo.IsSpawned) { sync = goo.Sync; break; }
            if (sync != null) sync.GorillaCalmClientRpc(gorilla.NetworkObject, calm, ate);
            else GorillaCalmMark.Set(gorilla.gameObject, calm, ate); // no slime to send from: show on the host only
        }
    }
}
