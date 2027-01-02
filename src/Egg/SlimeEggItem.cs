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

        private readonly NetworkVariable<int> _hatchDays = new NetworkVariable<int>(
            -1, NetworkVariableReadPermission.Everyone, NetworkVariableWritePermission.Server);

        public SlimeType EggType => (SlimeType)_kind.Value;

        /// <summary>Take-offs left before the egg hatches. -1 until the host rolls it.</summary>
        public int HatchDays => _hatchDays.Value;

        public bool IsHatching { get; private set; }

        private MeshFilter? _filter;
        private MeshRenderer? _renderer;
        private bool _loggedReset;
        private SlimeType _savedKind = SlimeType.None;
        private bool _dropOnSpawn;
        private int _savedDays = -1;
        private ScanNodeProperties? _scan;
        private int _shownDays = int.MinValue;
        private int _shownValue = int.MinValue;

        public override void Start()
        {
            base.Start();
            _filter = GetComponent<MeshFilter>();
            _renderer = GetComponent<MeshRenderer>();
            ApplyFixedLook();
            _scan = GetComponentInChildren<ScanNodeProperties>(true);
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
                RefreshHatchText();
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

        /// <summary>Every player builds the same grab prompt and scan line from the synced day count.</summary>
        private void RefreshHatchText()
        {
            int days = _hatchDays.Value;
            if (days == _shownDays && scrapValue == _shownValue) return;
            _shownDays = days;
            _shownValue = scrapValue;
            customGrabTooltip = EggTimer.GrabTip(days);
            if (_scan == null) _scan = GetComponentInChildren<ScanNodeProperties>(true);
            if (_scan != null) _scan.subText = EggTimer.ScanLine(scrapValue, days);
        }

        /// <summary>Host only. One take-off: an egg in the ship room counts down by one.</summary>
        public void TickTakeOff(bool inShipRoom)
        {
            if (!IsServer || !IsSpawned || _hatchDays.Value < 0) return;
            int next = EggTimer.Tick(_hatchDays.Value, inShipRoom);
            if (next != _hatchDays.Value) _hatchDays.Value = next;
        }

        private void RollDays()
        {
            var (min, max) = GoodForBusinessPlugin.ModConfig.EggHatchRange();
            _hatchDays.Value = EggTimer.Roll(min, max, Random.Range(0, 1000000));
            if (ModLog.DebugOn) ModLog.Debug($"Slime egg hatch timer: {_hatchDays.Value} days (range {min} to {max}).");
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
            if (_dropOnSpawn) return;
            if (_savedDays >= 0) _hatchDays.Value = _savedDays;
            else if (_hatchDays.Value < 0) RollDays();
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
            try { return EggSave.Pack((int)EggType, HatchDays); }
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
            EggSave.Unpack(saveData, out int kindId, out int days);
            _savedDays = days;
            var kind = EggKinds.FromSave(kindId);
            if (RemovedKinds.IsRemoved(kindId))
            {
                ModLog.Info(RemovedKinds.LogLine(RemovedKinds.NameOf(kindId)));
                // Earlier removals let the egg pick again. Drop saved Prospector eggs after spawn.
                if (kindId == RemovedKinds.ProspectorId)
                {
                    _dropOnSpawn = true;
                    if (IsSpawned) StartCoroutine(DespawnNextFrame());
                }
                return;
            }
            if (kind == SlimeType.None)
            {
                ModLog.Warn($"Egg save data {saveData} (kind {kindId}) is not a slime kind. Picking a new one.");
                return;
            }
            KindConverter.TryConvertEgg(ref kind, kindId, transform.position);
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
