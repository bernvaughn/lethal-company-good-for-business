using System.Collections.Generic;
using System.Linq;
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
        public static int HatchAllOnShip() => HatchAllOnShip(out _);

        /// <summary><paramref name="tipShown"/> is true when the host sent a new-kind tip for this batch.</summary>
        public static int HatchAllOnShip(out bool tipShown, bool ignoreGate = false, bool dueOnly = false)
        {
            tipShown = false;
            var manager = NetworkManager.Singleton;
            if (manager == null || !manager.IsServer) return 0;
            if (SessionGate.HatchNow(SessionGateHost.Closed, ignoreGate) == HatchStep.Wait)
            {
                ModLog.Debug(SessionGate.HatchWaitsLine(Object.FindObjectsOfType<SlimeEggItem>().Length));
                return 0;
            }
            var round = StartOfRound.Instance;
            var prefab = BabySlimeRegistration.Prefab;
            if (round == null || round.elevatorTransform == null || prefab == null) return 0;

            var counters = new Dictionary<PlayerControllerB, int>();
            var usedSpots = new Dictionary<PlayerControllerB, List<(float X, float Z)>>();
            int hatched = 0;
            // Living slimes per kind, counted once before the batch. The new babies are not in it.
            var aliveBefore = new Dictionary<SlimeType, int>();
            foreach (var s in SlimeNetworkSync.All)
            {
                if (s == null || !s.IsSpawned || (s.Goo != null && s.Goo.isEnemyDead)) continue;
                aliveBefore.TryGetValue(s.SlimeKind, out int n);
                aliveBefore[s.SlimeKind] = n + 1;
            }
            var hatchedKinds = new List<SlimeType>();
            var hatchedSyncs = new List<SlimeNetworkSync?>();
            var eggs = Object.FindObjectsOfType<SlimeEggItem>();
            foreach (var egg in eggs)
            {
                if (egg == null || !egg.IsSpawned || egg.IsHatching) continue;
                if (dueOnly && !EggTimer.IsDue(egg.HatchDays)) continue;
                var holder = egg.playerHeldBy;
                bool held = egg.isHeld && holder != null;
                if (held && HandStates.HeldSeconds(egg) < HandGuard.SettleSeconds) continue;
                if (!SlimeShape.ShouldHatch(held, held && holder!.isInHangarShipRoom, egg.isInShipRoom, egg.EggType))
                    continue;
                // A kind that is off now (saved egg, or a config change) is picked again. Nothing on: the egg stays.
                var hatchKind = egg.EggType;
                if (!GoodForBusinessPlugin.ModConfig.IsKindOn(hatchKind))
                {
                    hatchKind = EggKinds.Pick(GoodForBusinessPlugin.ModConfig.EggKindTable(), Random.Range(0, 1000000));
                    if (hatchKind == SlimeType.None) continue;
                }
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
                hatchedSyncs.Add(Hatch(round, prefab, egg, hatchKind, spot));
                hatchedKinds.Add(hatchKind);
                hatched++;
            }
            tipShown = Announce(aliveBefore, hatchedKinds, hatchedSyncs);
            return hatched;
        }

        /// <summary>
        /// Host only. Runs at the end-of-day take-off. Every egg in the ship room counts down by one.
        /// Then every egg at 0 hatches in one batch, so the new-kind notice covers the whole batch.
        /// An egg held back by the first-landing gate stays at 0 and hatches at the next take-off.
        /// </summary>
        public static void OnTakeOff()
        {
            var manager = NetworkManager.Singleton;
            if (manager == null || !manager.IsServer) return;
            if (!GoodForBusinessPlugin.ModConfig.EnableMod.Value) return;
            var round = StartOfRound.Instance;
            // Vanilla clears the ship's scrap when everyone died. Those eggs are gone.
            if (round == null || round.allPlayersDead) return;
            foreach (var egg in Object.FindObjectsOfType<SlimeEggItem>())
            {
                if (egg == null || !egg.IsSpawned || egg.IsHatching) continue;
                var holder = egg.playerHeldBy;
                bool held = egg.isHeld && holder != null;
                bool inShip = SlimeShape.ShouldHatch(held, held && holder!.isInHangarShipRoom, egg.isInShipRoom, egg.EggType);
                egg.TickTakeOff(inShip);
            }
            HatchAllOnShip(out _, false, true);
        }

        private static bool Announce(Dictionary<SlimeType, int> aliveBefore, List<SlimeType> kinds, List<SlimeNetworkSync?> syncs)
        {
            if (kinds.Count == 0) return false;
            var (decisions, announced) = HatchNotice.Decide(aliveBefore, kinds, GoodForBusinessPlugin.ModConfig.AnnounceNewKind.Value);
            foreach (var d in decisions) ModLog.Debug(HatchNotice.LogLine(d));
            // Any baby of the batch carries the RPC. Use the last one that is still spawned.
            for (int i = syncs.Count - 1; i >= 0; i--)
            {
                var sync = syncs[i];
                if (sync == null || !sync.IsSpawned) continue;
                sync.HatchedClientRpc(announced.Select(k => (int)k).ToArray());
                return announced.Count > 0;
            }
            return false;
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
                if (round.shipInnerRoomBounds != null && !ShipClearance.InShip(hit.point)) continue;
                used.Add(cand);
                index++;
                return hit.point;
            }
            ModLog.Debug("No free floor spot for a held egg. Hatching at the holder.");
            return holderPos;
        }

        private static SlimeNetworkSync? Hatch(StartOfRound round, GameObject prefab, SlimeEggItem egg, SlimeType kind, Vector3 spot)
        {
            float factor = SpawnBaby(round, prefab, kind, spot, true, out var sync);
            ModLog.Debug($"Egg hatched into a {kind} baby slime (size factor {factor:0.00}) at {spot}.");
            egg.HatchClientRpc();
            if (egg.NetworkObject.IsSpawned)
                egg.NetworkObject.Despawn();
            return sync;
        }

        /// <summary>Spawns one baby slime. Shared by egg hatching and the test hotkey. Returns its size factor.</summary>
        internal static float SpawnBaby(StartOfRound round, GameObject prefab, SlimeType kind, Vector3 spot, bool inShip)
            => SpawnBaby(round, prefab, kind, spot, inShip, out _);

        internal static float SpawnBaby(StartOfRound round, GameObject prefab, SlimeType kind, Vector3 spot, bool inShip, out SlimeNetworkSync sync)
        {
            float factor = SlimeSize.Roll(GoodForBusinessPlugin.ModConfig.SizeVariation.Value, Random.value);
            SpawnBabyCore(round, prefab, kind, 0, false, factor, spot, inShip, out sync);
            return factor;
        }

        /// <summary>Spawns a baby with a full state (the API path). A kind that the settings turn off converts as a saved baby does.</summary>
        internal static GameObject SpawnBabyWithState(StartOfRound round, GameObject prefab, int state, Vector3 spot, bool inShip)
        {
            BabySlimeSave.ReadState(state, out var kind, out var fed, out var grown, out var size);
            KindConverter.TryConvertBaby(ref kind, ref fed, grown, state, spot);
            return SpawnBabyCore(round, prefab, kind, fed, grown, size, spot, inShip, out _);
        }

        private static GameObject SpawnBabyCore(StartOfRound round, GameObject prefab, SlimeType kind, int fed, bool grown, float factor,
            Vector3 spot, bool inShip, out SlimeNetworkSync sync)
        {
            // Rest the flat bottom on the floor.
            var origin = spot + Vector3.up * 0.5f;
            if (Physics.Raycast(origin, Vector3.down, out var hit, 3f, round.collidersAndRoomMaskAndDefault, QueryTriggerInteraction.Ignore))
                spot = hit.point;
            float yaw = Random.Range(0f, 360f);
            var parent = inShip ? round.elevatorTransform : round.propsContainer;

            // Same set-up as vanilla gives a ship item it loads from a save: parented to the ship, already landed.
            var go = Object.Instantiate(prefab, spot, Quaternion.Euler(0f, yaw, 0f), parent);
            var item = go.GetComponent<BabySlimeItem>();
            item.fallTime = 1f;
            item.hasHitGround = true;
            item.isInElevator = inShip;
            item.isInShipRoom = inShip;
            sync = go.GetComponent<SlimeNetworkSync>();
            sync.SetPendingSave(kind, fed, grown, factor);
            go.GetComponent<NetworkObject>().Spawn();
            if (inShip) item.PlaceInShipClientRpc(round.elevatorTransform.InverseTransformPoint(spot));
            else item.PlaceSpawnedClientRpc(spot, false);
            return go;
        }

        /// <summary>Host only. Spawns a random-kind baby in front of the player.</summary>
        internal static bool SpawnTestBaby(PlayerControllerB player, out SlimeType kind, out float factor)
        {
            kind = SlimeType.None;
            factor = 0f;
            var round = StartOfRound.Instance;
            var prefab = BabySlimeRegistration.Prefab;
            if (round == null || prefab == null || player == null) return false;
            var cfg = GoodForBusinessPlugin.ModConfig;
            kind = EggKinds.PickEqual(cfg.EggKindTable(), Random.Range(0, 1000000));
            if (kind == SlimeType.None) return false;
            var spot = FindSpawnSpot(round, player);
            bool inShip = round.elevatorTransform != null && round.shipInnerRoomBounds != null
                && ShipClearance.InShip(spot);
            factor = SpawnBaby(round, prefab, kind, spot, inShip);
            return true;
        }

        private static Vector3 FindSpawnSpot(StartOfRound round, PlayerControllerB player)
        {
            var feet = player.transform.position;
            var forward = player.transform.forward;
            forward.y = 0f;
            forward = forward.sqrMagnitude < 1e-4f ? Vector3.forward : forward.normalized;
            int mask = round.collidersAndRoomMaskAndDefault;
            bool inShipRoom = player.isInHangarShipRoom && round.shipInnerRoomBounds != null;
            foreach (var d in new[] { 1.5f, 1.0f })
            {
                var cand = feet + forward * d;
                if (Physics.Linecast(feet + Vector3.up, cand + Vector3.up * 0.5f, mask, QueryTriggerInteraction.Ignore)) continue;
                if (!Physics.Raycast(cand + Vector3.up, Vector3.down, out var hit, 2.5f, mask, QueryTriggerInteraction.Ignore)) continue;
                if (hit.normal.y <= 0.7f || !DropSpots.IsSameLevel(hit.point.y, feet.y)) continue;
                if (Physics.CheckSphere(hit.point + Vector3.up * 0.25f, 0.15f, mask, QueryTriggerInteraction.Ignore)) continue;
                if (inShipRoom && !ShipClearance.InShip(hit.point)) continue;
                return hit.point;
            }
            ModLog.Debug("No free floor spot in front of the player. Spawning at the player.");
            if (Physics.Raycast(feet + Vector3.up * 0.5f, Vector3.down, out var under, 3f, mask, QueryTriggerInteraction.Ignore))
                return under.point;
            return feet;
        }
    }
}
