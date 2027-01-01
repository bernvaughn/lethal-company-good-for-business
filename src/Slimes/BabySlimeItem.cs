using GoodForBusiness.Core;
using GoodForBusiness.Logic;
using Unity.Netcode;
using UnityEngine;

namespace GoodForBusiness.Slimes
{
    /// <summary>
    /// The baby slime as a game item. Vanilla does the grab, carry, drop, network sync and ship save.
    /// The slime state lives on <see cref="SlimeNetworkSync"/>. The look lives on <see cref="BabySlime"/>.
    /// </summary>
    public class BabySlimeItem : PhysicsProp
    {
        private SlimeNetworkSync? _sync;

        private SlimeNetworkSync? Sync
        {
            get
            {
                if (_sync == null) _sync = GetComponent<SlimeNetworkSync>();
                return _sync;
            }
        }

        private float _nextBugCheck;

        private Vector3? _hoardNest;

        internal bool InOwnNest => _hoardNest.HasValue && !isHeld && !isHeldByEnemy
            && (transform.position - _hoardNest.Value).sqrMagnitude <= NestBaby.OwnNestRadius * NestBaby.OwnNestRadius;

        // The hoard is local to each peer. AI ownership can move during a chase.
        [ClientRpc]
        public void MarkNestHoardClientRpc(Vector3 nest)
        {
            try
            {
                _hoardNest = nest;
                UpdateBugLoot();
                var hoard = HoarderBugAI.HoarderBugItems ??= new System.Collections.Generic.List<HoarderBugItem>();
                if (!hoard.Exists(i => i != null && i.itemGrabbableObject == this))
                    hoard.Add(new HoarderBugItem(this, HoarderBugItemStatus.Owned, nest));
            }
            catch (System.Exception faultEx)
            {
                ModFault.Report("BabySlimeItem.MarkNestHoardClientRpc", faultEx);
            }
        }

        public override void Update()
        {
            try
            {
                base.Update();
                if (Time.time < _nextBugCheck) return;
                _nextBugCheck = Time.time + 0.5f;
                UpdateBugLoot();
            }
            catch (System.Exception faultEx)
            {
                ModFault.Report("BabySlimeItem.Update", faultEx);
            }
        }

        private void UpdateBugLoot()
        {
            if (isInShipRoom || isInElevator) _hoardNest = null;
            if (isHeld || isHeldByEnemy) return; // a bug never drops a slime it holds
            var sync = Sync;
            if (sync == null) return;
            var cfg = GoodForBusinessPlugin.ModConfig;
            var state = BugLoot.State(cfg != null && cfg.HoardingBugsStealBabies.Value,
                isInShipRoom, isInElevator, sync.Grown.Value, sync.IsCaptured, InOwnNest);
            if (!_hoardNest.HasValue && state.GrabbableToEnemies == grabbableToEnemies) return;
            grabbableToEnemies = state.GrabbableToEnemies;
            var list = HoarderBugAI.grabbableObjectsInMap;
            if (list == null) return;
            if (state.InSearchList) { if (!list.Contains(gameObject)) list.Add(gameObject); }
            else list.Remove(gameObject);
        }

        public override void OnNetworkSpawn()
        {
            base.OnNetworkSpawn();
            if (_dropOnSpawn && IsServer) StartCoroutine(DespawnNextFrame());
        }

        private bool _dropOnSpawn;

        /// <summary>A saved item of a removed kind. Log it and despawn it on the host (after the spawn finishes).</summary>
        private void DropRemovedKind(int saveData)
        {
            ModLog.Info(RemovedKinds.LogLine(RemovedKinds.NameOf(saveData & 0xF)));
            _dropOnSpawn = true;
            if (IsSpawned) StartCoroutine(DespawnNextFrame());
        }

        private System.Collections.IEnumerator DespawnNextFrame()
        {
            yield return null;
            if (IsSpawned && NetworkObject != null) NetworkObject.Despawn(true);
        }

        public override void OnNetworkDespawn()
        {
            ForgetInBugLists();
            base.OnNetworkDespawn();
        }

        public override void OnDestroy()
        {
            ForgetInBugLists();
            base.OnDestroy();
        }

        private void ForgetInBugLists()
        {
            HoarderBugAI.grabbableObjectsInMap?.Remove(gameObject);
            HoarderBugAI.HoarderBugItems?.RemoveAll(i => i == null || i.itemGrabbableObject == this);
        }

        public override int GetItemDataToSave()
        {
            try
            {
                var sync = Sync;
                if (sync == null) return BabySlimeSave.Pack(SlimeType.Equipment, 0, false);
                var kind = sync.SlimeKind == SlimeType.None ? SlimeType.Equipment : sync.SlimeKind;
                return BabySlimeSave.Pack(kind, sync.Fed.Value, sync.Grown.Value, sync.PersonalSize);
            }
            catch (System.Exception e)
            {
                ModLog.Warn($"Could not save a baby slime: {e.Message}");
                return BabySlimeSave.Pack(SlimeType.Equipment, 0, false);
            }
        }

        public override void LoadItemSaveData(int saveData)
        {
            base.LoadItemSaveData(saveData);
            try { LoadBabyData(saveData); }
            catch (System.Exception e)
            {
                ModLog.Warn($"Could not load a baby slime (save data {saveData}): {e.Message}");
            }
        }

        private void LoadBabyData(int saveData)
        {
            var manager = NetworkManager.Singleton;
            if (manager == null || !manager.IsServer) return;
            if (BabySlimeSave.IsRemovedKind(saveData)) { DropRemovedKind(saveData); return; }
            var sync = Sync;
            if (sync == null) return;
            if (!BabySlimeSave.TryUnpack(saveData, out var kind, out var fed, out var grown, out var size))
                ModLog.Warn($"Baby slime save data {saveData} is not valid. Using an Equipment slime.");
            KindConverter.TryConvertBaby(ref kind, ref fed, grown, saveData, transform.position);
            sync.SetPendingSave(kind, fed, grown, size);
            ModLog.Debug($"Baby slime loaded from save: {kind}, fed {fed}, grown {grown}, size factor {size:0.00}.");
        }

        /// <summary>Runs on every peer after a hatch. Marks the slime as landed in the ship, as a loaded ship item is.</summary>
        [ClientRpc]
        public void PlaceInShipClientRpc(Vector3 shipLocalPosition)
        {
            try
            {
                // A NetworkObject made with Instantiate(parent) is not parented on clients, so parent it here.
                PlaceAt(shipLocalPosition, true);
                GoodForBusinessAPI.RaiseHatched(gameObject);
            }
            catch (System.Exception faultEx)
            {
                ModFault.Report("BabySlimeItem.PlaceInShipClientRpc", faultEx);
            }
        }

        /// <summary>
        /// Runs on every peer after the API released a captured baby. The position is elevator-local when in the ship,
        /// otherwise a world point. Sets the item down as a dropped item lands.
        /// </summary>
        [ClientRpc]
        public void PlaceAtClientRpc(Vector3 position, bool inShip)
        {
            try
            {
                PlaceAt(position, inShip);
            }
            catch (System.Exception faultEx)
            {
                ModFault.Report("BabySlimeItem.PlaceAtClientRpc", faultEx);
            }
        }

        /// <summary>Runs on every peer after a teleporter pad moved this baby. Plays the pad's beam-up sound at the pad.</summary>
        [ClientRpc]
        public void PadArrivedClientRpc(NetworkObjectReference pad)
        {
            try
            {
                if (pad.TryGet(out var obj) && obj.GetComponent<NetworkBehaviour>() is NetworkBehaviour nb) Compat.LethalThingsTeleporter.PlayBeamUp(nb);
            }
            catch (System.Exception faultEx)
            {
                ModFault.Report("BabySlimeItem.PadArrivedClientRpc", faultEx);
            }
        }

        /// <summary>Runs on every peer after a test spawn. Places the baby like a capture release, then raises the hatched event.</summary>
        [ClientRpc]
        public void PlaceSpawnedClientRpc(Vector3 position, bool inShip)
        {
            try
            {
                PlaceAt(position, inShip);
                GoodForBusinessAPI.RaiseHatched(gameObject);
            }
            catch (System.Exception faultEx)
            {
                ModFault.Report("BabySlimeItem.PlaceSpawnedClientRpc", faultEx);
            }
        }

        private void PlaceAt(Vector3 position, bool inShip)
        {
            var round = StartOfRound.Instance;
            if (round == null) return;
            var parent = inShip ? round.elevatorTransform : round.propsContainer;
            if (parent != null) transform.SetParent(parent, true);
            if (inShip && round.elevatorTransform != null) transform.localPosition = position;
            else transform.position = position;
            isInElevator = inShip;
            isInShipRoom = inShip;
            fallTime = 1f;
            hasHitGround = true;
            reachedFloorTarget = true;
            startFallingPosition = transform.localPosition;
            targetFloorPosition = transform.localPosition;
        }
    }
}
