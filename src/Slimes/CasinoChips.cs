using System;
using GameNetcodeStuff;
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
                if (cfg.CasinoVisitCasino.Value)
                {
                    // The bag is made at the casino entrance, where a player can pick it up. The runner spits it once the slime has stopped there.
                    goo.CasinoChipPending = true;
                    if (ModLog.DebugOn) ModLog.DebugEvery("Casino Slime: the chips bag waits until it has stopped at the casino entrance.");
                    continue;
                }
                // The chips come once the slime has landed, never during its launch flight.
                var slime = goo;
                void Attempt()
                {
                    try { if (!Spit(slime, round, cfg)) PendingSpits.Add(slime, Attempt, true, 1f); } // no ground spot yet: try again in a second
                    catch (Exception e) { ModLog.WarnEvery($"Casino Slime chip failed: {e.Message}"); }
                }
                PendingSpits.Add(slime, Attempt, true);
            }
            GrownSlimeStore.Save();
        }

        /// <summary>Host only. Called by the runner: the bag lands on the ground at <paramref name="landing"/> (in front of the casino), or beside the slime when null.</summary>
        internal static void SpitFromRunner(BusinessGooAI goo, Vector3? landing, ChipSpotRule rule = ChipSpotRule.None, Vector3? startOverride = null, Vector3? fallback = null)
        {
            var round = StartOfRound.Instance;
            if (round == null) return;
            goo.CasinoChipPending = false;
            var cfg = GoodForBusinessPlugin.ModConfig;
            var slime = goo;
            void Attempt()
            {
                try { if (!Spit(slime, round, cfg, landing, rule, startOverride, fallback)) PendingSpits.Add(slime, Attempt, true, 1f); }
                catch (Exception e) { ModLog.WarnEvery($"Casino Slime chip failed: {e.Message}"); }
            }
            Attempt();
        }

        /// <summary>Highest solid surface of the column at x/z under startY (rays down and up on the visible colliders). Items, enemies and players do not count.</summary>
        internal static bool Surface(float x, float z, float startY, out float y)
        {
            y = 0f;
            var round = StartOfRound.Instance;
            int mask = round != null ? round.collidersAndRoomMaskAndDefault : Physics.DefaultRaycastLayers;
            var hits = new System.Collections.Generic.List<(float y, float normalY)>();
            foreach (var h in Physics.RaycastAll(new Vector3(x, startY, z), Vector3.down, 8f, mask, QueryTriggerInteraction.Ignore))
            {
                hits.Add((h.point.y, h.normal.y));
                foreach (var u in Physics.RaycastAll(h.point + Vector3.up * 0.05f, Vector3.up, 2.1f, mask, QueryTriggerInteraction.Ignore))
                    hits.Add((u.point.y, u.normal.y));
            }
            return CasinoChipSpot.PickSurface(hits, startY, out y);
        }

        /// <summary>Host only. After the toss, checks the bag rests on the visible surface; a bag below it (or still falling) is moved and logged.</summary>
        internal static System.Collections.IEnumerator SettleCheck(BusinessGooAI goo, GrabbableObject grab, Vector3 landing, Vector3 fallback, float dist)
        {
            yield return new WaitForSeconds(SpitArc.Duration(dist) + 1.5f);
            if (grab == null || grab.isHeld || grab.isHeldByEnemy || goo == null || goo.Sync == null) yield break;
            float offset = grab.itemProperties != null ? grab.itemProperties.verticalOffset : 0f;
            var p = grab.transform.position;
            float startY = landing.y + 2.5f;
            bool have = Surface(p.x, p.z, Mathf.Max(startY, p.y + 0.5f), out float surfY);
            bool falling = !grab.reachedFloorTarget || !grab.hasHitGround;
            if (have && !CasinoChipSpot.SettledWrong(p.y - offset, surfY, falling)) yield break;
            if (!have && !falling && p.y - offset >= landing.y - CasinoChipSpot.SettleTolerance) yield break;
            // Under the surface (or no visible surface at its own spot): move to the surface at the same spot, else to the fallback point.
            var to = have && Mathf.Abs(surfY - landing.y) <= CasinoChipSpot.HeightTolerance
                ? new Vector3(p.x, surfY, p.z) : fallback;
            goo.Sync.PlaceItemClientRpc(grab.NetworkObject, to + Vector3.up * offset);
            if (ModLog.DebugOn) ModLog.Debug($"Casino Slime: chips bag was below the surface (bag y {p.y - offset:0.00}, surface y {(have ? surfY.ToString("0.00", System.Globalization.CultureInfo.InvariantCulture) : "none")}); moved to ({to.x:0.0}, {to.y:0.0}, {to.z:0.0}).");
        }

        /// <summary>True when done (spat or given up); false when no walkable ground spot was found yet.</summary>
        private static bool Spit(BusinessGooAI goo, StartOfRound round, Configuration.PluginConfig cfg, Vector3? fixedLanding = null, ChipSpotRule rule = ChipSpotRule.None, Vector3? startOverride = null, Vector3? fallback = null)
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
                    ModLog.Warn("The Lethal Casino Chips item was not found. Casino Slimes spit the Lucky Chip instead.");
                }
                prefab = LuckyChipRegistration.Prefab;
            }
            if (prefab == null)
            {
                ModLog.WarnEvery("No chip to spit out: no Lethal Casino Chips and no Lucky Chip.");
                return true;
            }
            Vector3 landing;
            bool aboard = false;
            if (fixedLanding.HasValue) landing = fixedLanding.Value;
            else if (!EquipmentDrop.TryFindGroundSpotFor(goo, round, out landing, out aboard)) return false;
            bool isCasino = casino != null && prefab == casino;
            var spat = EquipmentDrop.SpitPrefab(goo, prefab, landing, aboard, round, value, grab =>
            {
                if (!isCasino || goo.Sync == null) return;
                LethalCasino.MarkChip(grab);
                SlimeNetworkSync.EnsureChipScan(grab, value);
                LateJoinResend.RecordChip(grab);
                goo.Sync.CasinoChipClientRpc(grab.NetworkObject, value);
            }, mark: false, startOverride: startOverride);
            if (isCasino && rule != ChipSpotRule.None && goo.Sync != null)
            {
                goo.Sync.CasinoChipTipClientRpc((int)rule);
                var from = startOverride ?? goo.transform.position;
                goo.Sync.StartCoroutine(SettleCheck(goo, spat, landing, fallback ?? landing, Vector3.Distance(from, landing)));
            }
            if (ModLog.DebugOn)
                ModLog.Debug($"Casino Slime spat a {(isCasino ? "casino Chips bag" : "Lucky Chip")} worth {value} (stage {stage}, range {range.Min}-{range.Max}) to {landing}.");
            return true;
        }

        private static readonly System.Collections.Generic.List<LuckyChips.RecentBag> LuckyBags = new System.Collections.Generic.List<LuckyChips.RecentBag>();

        /// <summary>Forget the recent lucky bags (new round).</summary>
        internal static void ResetLucky() => LuckyBags.Clear();

        /// <summary>The result of <see cref="PayLucky"/> for the one-line log.</summary>
        internal readonly struct LuckyPay
        {
            public readonly bool Merged, Placed;
            public readonly int BagValue;
            public readonly Vector3 Pos;
            public LuckyPay(bool merged, bool placed, int bagValue, Vector3 pos) { Merged = merged; Placed = placed; BagValue = bagValue; Pos = pos; }
        }

        private static GrabbableObject? FindBag(ulong id)
        {
            var net = NetworkManager.Singleton;
            if (net == null || !net.SpawnManager.SpawnedObjects.TryGetValue(id, out var no) || no == null) return null;
            return no.GetComponent<GrabbableObject>();
        }

        private static bool BagOnFloor(ulong id)
        {
            var g = FindBag(id);
            return g != null && g.NetworkObject.IsSpawned && !g.isHeld && !g.isHeldByEnemy && g.hasHitGround && g.scrapValue > 0;
        }

        /// <summary>
        /// Host only. A lucky feed pays <paramref name="chips"/> as a casino Chips bag near the feeder: added to this slime's recent bag
        /// when one lies close, else spat in a short arc onto a visible surface within 2 m of the feeder. No HUD tip.
        /// Returns Placed false when no spot was found (the caller keeps the chips as growth).
        /// </summary>
        internal static LuckyPay PayLucky(BusinessGooAI goo, GameObject chipPrefab, PlayerControllerB feeder, int chips)
        {
            var none = new LuckyPay(false, false, 0, default);
            var round = StartOfRound.Instance;
            if (round == null || goo.Sync == null || chips <= 0) return none;
            float now = Time.time;
            LuckyChips.Prune(LuckyBags, now);
            var fp = feeder.transform.position;
            int m = LuckyChips.PickMerge(LuckyBags, goo.NetworkObjectId, now, (fp.x, fp.z), BagOnFloor);
            if (m >= 0)
            {
                var bag = FindBag(LuckyBags[m].BagId);
                if (bag != null)
                {
                    int total = bag.scrapValue + chips;
                    bag.SetScrapValue(total);
                    SlimeNetworkSync.EnsureChipScan(bag, total);
                    goo.Sync.LuckyChipsAddedClientRpc(bag.NetworkObject, total);
                    goo.Celebrate(DanceReason.ItemMade);
                    return new LuckyPay(true, true, total, bag.transform.position);
                }
            }

            bool aboard = ShipClearance.InShip(fp);
            var slimes = new System.Collections.Generic.List<(float x, float z, float r)>();
            foreach (var other in GooSpawner.Live)
            {
                if (other == null || !other.IsSpawned || other.isEnemyDead) continue;
                var op = other.transform.position;
                slimes.Add((op.x, op.z, EquipmentDrop.BodyRadius(other)));
            }
            var mouth = goo.transform.position + Vector3.up * 0.8f;
            Vector3 spot = default;
            bool found = false;
            var sp = goo.transform.position;
            foreach (var c in LuckyChips.SpotCandidates((fp.x, fp.z), (sp.x, sp.z)))
            {
                if (!Surface(c.x, c.z, fp.y + 2.5f, out float y) || Mathf.Abs(y - fp.y) > 1f) continue;
                var p = new Vector3(c.x, y, c.z);
                if (!UnityEngine.AI.NavMesh.SamplePosition(p, out _, 0.5f, UnityEngine.AI.NavMesh.AllAreas)) continue;
                if (!CasinoChipSpot.ClearOfSlimes((c.x, c.z), slimes)) continue;
                if (Physics.Linecast(mouth, p + Vector3.up * 0.3f, round.collidersAndRoomMaskAndDefault, QueryTriggerInteraction.Ignore)) continue;
                spot = p; found = true; break;
            }
            if (!found && Surface(fp.x, fp.z, fp.y + 2.5f, out float fy) && Mathf.Abs(fy - fp.y) <= 1f)
            {
                spot = new Vector3(fp.x, fy, fp.z); found = true;
            }
            if (!found) return none;

            var spat = EquipmentDrop.SpitPrefab(goo, chipPrefab, spot, aboard, round, chips, grab =>
            {
                LethalCasino.MarkChip(grab);
                SlimeNetworkSync.EnsureChipScan(grab, chips);
                LateJoinResend.RecordChip(grab);
                goo.Sync.CasinoChipClientRpc(grab.NetworkObject, chips);
            }, mark: false, happy: true);
            LuckyBags.Add(new LuckyChips.RecentBag(spat.NetworkObject.NetworkObjectId, goo.NetworkObjectId, now, spot.x, spot.z));
            goo.Sync.StartCoroutine(SettleCheck(goo, spat, spot, new Vector3(fp.x, spot.y, fp.z), Vector3.Distance(sp, spot)));
            return new LuckyPay(false, true, chips, spot);
        }
    }
}
