using System;
using System.Collections;
using System.Collections.Generic;
using GoodForBusiness.Core;
using GoodForBusiness.Logic;
using GoodForBusiness.Slimes;
using HarmonyLib;
using Unity.Netcode;
using UnityEngine;

namespace GoodForBusiness.Patches
{
    /// <summary>
    /// The crew sells items at the Company desk. A too-big Prospector Slime may return one of them.
    /// The prefix reads the counter before the desk clears it. The postfix starts the spit. Host only.
    /// </summary>
    [HarmonyPatch(typeof(DepositItemsDesk), "SellItemsOnServer")]
    internal static class ProspectorSellPatch
    {
        private struct Sold
        {
            public Item Item;
            public int Value;
            public string Name;
        }

        private static BusinessGooAI? _goo;
        private static Sold? _pick;

        [HarmonyPrefix]
        private static void Prefix(DepositItemsDesk __instance)
        {
            _goo = null;
            _pick = null;
            try { Decide(__instance); }
            catch (Exception e) { GoodForBusinessPlugin.Log.LogWarning($"[GoodForBusiness] Prospector return check failed: {e.Message}"); }
        }

        [HarmonyPostfix]
        private static void Postfix()
        {
            var goo = _goo;
            var pick = _pick;
            _goo = null;
            _pick = null;
            if (goo == null || pick == null) return;
            try { goo.StartCoroutine(Spit(goo, pick.Value)); }
            catch (Exception e) { GoodForBusinessPlugin.Log.LogWarning($"[GoodForBusiness] Prospector return failed: {e.Message}"); }
        }

        private static void Decide(DepositItemsDesk desk)
        {
            var net = NetworkManager.Singleton;
            var cfg = GoodForBusinessPlugin.ModConfig;
            if (net == null || !net.IsServer || !cfg.EnableMod.Value || desk.itemsOnCounter == null) return;
            var round = StartOfRound.Instance;
            int day = round != null && round.gameStats != null ? round.gameStats.daysSpent : 0;
            if (!ProspectorReturn.AllowedToday(GrownSlimeStore.ProspectorReturnDay, day)) return;

            var goos = new List<BusinessGooAI>();
            foreach (var g in GooSpawner.Live)
                if (g != null && g.IsSpawned && !g.isEnemyDead && g.Kind == SlimeType.Prospector && g.IsTooBig) goos.Add(g);
            if (goos.Count == 0) return;

            int sold = desk.itemsOnCounter.Count;
            var eligible = new List<Sold>();
            foreach (var it in desk.itemsOnCounter)
            {
                if (it == null || it.itemProperties == null || it.itemProperties.spawnPrefab == null) continue;
                if (it is RagdollGrabbableObject || HeldItems.IsNeverEat(it)) continue;
                eligible.Add(new Sold { Item = it.itemProperties, Value = it.scrapValue, Name = it.itemProperties.itemName });
            }
            double roll = UnityEngine.Random.value;
            bool should = ProspectorReturn.ShouldReturn(sold, cfg.ProspectorReturnMinItems.Value, cfg.ProspectorReturnChancePerItem.Value, roll);
            if (cfg.DebugLogging.Value)
                GoodForBusinessPlugin.Log.LogInfo($"[GoodForBusiness] Prospector return roll: {sold} item(s) sold, {eligible.Count} eligible, roll {roll:0.00}, returns {should}.");
            if (!should || eligible.Count == 0) return;
            var values = new List<int>();
            foreach (var e in eligible) values.Add(e.Value);
            int idx = ProspectorReturn.Pick(values, cfg.ProspectorReturnTopShare.Value, UnityEngine.Random.value);
            if (idx < 0) return;
            _pick = eligible[idx];
            _goo = goos[UnityEngine.Random.Range(0, goos.Count)];
            // The day is used now, so a second sale in the same delay cannot return another one.
            GrownSlimeStore.ProspectorReturnDay = day;
            GrownSlimeStore.SaveProspectorDay();
        }

        private static IEnumerator Spit(BusinessGooAI goo, Sold sold)
        {
            yield return new WaitForSeconds(3f);
            var round = StartOfRound.Instance;
            if (goo == null || !goo.IsSpawned || goo.isEnemyDead || round == null) yield break;
            if (MadeItemSpit.TrySpit(goo, sold.Item, sold.Value, "Prospector Slime", round))
            {
                GoodForBusinessPlugin.Log.LogInfo($"[GoodForBusiness] Prospector Slime returned {sold.Name} (value {sold.Value}).");
                yield break;
            }
            var landing = EquipmentDrop.FindSpotFor(goo, round, out bool aboard);
            EquipmentDrop.SpitAt(goo, sold.Item, landing, aboard, round, sold.Value);
            GoodForBusinessPlugin.Log.LogInfo($"[GoodForBusiness] Prospector Slime returned {sold.Name} (value {sold.Value}).");
            if (GoodForBusinessPlugin.ModConfig.DebugLogging.Value)
                GoodForBusinessPlugin.Log.LogInfo($"[GoodForBusiness] Prospector Slime return at {goo.transform.position}, item lands at {landing}.");
        }
    }
}
