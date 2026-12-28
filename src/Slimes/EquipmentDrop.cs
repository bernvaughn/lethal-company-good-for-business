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
            if (net == null || !net.IsServer || !cfg.EnableMod.Value) return;
            var round = StartOfRound.Instance;
            if (round == null || round.currentLevel == null || ItemPool.IsCompanyScene(round.currentLevel.sceneName)) return;

            bool warnedEmpty = false;
            foreach (var goo in GooSpawner.Live.ToArray())
            {
                if (goo == null || !goo.IsSpawned || goo.isEnemyDead) continue;
                if (goo.Kind != SlimeType.Equipment || goo.AbilityUsedToday) continue;
                // Mark first, even for an empty pool, so a reload on the same day cannot retry.
                goo.AbilityUsedToday = true;
                var slime = goo;
                PendingSpits.Add(slime, () => { bool w = false; TryDrop(slime, round, cfg, ref w); });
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
                int stage = goo.SizeStage.Value;
                float factor = StageBonus.PriceFactorFor(cfg.PriceWeightFactorPerSizeStage.Value, cfg.PriceWeightFactor.Value, stage);
                int pos = ItemPool.Pick(pool.Items, mode, factor, UnityEngine.Random.value);
                if (pos < 0) return false;
                var picked = pool.Items[pos];
                var item = _items![picked.Index];
                if (TryStartStorage(goo, item, round, cfg, pool.Items.Count, mode)) return true;
                DropOnFloor(goo, item, round, cfg, pool.Items.Count, mode);
                return true;
            }
            catch (Exception e)
            {
                GoodForBusinessPlugin.Log.LogWarning($"[GoodForBusiness] Equipment Slime drop failed: {e.Message}");
                return false;
            }
        }

        private static StorageInput Input(BusinessGooAI goo, StartOfRound round, Configuration.PluginConfig cfg, GrabbableObject? prefab, float elapsed, out object? unit)
        {
            unit = null;
            bool on = cfg.UseSelfSortingStorage.Value;
            bool loaded = Compat.SelfSortingStorage.Usable;
            bool found = loaded && Compat.SelfSortingStorage.TryFindUnit(out unit);
            bool aboard = round.shipInnerRoomBounds != null && goo.AboardNow(round);
            string? refuse = null;
            int slot = -1;
            if (found && prefab != null && !Compat.SelfSortingStorage.TryCheck(unit!, prefab, out slot, out refuse))
                found = false;
            return new StorageInput(on, loaded, found, aboard, goo.IsTooBig, refuse, slot, elapsed);
        }

        /// <summary>Re-runs the storage rules for a running errand. True when the item may still go in.</summary>
        internal static bool Recheck(BusinessGooAI goo, object unit, GrabbableObject item, float elapsed, out string reason, out int slot)
        {
            var round = StartOfRound.Instance;
            slot = -1;
            reason = "no round";
            if (round == null) return false;
            var cfg = GoodForBusinessPlugin.ModConfig;
            bool found = unit is UnityEngine.Object o && o != null;
            string? refuse = null;
            if (found && !Compat.SelfSortingStorage.TryCheck(unit, item, out slot, out refuse)) found = false;
            var input = new StorageInput(cfg.UseSelfSortingStorage.Value, Compat.SelfSortingStorage.Usable, found,
                goo.AboardNow(round), goo.IsTooBig, refuse, slot, elapsed);
            return StorageRules.Decide(input, out reason) == StorageChoice.Storage;
        }

        private static bool TryStartStorage(BusinessGooAI goo, Item item, StartOfRound round, Configuration.PluginConfig cfg, int poolCount, SelectionMode mode)
        {
            var prefab = item.spawnPrefab.GetComponent<GrabbableObject>();
            var input = Input(goo, round, cfg, prefab, 0f, out var unit);
            if (StorageRules.Decide(input, out var reason) != StorageChoice.Storage)
            {
                if (!StorageRules.IsSilent(input)) LogFallback(cfg, reason);
                return false;
            }
            float radius = BodyRadius(goo);
            if (!ShipClearance.FindClearSpot(Compat.SelfSortingStorage.FrontPoint(unit!), radius, goo.ProbeHeight, goo.transform, null, 0f, out var goal))
            {
                LogFallback(cfg, "storage not reachable");
                return false;
            }
            goo.BeginErrand(new StorageErrand(goo, item, unit!, goal, poolCount, mode));
            if (cfg.DebugLogging.Value)
                GoodForBusinessPlugin.Log.LogInfo($"[GoodForBusiness] Equipment Slime is taking {item.itemName} to the storage at {goal}.");
            return true;
        }

        internal static void LogFallback(Configuration.PluginConfig cfg, string reason)
        {
            if (cfg.DebugLogging.Value)
                GoodForBusinessPlugin.Log.LogInfo($"[GoodForBusiness] Equipment Slime: storage skipped ({reason}), item dropped beside the slime.");
        }

        /// <summary>The floor path: the item lands beside the slime.</summary>
        internal static void DropOnFloor(BusinessGooAI goo, Item item, StartOfRound round, Configuration.PluginConfig cfg, int poolCount, SelectionMode mode)
        {
            if (MadeItemSpit.TrySpit(goo, item, 0, "Equipment Slime", round))
            {
                GoodForBusinessPlugin.Log.LogInfo($"[GoodForBusiness] Equipment Slime spat out {item.itemName} (pool {poolCount}, {mode}).");
                return;
            }
            var origin = goo.transform.position;
            bool aboard = round.shipInnerRoomBounds != null && ShipClearance.InShip(origin);
            var body = origin + Vector3.up * 0.4f;
            float radius = BodyRadius(goo);
            var landing = FindSpot(origin, body, radius, aboard, round, out int index);
            SpitAt(goo, item, landing, aboard, round);
            if (cfg.DebugLogging.Value)
                GoodForBusinessPlugin.Log.LogInfo($"[GoodForBusiness] Equipment Slime at {origin}, body radius {radius:0.00}, aboard {aboard}, item lands at {landing} ({(index >= 0 ? "candidate " + index : "fallback")}).");
            GoodForBusinessPlugin.Log.LogInfo($"[GoodForBusiness] Equipment Slime spat out {item.itemName} (pool {poolCount}, {mode}).");
        }

        /// <summary>Spawns the item and sends the spit arc, the sound and the happy dance. Returns the item.</summary>
        internal static GrabbableObject SpitAt(BusinessGooAI goo, Item item, Vector3 landing, bool aboard, StartOfRound round, int scrapValue = 0, bool happy = true)
            => SpitPrefab(goo, item.spawnPrefab, landing, aboard, round, scrapValue, null, happy);

        /// <summary>Same as <see cref="SpitAt"/>, for a network prefab. The prefab must hold a GrabbableObject and a NetworkObject.</summary>
        internal static GrabbableObject SpitPrefab(BusinessGooAI goo, GameObject prefab, Vector3 landing, bool aboard, StartOfRound round, int scrapValue = 0, Action<GrabbableObject>? beforeRpc = null, bool happy = true, bool mark = true, float peak = 0f, bool credit = false)
        {
            var origin = goo.transform.position;
            var body = origin + Vector3.up * 0.4f;
            float radius = BodyRadius(goo);
            Transform? parent = aboard ? round.elevatorTransform : RoundManager.Instance != null ? RoundManager.Instance.spawnedScrapContainer : null;
            var obj = UnityEngine.Object.Instantiate(prefab, body, Quaternion.Euler(0f, UnityEngine.Random.Range(0f, 360f), 0f), parent);
            var grab = obj.GetComponent<GrabbableObject>();
            grab.isInElevator = aboard;
            grab.isInShipRoom = aboard;
            // An item a slime makes outdoors wears the mark, so a Forager brings it home. Chips and ship-floor spits do not.
            if (mark && !aboard) SlimeMade.Mark(grab);
            var no = obj.GetComponent<NetworkObject>();
            no.Spawn();
            grab.SetScrapValue(scrapValue);
            beforeRpc?.Invoke(grab);
            // Start at the top-front of the body, outside the mesh, so the item is seen leaving the slime.
            var toward = landing - origin;
            toward.y = 0f;
            var start = origin + Vector3.up * (0.8f * BodyHeight(goo)) + (toward.sqrMagnitude > 1e-4f ? toward.normalized : Vector3.zero) * (0.3f * radius);
            var startLocal = parent != null ? parent.InverseTransformPoint(start) : start;
            var landingLocal = parent != null ? parent.InverseTransformPoint(landing) : landing;
            if (goo.Sync != null)
            {
                goo.Sync.SpitItemClientRpc(no, startLocal, landingLocal, aboard, scrapValue, happy, peak, credit);
                float show = SpitArc.Duration(Vector3.Distance(start, landing)) + (happy ? SlimeDance.Seconds : 0f);
                goo.BeginSpitShow(show);
                if (happy) goo.Sync.HoldHappy(show);
            }
            return grab;
        }

        internal static Vector3 FindSpotFor(BusinessGooAI goo, StartOfRound round, out bool aboard)
        {
            var origin = goo.transform.position;
            aboard = round.shipInnerRoomBounds != null && ShipClearance.InShip(origin);
            return FindSpot(origin, origin + Vector3.up * 0.4f, BodyRadius(goo), aboard, round, out _);
        }

        /// <summary>
        /// A spot for a bag that a player must reach: walkable ground (nav mesh or probe), dry, outside walls, never a ship collider or the
        /// roof. No 60 m fall-back: with no spot it returns false and the caller tries again later.
        /// </summary>
        internal static bool TryFindGroundSpotFor(BusinessGooAI goo, StartOfRound round, out Vector3 spot, out bool aboard)
        {
            var origin = goo.transform.position;
            aboard = round.shipInnerRoomBounds != null && ShipClearance.InShip(origin);
            spot = default;
            float radius = BodyRadius(goo);
            int mask = FloorMask.Of(round);
            var ship = round.elevatorTransform;
            var cands = DropSpots.Candidates(UnityEngine.Random.Range(0f, 360f), DropSpots.RadiiFor(radius));
            for (int i = 0; i < cands.Count; i++)
            {
                var from = new Vector3(origin.x + cands[i].x, origin.y + 1.5f, origin.z + cands[i].z);
                if (!Physics.Raycast(from, Vector3.down, out var hit, 4f, mask, QueryTriggerInteraction.Ignore)) continue;
                if (hit.normal.y <= 0.7f || !DropSpots.IsSameLevel(hit.point.y, origin.y)) continue;
                if (ship != null && !aboard && hit.collider.transform.IsChildOf(ship)) continue;
                var p = hit.point + Vector3.up * 0.05f;
                if (aboard && round.shipInnerRoomBounds != null && !ShipClearance.InShip(p)) continue;
                if (!aboard && !ProbedGround.Sample(hit.point, 0.8f, out _)) continue;
                if (WaterSurface.TryFind(hit.point, hit.point.y, out _)) continue;
                if (!aboard && BuildingProbe.Blocked(hit.point, 0.3f, goo.transform, out _)) continue;
                if (Physics.Linecast(origin + Vector3.up * 0.4f, p + Vector3.up * 0.3f, round.collidersAndRoomMask, QueryTriggerInteraction.Ignore)) continue;
                if (Physics.CheckSphere(p + Vector3.up * 0.25f, 0.15f, round.collidersAndRoomMask, QueryTriggerInteraction.Ignore)) continue;
                spot = p;
                return true;
            }
            return false;
        }

        internal static float BodyHeight(BusinessGooAI goo)
        {
            float h = 0f;
            foreach (var rend in goo.GetComponentsInChildren<Renderer>())
            {
                if (rend == null || !rend.enabled) continue;
                h = Mathf.Max(h, rend.bounds.max.y - goo.transform.position.y);
            }
            return h > 0.1f ? h : 0.5f;
        }

        /// <summary>Horizontal radius of the slime's visible body, so the item lands outside it at any size.</summary>
        internal static float BodyRadius(BusinessGooAI goo)
        {
            // The stage radius times the fill, so a swell or squash never changes it.
            var hop = goo.GetComponent<SlimeHopper>();
            if (hop != null) return hop.Radius;
            float r = 0f;
            foreach (var rend in goo.GetComponentsInChildren<Renderer>())
            {
                if (rend == null || !rend.enabled) continue;
                var e = rend.bounds.extents;
                r = Mathf.Max(r, Mathf.Max(e.x, e.z));
            }
            if (r <= 0f)
                r = SizeConfig.WorldRadius(goo.SizeStage.Value, goo.Sync != null ? goo.Sync.PersonalSize : 1f);
            return r;
        }

        /// <summary>Picks the nearest visible floor spot beside the slime. Falls back to the floor under the slime.</summary>
        internal static Vector3 FindSpot(Vector3 origin, Vector3 body, float radius, bool aboard, StartOfRound round, out int index)
        {
            int mask = round.collidersAndRoomMaskAndDefault;
            var cands = DropSpots.Candidates(UnityEngine.Random.Range(0f, 360f), DropSpots.RadiiFor(radius));
            for (int i = 0; i < cands.Count; i++)
            {
                var from = new Vector3(origin.x + cands[i].x, origin.y + 1.2f, origin.z + cands[i].z);
                if (!Physics.Raycast(from, Vector3.down, out var hit, 2.5f, mask, QueryTriggerInteraction.Ignore)) continue;
                if (hit.normal.y <= 0.7f || !DropSpots.IsSameLevel(hit.point.y, origin.y)) continue;
                var spot = hit.point + Vector3.up * 0.05f;
                if (aboard && round.shipInnerRoomBounds != null && !ShipClearance.InShip(spot)) continue;
                if (Physics.Linecast(body, spot + Vector3.up * 0.3f, round.collidersAndRoomMask, QueryTriggerInteraction.Ignore)) continue;
                if (Physics.CheckSphere(spot + Vector3.up * 0.25f, 0.15f, round.collidersAndRoomMask, QueryTriggerInteraction.Ignore)) continue;
                index = i;
                return spot;
            }
            index = -1;
            // The floor below the slime, as far down as the game's own fall for dropped items looks. No floor: at the slime's feet.
            if (Physics.Raycast(body, Vector3.down, out var under, 60f, mask, QueryTriggerInteraction.Ignore))
                return under.point + Vector3.up * 0.05f;
            return origin + Vector3.up * 0.05f;
        }
    }
}
