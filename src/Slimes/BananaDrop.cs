using System;
using GoodForBusiness.Compat;
using GoodForBusiness.Core;
using GoodForBusiness.Logic;
using Unity.Netcode;
using UnityEngine;

namespace GoodForBusiness.Slimes
{
    /// <summary>
    /// Host only. Each grown Banana Slime spits out bananas when the ship lands on a moon. The bananas are the
    /// Lethal Gorilla banana when we can find it, else the Slime Banana. The host tags each one for GorillaCalm.
    /// </summary>
    internal static class BananaDrop
    {
        public static void OnShipLanded()
        {
            var net = NetworkManager.Singleton;
            var cfg = GoodForBusinessPlugin.ModConfig;
            if (net == null || !net.IsServer || !cfg.EnableMod.Value || !LethalGorilla.Loaded) return;
            var round = StartOfRound.Instance;
            if (round == null || round.currentLevel == null || ItemPool.IsCompanyScene(round.currentLevel.sceneName)) return;

            foreach (var goo in GooSpawner.Live.ToArray())
            {
                if (goo == null || !goo.IsSpawned || goo.isEnemyDead) continue;
                if (goo.Kind != SlimeType.Banana || goo.AbilityUsedToday) continue;
                goo.AbilityUsedToday = true; // mark first, so a reload on the same day cannot retry
                try { Drop(goo, round, cfg); }
                catch (Exception e) { GoodForBusinessPlugin.Log.LogWarning($"[GoodForBusiness] Banana Slime drop failed: {e.Message}"); }
            }
            GrownSlimeStore.Save();
        }

        private static void Drop(BusinessGooAI goo, StartOfRound round, Configuration.PluginConfig cfg)
        {
            int count = BananaRules.BananasFor(cfg.BananasPerSizeStage.Value, goo.SizeStage.Value);
            if (count <= 0) return;
            var gorillaBanana = LethalGorilla.BananaItem();
            GameObject? prefab = gorillaBanana != null ? gorillaBanana.spawnPrefab : SlimeBananaRegistration.Prefab;
            if (prefab == null)
            {
                GoodForBusinessPlugin.Log.LogWarning("[GoodForBusiness] No banana to spit out: no Lethal Gorilla banana and no Slime Banana.");
                return;
            }
            for (int i = 0; i < count; i++) SpitOne(goo, round, prefab, cfg, i + 1, count, gorillaBanana == null);
        }

        private static void SpitOne(BusinessGooAI goo, StartOfRound round, GameObject prefab, Configuration.PluginConfig cfg, int n, int count, bool slimeBanana)
        {
            var origin = goo.transform.position;
            bool aboard = round.shipInnerRoomBounds != null && ShipClearance.InShip(origin);
            var body = origin + Vector3.up * 0.4f;
            float radius = EquipmentDrop.BodyRadius(goo);
            var landing = EquipmentDrop.FindSpot(origin, body, radius, aboard, round, out _);
            Transform? parent = aboard ? round.elevatorTransform : RoundManager.Instance != null ? RoundManager.Instance.spawnedScrapContainer : null;
            var obj = UnityEngine.Object.Instantiate(prefab, body, Quaternion.Euler(0f, UnityEngine.Random.Range(0f, 360f), 0f), parent);
            var grab = obj.GetComponent<GrabbableObject>();
            var no = obj.GetComponent<NetworkObject>();
            if (grab == null || no == null)
            {
                UnityEngine.Object.Destroy(obj);
                return;
            }
            grab.isInElevator = aboard;
            grab.isInShipRoom = aboard;
            no.Spawn();
            grab.SetScrapValue(0);
            GorillaCalm.Tag(no.NetworkObjectId);

            var toward = landing - origin;
            toward.y = 0f;
            var start = origin + Vector3.up * (0.8f * EquipmentDrop.BodyHeight(goo)) + (toward.sqrMagnitude > 1e-4f ? toward.normalized : Vector3.zero) * (0.3f * radius);
            var startLocal = parent != null ? parent.InverseTransformPoint(start) : start;
            var landingLocal = parent != null ? parent.InverseTransformPoint(landing) : landing;
            if (goo.Sync != null)
            {
                goo.Sync.SpitItemClientRpc(no, startLocal, landingLocal, aboard, 0, true);
                float show = SpitArc.Duration(Vector3.Distance(start, landing)) + SlimeDance.Seconds;
                goo.BeginSpitShow(show);
                goo.Sync.HoldHappy(show);
            }
            if (cfg.DebugLogging.Value)
                GoodForBusinessPlugin.Log.LogInfo($"[GoodForBusiness] Banana Slime at {origin} spat banana {n} of {count} ({(slimeBanana ? "Slime Banana" : "Lethal Gorilla banana")}) to {landing}.");
        }
    }
}
