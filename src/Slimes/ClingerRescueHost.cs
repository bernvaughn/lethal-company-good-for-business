using System.Collections.Generic;
using GoodForBusiness.Logic;
using Unity.Netcode;
using UnityEngine;

namespace GoodForBusiness.Slimes
{
    /// <summary>
    /// Host only. A grown slime (never a baby) within reach of a player with a Snare Flea on the head takes the flea off after
    /// <c>SnareFleaAutoRescueSeconds</c>, with no key press. 0 turns it off.
    /// </summary>
    internal static class ClingerRescueHost
    {
        private const float Interval = 0.25f;
        private static readonly Dictionary<ulong, float> InReachSeconds = new Dictionary<ulong, float>();
        private static readonly List<ulong> Gone = new List<ulong>();
        private static int _frame = -1;
        private static float _next;

        public static void Reset() { InReachSeconds.Clear(); }

        public static void Tick()
        {
            if (_frame == Time.frameCount) return;
            _frame = Time.frameCount;
            var nm = NetworkManager.Singleton;
            if (nm == null || !nm.IsServer || Time.time < _next) return;
            float dt = Time.time - (_next - Interval);
            _next = Time.time + Interval;
            if (dt > 2f) dt = Interval;
            var cfg = GoodForBusinessPlugin.ModConfig;
            if (cfg == null) return;
            ClingerSafe.Run(FleaComeHost.Tick, "flea come");
            ClingerSafe.Run(PlayerTripHost.Tick, "player trip");
            float setting = cfg.SnareFleaAutoRescueSeconds.Value;
            if (setting <= 0f) { InReachSeconds.Clear(); return; }

            var seen = new HashSet<ulong>();
            foreach (var flea in new List<CentipedeAI>(ClingerMeal.OrEmpty(CentipedeAI.allCentipedes)))
            {
                if (flea == null || flea.isEnemyDead || flea.NetworkObject == null || !flea.NetworkObject.IsSpawned) continue;
                var player = flea.clingingToPlayer;
                if (player == null || player.isPlayerDead) continue;
                ulong id = flea.NetworkObjectId;
                SlimeNetworkSync? best = null;
                float bestD = float.MaxValue;
                foreach (var slime in SlimeNetworkSync.All)
                {
                    if (slime == null || !ClingerFeed.SlimeFree(slime) || !ClingerMeal.SizeOk(slime.Grown.Value)) continue;
                    if (!slime.ClingerReach(player, true, out float d, out _)) continue;
                    if (d < bestD) { bestD = d; best = slime; }
                }
                if (best == null) continue; // not seen: its count is dropped below
                seen.Add(id);
                InReachSeconds.TryGetValue(id, out float t);
                t += dt;
                InReachSeconds[id] = t;
                if (ClingerMeal.RescueDue(t, setting) && ClingerFeed.TryEat(best, player, Clinger.SnareFlea, "auto"))
                {
                    InReachSeconds.Remove(id);
                    FleaComeHost.NoteEaten(id, best);
                }
            }
            Gone.Clear();
            foreach (var k in InReachSeconds.Keys) if (!seen.Contains(k)) Gone.Add(k);
            foreach (var k in Gone) InReachSeconds.Remove(k);
        }
    }
}
