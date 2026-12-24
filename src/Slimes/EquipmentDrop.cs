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
                foreach (var name in ItemPool.WarnableUnmatched(pool.Unmatched))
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

                var origin = goo.transform.position;
                bool aboard = round.shipInnerRoomBounds != null && round.shipInnerRoomBounds.bounds.Contains(origin);
                var body = origin + Vector3.up * 0.4f;
                float radius = BodyRadius(goo);
                var landing = FindSpot(origin, body, radius, aboard, round, out int index);
                Transform? parent = aboard ? round.elevatorTransform : RoundManager.Instance != null ? RoundManager.Instance.spawnedScrapContainer : null;
                var obj = UnityEngine.Object.Instantiate(item.spawnPrefab, body, Quaternion.Euler(0f, UnityEngine.Random.Range(0f, 360f), 0f), parent);
                var grab = obj.GetComponent<GrabbableObject>();
                grab.isInElevator = aboard;
                grab.isInShipRoom = aboard;
                var no = obj.GetComponent<NetworkObject>();
                no.Spawn();
                grab.SetScrapValue(0);
                var startLocal = parent != null ? parent.InverseTransformPoint(body) : body;
                var landingLocal = parent != null ? parent.InverseTransformPoint(landing) : landing;
                if (goo.Sync != null)
                {
                    goo.Sync.SpitItemClientRpc(no, startLocal, landingLocal, aboard);
                    goo.Sync.SetEmotion(SlimeEmotion.Happy, 3f);
                }
                if (cfg.DebugLogging.Value)
                    GoodForBusinessPlugin.Log.LogInfo($"[GoodForBusiness] Equipment Slime at {origin}, body radius {radius:0.00}, aboard {aboard}, item lands at {landing} ({(index >= 0 ? "candidate " + index : "fallback")}).");
                GoodForBusinessPlugin.Log.LogInfo($"[GoodForBusiness] Equipment Slime spat out {item.itemName} (pool {pool.Items.Count}, {mode}).");
                return true;
            }
            catch (Exception e)
            {
                GoodForBusinessPlugin.Log.LogWarning($"[GoodForBusiness] Equipment Slime drop failed: {e.Message}");
                return false;
            }
        }

        /// <summary>Horizontal radius of the slime's visible body, so the item lands outside it at any size.</summary>
        private static float BodyRadius(BusinessGooAI goo)
        {
            float r = 0f;
            foreach (var rend in goo.GetComponentsInChildren<Renderer>())
            {
                if (rend == null || !rend.enabled) continue;
                var e = rend.bounds.extents;
                r = Mathf.Max(r, Mathf.Max(e.x, e.z));
            }
            if (r <= 0f)
                r = 0.5f * SizeConfig.StageScale(goo.SizeStage.Value) * (goo.Sync != null ? goo.Sync.PersonalSize : 1f);
            return r;
        }

        /// <summary>Picks the nearest visible floor spot beside the slime. Falls back to the floor under the slime.</summary>
        private static Vector3 FindSpot(Vector3 origin, Vector3 body, float radius, bool aboard, StartOfRound round, out int index)
        {
            int mask = round.collidersAndRoomMaskAndDefault;
            var cands = DropSpots.Candidates(UnityEngine.Random.Range(0f, 360f), DropSpots.RadiiFor(radius));
            for (int i = 0; i < cands.Count; i++)
            {
                var from = new Vector3(origin.x + cands[i].x, origin.y + 1.2f, origin.z + cands[i].z);
                if (!Physics.Raycast(from, Vector3.down, out var hit, 2.5f, mask, QueryTriggerInteraction.Ignore)) continue;
                if (hit.normal.y <= 0.7f || !DropSpots.IsSameLevel(hit.point.y, origin.y)) continue;
                var spot = hit.point + Vector3.up * 0.05f;
                if (aboard && round.shipInnerRoomBounds != null && !round.shipInnerRoomBounds.bounds.Contains(spot)) continue;
                if (Physics.Linecast(body, spot + Vector3.up * 0.3f, round.collidersAndRoomMask, QueryTriggerInteraction.Ignore)) continue;
                if (Physics.CheckSphere(spot + Vector3.up * 0.25f, 0.15f, round.collidersAndRoomMask, QueryTriggerInteraction.Ignore)) continue;
                index = i;
                return spot;
            }
            index = -1;
            if (Physics.Raycast(body, Vector3.down, out var under, 2f, mask, QueryTriggerInteraction.Ignore))
                return under.point + Vector3.up * 0.05f;
            return origin + Vector3.up * 0.05f;
        }
    }
}
