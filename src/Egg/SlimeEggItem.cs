using GoodForBusiness.Core;
using GoodForBusiness.Logic;
using GoodForBusiness.Slimes;
using Unity.Netcode;
using UnityEngine;

namespace GoodForBusiness.Egg
{
    /// <summary>
    /// The slime egg scrap item. The host picks the slime kind when the egg spawns.
    /// The kind syncs to clients and is saved with the item. The scan text never shows it.
    /// </summary>
    public class SlimeEggItem : PhysicsProp
    {
        private readonly NetworkVariable<int> _kind = new NetworkVariable<int>(
            0, NetworkVariableReadPermission.Everyone, NetworkVariableWritePermission.Server);

        public SlimeType EggType => (SlimeType)_kind.Value;

        public bool IsHatching { get; private set; }

        private MeshFilter? _filter;
        private MeshRenderer? _renderer;
        private bool _loggedReset;
        private SlimeType _savedKind = SlimeType.None;
        private bool _dropOnSpawn;

        public override void Start()
        {
            base.Start();
            _filter = GetComponent<MeshFilter>();
            _renderer = GetComponent<MeshRenderer>();
            ApplyFixedLook();
        }

        public override void EquipItem()
        {
            base.EquipItem();
            try
            {
                var net = GameNetworkManager.Instance;
                if (net != null && playerHeldBy != null && playerHeldBy == net.localPlayerController) FirstTips.Show(FirstTip.Egg);
            }
            catch (System.Exception e) { ModLog.WarnEvery("Could not show the egg tip: " + e.Message); }
        }

        public override void Update()
        {
            try
            {
                base.Update();
                var mesh = SlimeEggRegistration.FixedMesh;
                var mat = SlimeEggRegistration.FixedMaterial;
                bool changed = (_filter != null && mesh != null && _filter.sharedMesh != mesh)
                    || (_renderer != null && mat != null && _renderer.sharedMaterial != mat);
                if (!changed) return;
                if (!_loggedReset && ModLog.DebugOn)
                {
                    _loggedReset = true;
                    ModLog.Debug("Something changed the slime egg look. Resetting it.");
                }
                ApplyFixedLook();
            }
            catch (System.Exception faultEx)
            {
                ModFault.Report("SlimeEggItem.Update", faultEx);
            }
        }

        /// <summary>Every egg uses one mesh and one material. The look never depends on the kind.</summary>
        private void ApplyFixedLook()
        {
            var mesh = SlimeEggRegistration.FixedMesh;
            var mat = SlimeEggRegistration.FixedMaterial;
            if (_filter == null) _filter = GetComponent<MeshFilter>();
            if (_renderer == null) _renderer = GetComponent<MeshRenderer>();
            if (mesh != null && _filter != null) _filter.sharedMesh = mesh;
            if (mat != null)
            {
                if (_renderer != null) _renderer.sharedMaterial = mat;
                if (mainObjectRenderer != null) mainObjectRenderer.sharedMaterial = mat;
            }
        }

        public override void OnNetworkSpawn()
        {
            base.OnNetworkSpawn();
            if (ModLog.DebugOn)
                ModLog.Debug($"Slime egg spawned at {transform.position} (server: {IsServer}).");
            if (!IsServer) return;
            if (_dropOnSpawn)
                StartCoroutine(DespawnNextFrame());
            else if (_savedKind != SlimeType.None)
                ApplySavedKind();
            else if (EggType == SlimeType.None)
                PickKind();
        }

        /// <summary>Runs on every peer just before the host despawns the egg. Clears a holder's slot.</summary>
        [ClientRpc]
        public void HatchClientRpc()
        {
            try
            {
                if (IsHatching) return;
                IsHatching = true;
                var holder = playerHeldBy;
                HeldItems.RemoveFromHolder(holder, this);
            }
            catch (System.Exception faultEx)
            {
                ModFault.Report("SlimeEggItem.HatchClientRpc", faultEx);
            }
        }

        public override int GetItemDataToSave()
        {
            try { return (int)EggType; }
            catch (System.Exception e)
            {
                ModLog.Warn($"Could not save a slime egg: {e.Message}");
                return (int)SlimeType.Equipment;
            }
        }

        public override void LoadItemSaveData(int saveData)
        {
            base.LoadItemSaveData(saveData);
            try { LoadEggData(saveData); }
            catch (System.Exception e)
            {
                ModLog.Warn($"Could not load a slime egg (save data {saveData}): {e.Message}");
            }
        }

        private void LoadEggData(int saveData)
        {
            ApplyFixedLook();
            var manager = NetworkManager.Singleton;
            if (manager == null || !manager.IsServer) return;

            // Vanilla calls this before Spawn(), so IsServer on this object is still false. Keep the kind
            // in a plain field. OnNetworkSpawn applies it.
            var kind = EggKinds.FromSave(saveData);
            if (RemovedKinds.IsRemoved(saveData))
            {
                ModLog.Info(RemovedKinds.LogLine(RemovedKinds.NameOf(saveData)));
                // Earlier removals let the egg pick again. Drop saved Prospector eggs after spawn.
                if (saveData == RemovedKinds.ProspectorId)
                {
                    _dropOnSpawn = true;
                    if (IsSpawned) StartCoroutine(DespawnNextFrame());
                }
                return;
            }
            if (kind == SlimeType.None)
            {
                ModLog.Warn($"Egg save data {saveData} is not a slime kind. Picking a new one.");
                return;
            }
            KindConverter.TryConvertEgg(ref kind, saveData, transform.position);
            _savedKind = kind;
            if (IsSpawned && IsServer)
                ApplySavedKind();
        }

        private System.Collections.IEnumerator DespawnNextFrame()
        {
            yield return null;
            if (IsSpawned && NetworkObject != null) NetworkObject.Despawn(true);
        }

        private void ApplySavedKind()
        {
            _kind.Value = (int)_savedKind;
            if (ModLog.DebugOn)
                ModLog.Debug($"Slime egg kind loaded from save: {_savedKind} (save data {(int)_savedKind}).");
        }

        private void PickKind()
        {
            var cfg = GoodForBusinessPlugin.ModConfig;
            var kind = EggKinds.Pick(cfg.EggKindTable(), Random.Range(0, 1000000));
            _kind.Value = (int)kind;
            if (ModLog.DebugOn)
                ModLog.Debug($"Slime egg kind: {kind}.");
        }
    }
}
