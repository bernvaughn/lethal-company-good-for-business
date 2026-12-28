using System;
using GoodForBusiness.Compat;
using GoodForBusiness.Core;
using GoodForBusiness.Logic;
using Unity.Netcode;
using UnityEngine;

namespace GoodForBusiness.Slimes
{
    /// <summary>
    /// Host only. Each too-big Casino Slime spits out one chip bag beside it when the ship lands on the Company moon.
    /// The chip is the casino's own Chips item. If we cannot find it, we spit our own Lucky Chip and warn once.
    /// </summary>
    internal static class CasinoChips
    {
        private static bool _warned;

        public static void OnShipLanded()
        {
            var net = NetworkManager.Singleton;
            var cfg = GoodForBusinessPlugin.ModConfig;
            if (net == null || !net.IsServer || !cfg.EnableMod.Value || !LethalCasino.Loaded) return;
            var round = StartOfRound.Instance;
            if (round == null || round.currentLevel == null || !ItemPool.IsCompanyScene(round.currentLevel.sceneName)) return;

            foreach (var goo in GooSpawner.Live.ToArray())
            {
                if (goo == null || !goo.IsSpawned || goo.isEnemyDead) continue;
                if (goo.Kind != SlimeType.Casino || !goo.IsTooBig || goo.AbilityUsedToday) continue;
                goo.AbilityUsedToday = true; // mark first, so a reload on the same day cannot retry
                // The chips come once the slime has landed, never during its launch flight.
                var slime = goo;
                void Attempt()
                {
                    try { if (!Spit(slime, round, cfg)) PendingSpits.Add(slime, Attempt, true, 1f); } // no ground spot yet: try again in a second
                    catch (Exception e) { GoodForBusinessPlugin.Log.LogWarning($"[GoodForBusiness] Casino Slime chip failed: {e.Message}"); }
                }
                PendingSpits.Add(slime, Attempt, true);
            }
            GrownSlimeStore.Save();
        }

        /// <summary>True when done (spat or given up); false when no walkable ground spot was found yet.</summary>
        private static bool Spit(BusinessGooAI goo, StartOfRound round, Configuration.PluginConfig cfg)
        {
            int stage = goo.SizeStage.Value;
            var range = CasinoRules.RangeFor(CasinoRules.ParseRanges(cfg.CasinoChipValueRangePerSizeStage.Value, CasinoRules.DefaultChipRanges), stage);
            int value = CasinoRules.Roll(range, UnityEngine.Random.value);
            if (value <= 0) return true;

            var casino = LethalCasino.ChipPrefab();
            GameObject? prefab = casino;
            if (prefab == null)
            {
                if (!_warned)
                {
                    _warned = true;
                    GoodForBusinessPlugin.Log.LogWarning("[GoodForBusiness] The Lethal Casino Chips item was not found. Casino Slimes spit the Lucky Chip instead.");
                }
                prefab = LuckyChipRegistration.Prefab;
            }
            if (prefab == null)
            {
                GoodForBusinessPlugin.Log.LogWarning("[GoodForBusiness] No chip to spit out: no Lethal Casino Chips and no Lucky Chip.");
                return true;
            }
            if (!EquipmentDrop.TryFindGroundSpotFor(goo, round, out var landing, out bool aboard)) return false;
            bool isCasino = casino != null && prefab == casino;
            EquipmentDrop.SpitPrefab(goo, prefab, landing, aboard, round, value, grab =>
            {
                if (!isCasino || goo.Sync == null) return;
                LethalCasino.MarkChip(grab);
                goo.Sync.CasinoChipClientRpc(grab.NetworkObject);
            }, mark: false);
            if (cfg.DebugLogging.Value)
                GoodForBusinessPlugin.Log.LogInfo($"[GoodForBusiness] Casino Slime spat a {(isCasino ? "casino Chips bag" : "Lucky Chip")} worth {value} (stage {stage}, range {range.Min}-{range.Max}) to {landing}.");
            return true;
        }
    }
}
