using GoodForBusiness.Core;
using GoodForBusiness.Logic;
using GoodForBusiness.Slimes;
using Unity.Netcode;
using UnityEngine;

namespace GoodForBusiness.Egg
{
    /// <summary>Host only. Turns every egg in the ship into a baby slime.</summary>
    public static class EggHatcher
    {
        public static void HatchAllOnShip()
        {
            var manager = NetworkManager.Singleton;
            if (manager == null || !manager.IsServer) return;
            var round = StartOfRound.Instance;
            var prefab = BabySlimeRegistration.Prefab;
            if (round == null || round.elevatorTransform == null || prefab == null) return;

            var eggs = Object.FindObjectsOfType<SlimeEggItem>();
            foreach (var egg in eggs)
            {
                if (egg == null || !egg.IsSpawned || egg.IsHatching) continue;
                var holder = egg.playerHeldBy;
                bool held = egg.isHeld && holder != null;
                if (!SlimeShape.ShouldHatch(held, held && holder!.isInHangarShipRoom, egg.isInShipRoom, egg.EggType))
                    continue;
                Hatch(round, prefab, egg, held ? holder!.transform.position : egg.transform.position);
            }
        }

        private static void Hatch(StartOfRound round, GameObject prefab, SlimeEggItem egg, Vector3 spot)
        {
            var kind = egg.EggType;
            // Rest the flat bottom on the floor.
            var origin = spot + Vector3.up * 0.5f;
            if (Physics.Raycast(origin, Vector3.down, out var hit, 3f, round.collidersAndRoomMaskAndDefault, QueryTriggerInteraction.Ignore))
                spot = hit.point;
            var local = round.elevatorTransform.InverseTransformPoint(spot);
            float yaw = Random.Range(0f, 360f);

            var go = Object.Instantiate(prefab, spot, Quaternion.identity);
            var sync = go.GetComponent<SlimeNetworkSync>();
            var cfg = GoodForBusinessPlugin.ModConfig;
            sync.Init(kind, local, yaw, Growth.CostFor(kind, cfg.EquipmentSlimeGrowthCost.Value, cfg.BeeLoverSlimeGrowthCost.Value));
            go.GetComponent<NetworkObject>().Spawn();

            GoodForBusinessPlugin.Log.LogInfo($"[GoodForBusiness] Egg hatched into a {kind} baby slime at ship position {local}.");
            egg.HatchClientRpc();
            if (egg.NetworkObject.IsSpawned)
                egg.NetworkObject.Despawn();
        }
    }
}
