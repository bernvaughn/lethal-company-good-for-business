using System.Collections.Generic;
using GameNetcodeStuff;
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
        /// <summary>Returns how many eggs hatched.</summary>
        public static int HatchAllOnShip()
        {
            var manager = NetworkManager.Singleton;
            if (manager == null || !manager.IsServer) return 0;
            var round = StartOfRound.Instance;
            var prefab = BabySlimeRegistration.Prefab;
            if (round == null || round.elevatorTransform == null || prefab == null) return 0;

            var counters = new Dictionary<PlayerControllerB, int>();
            var usedSpots = new Dictionary<PlayerControllerB, List<(float X, float Z)>>();
            int hatched = 0;
            var eggs = Object.FindObjectsOfType<SlimeEggItem>();
            foreach (var egg in eggs)
            {
                if (egg == null || !egg.IsSpawned || egg.IsHatching) continue;
                var holder = egg.playerHeldBy;
                bool held = egg.isHeld && holder != null;
                if (!SlimeShape.ShouldHatch(held, held && holder!.isInHangarShipRoom, egg.isInShipRoom, egg.EggType))
                    continue;
                Vector3 spot;
                if (held)
                {
                    counters.TryGetValue(holder!, out int index);
                    if (!usedSpots.TryGetValue(holder!, out var used))
                        usedSpots[holder!] = used = new List<(float X, float Z)>();
                    spot = FindHeldSpot(round, holder!.transform.position, ref index, used);
                    counters[holder!] = index;
                }
                else spot = egg.transform.position;
                Hatch(round, prefab, egg, spot);
                hatched++;
            }
            return hatched;
        }

        private static Vector3 FindHeldSpot(StartOfRound round, Vector3 holderPos, ref int index, List<(float X, float Z)> used)
        {
            var ship = round.elevatorTransform;
            var holderLocal = ship.InverseTransformPoint(holderPos);
            for (int tries = 0; tries < 19; tries++, index++)
            {
                var off = HatchSpots.Offset(index, HatchSpots.Step);
                var cand = (X: holderLocal.x + off.X, Z: holderLocal.z + off.Z);
                if (!HatchSpots.IsFarEnough(cand, used, HatchSpots.MinDistance)) continue;
                var world = ship.TransformPoint(new Vector3(cand.X, holderLocal.y, cand.Z));
                if (Physics.Linecast(holderPos + Vector3.up * 0.5f, world + Vector3.up * 0.5f,
                        round.collidersAndRoomMaskAndDefault, QueryTriggerInteraction.Ignore)) continue;
                if (!Physics.Raycast(world + Vector3.up * 0.5f, Vector3.down, out var hit, 3f,
                        round.collidersAndRoomMaskAndDefault, QueryTriggerInteraction.Ignore)) continue;
                if (round.shipInnerRoomBounds != null && !round.shipInnerRoomBounds.bounds.Contains(hit.point)) continue;
                used.Add(cand);
                index++;
                return hit.point;
            }
            GoodForBusinessPlugin.Log.LogWarning("[GoodForBusiness] No free floor spot for a held egg. Hatching at the holder.");
            return holderPos;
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

            // Same set-up as vanilla gives a ship item it loads from a save: parented to the ship, already landed.
            var go = Object.Instantiate(prefab, spot, Quaternion.Euler(0f, yaw, 0f), round.elevatorTransform);
            var item = go.GetComponent<BabySlimeItem>();
            item.fallTime = 1f;
            item.hasHitGround = true;
            item.isInElevator = true;
            item.isInShipRoom = true;
            var sync = go.GetComponent<SlimeNetworkSync>();
            var cfg = GoodForBusinessPlugin.ModConfig;
            float factor = SlimeSize.Roll(cfg.SizeVariation.Value, Random.value);
            sync.Init(kind, cfg.GrowthCostFor(kind), factor);
            go.GetComponent<NetworkObject>().Spawn();
            item.PlaceInShipClientRpc();

            GoodForBusinessPlugin.Log.LogInfo($"[GoodForBusiness] Egg hatched into a {kind} baby slime (size factor {factor:0.00}) at ship position {local}.");
            egg.HatchClientRpc();
            if (egg.NetworkObject.IsSpawned)
                egg.NetworkObject.Despawn();
        }
    }
}
