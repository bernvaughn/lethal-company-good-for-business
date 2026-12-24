using System;
using System.Collections.Generic;
using GoodForBusiness.Core;
using GoodForBusiness.Logic;
using Unity.Netcode;
using UnityEngine;

namespace GoodForBusiness.Slimes
{
    /// <summary>Host only. Each grown Equipment Slime spits out one store item when the ship lands.</summary>
    internal static class EquipmentDrop
    {
        private static readonly HashSet<string> WarnedNames = new HashSet<string>();
        private static Item[]? _items;

        public static void OnShipLanded()
        {
            var net = NetworkManager.Singleton;
            var cfg = GoodForBusinessPlugin.ModConfig;
            if (net == null || !net.IsServer || !cfg.EnableMod.Value || !cfg.EnableEquipmentSlime.Value) return;
            var round = StartOfRound.Instance;
            if (round == null || round.currentLevel == null || ItemPool.IsCompanyScene(round.currentLevel.sceneName)) return;

            bool warnedEmpty = false;
            foreach (var goo in GooSpawner.Live.ToArray())
            {
                if (goo == null || !goo.IsSpawned || goo.isEnemyDead) continue;
                if (goo.Kind != SlimeType.Equipment || goo.AbilityUsedToday) continue;
                // Mark first, even for an empty pool, so a reload on the same day cannot retry.
                goo.AbilityUsedToday = true;
                TryDrop(goo, round, cfg, ref warnedEmpty);
            }
            GrownSlimeStore.Save();
        }

        private static List<PoolCandidate> BuildCandidates()
        {
            var list = new List<PoolCandidate>();
            var terminal = UnityEngine.Object.FindObjectOfType<Terminal>();
            _items = terminal != null ? terminal.buyableItemsList : null;
            if (_items == null) return list;
            for (int i = 0; i < _items.Length; i++)
            {
                var item = _items[i];
                if (item == null || item.spawnPrefab == null) continue;
                if (item.spawnPrefab.GetComponent<GrabbableObject>() == null) continue;
                list.Add(new PoolCandidate(item.itemName ?? "", item.spawnPrefab.name, item.creditsWorth, i));
            }
            return list;
        }

        private static bool TryDrop(BusinessGooAI goo, StartOfRound round, Configuration.PluginConfig cfg, ref bool warnedEmpty)
        {
            try
            {
                var pool = ItemPool.Build(BuildCandidates(), cfg.AllowedItems.Value, cfg.BlockedItems.Value);
                foreach (var name in pool.Unmatched)
                    if (WarnedNames.Add(name))
                        GoodForBusinessPlugin.Log.LogWarning($"[GoodForBusiness] Config item name '{name}' matches no store item.");
                if (pool.Items.Count == 0)
                {
                    if (!warnedEmpty)
                        GoodForBusinessPlugin.Log.LogWarning("[GoodForBusiness] The Equipment Slime item pool is empty. Nothing dropped.");
                    warnedEmpty = true;
                    return false;
                }
                var mode = cfg.SelectionMode.Value;
                int pos = ItemPool.Pick(pool.Items, mode, cfg.PriceWeightFactor.Value, UnityEngine.Random.value);
                if (pos < 0) return false;
                var picked = pool.Items[pos];
                var item = _items![picked.Index];

                var spot = FindSpot(goo, round);
                var obj = UnityEngine.Object.Instantiate(item.spawnPrefab, spot, Quaternion.Euler(0f, UnityEngine.Random.Range(0f, 360f), 0f), round.elevatorTransform);
                var grab = obj.GetComponent<GrabbableObject>();
                grab.isInElevator = true;
                grab.isInShipRoom = true;
                grab.hasHitGround = true;
                grab.reachedFloorTarget = true;
                grab.fallTime = 1f;
                grab.startFallingPosition = obj.transform.localPosition;
                grab.targetFloorPosition = obj.transform.localPosition;
                var no = obj.GetComponent<NetworkObject>();
                no.Spawn();
                grab.SetScrapValue(0);
                if (goo.Sync != null)
                {
                    goo.Sync.SpitItemClientRpc(no);
                    goo.Sync.SetEmotion(SlimeEmotion.Happy, 3f);
                }
                GoodForBusinessPlugin.Log.LogInfo($"[GoodForBusiness] Equipment Slime spat out {item.itemName} (pool {pool.Items.Count}, {mode}).");
                return true;
            }
            catch (Exception e)
            {
                GoodForBusinessPlugin.Log.LogWarning($"[GoodForBusiness] Equipment Slime drop failed: {e.Message}");
                return false;
            }
        }

        private static Vector3 FindSpot(BusinessGooAI goo, StartOfRound round)
        {
            var origin = goo.transform.position;
            var dir = Quaternion.Euler(0f, UnityEngine.Random.Range(0f, 360f), 0f) * Vector3.forward;
            var cand = origin + dir * 1.2f;
            if (Physics.Raycast(cand + Vector3.up * 0.5f, Vector3.down, out var hit, 3f,
                    round.collidersAndRoomMaskAndDefault, QueryTriggerInteraction.Ignore))
            {
                var p = hit.point + Vector3.up * 0.1f;
                if (round.shipInnerRoomBounds == null || round.shipInnerRoomBounds.bounds.Contains(p)) return p;
            }
            return origin + Vector3.up * 0.1f;
        }
    }
}
