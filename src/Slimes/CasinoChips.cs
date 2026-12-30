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
        private static System.Collections.IEnumerator SettleCheck(BusinessGooAI goo, GrabbableObject grab, Vector3 landing, Vector3 fallback, float dist)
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
    }
}
