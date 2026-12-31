using GoodForBusiness.Patches;
using GoodForBusiness.Core;
using GoodForBusiness.Logic;
using Unity.Netcode;
using UnityEngine;

namespace GoodForBusiness.Slimes
{
    /// <summary>
    /// The Dead Slime: scrap left where a grown slime died. Vanilla does the grab, sale and ship save.
    /// The host sets the scrap value. The kind is a network variable so every peer draws the right colour.
    /// </summary>
    public class DeadSlimeItem : PhysicsProp, IPopupLook
    {
        public readonly NetworkVariable<int> Kind = new NetworkVariable<int>((int)SlimeType.Equipment);
        private bool _built;
        private SlimeType _builtKind;
        private GameObject? _body;

        public SlimeType SlimeKind => (SlimeType)Kind.Value;

        public override void OnNetworkSpawn()
        {
            base.OnNetworkSpawn();
            Kind.OnValueChanged += OnKindChanged;
            BuildLook();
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
            Kind.OnValueChanged -= OnKindChanged;
            base.OnNetworkDespawn();
        }

        private void OnKindChanged(int previous, int current) => BuildLook();

        /// <summary>Host only. Call after Spawn().</summary>
        public void SetKind(SlimeType kind)
        {
            if (!IsServer) return;
            Kind.Value = (int)(kind == SlimeType.None ? SlimeType.Equipment : kind);
            BuildLook();
        }

        private void BuildLook()
        {
            var kind = SlimeKind == SlimeType.None ? SlimeType.Equipment : SlimeKind;
            if (_built && _builtKind == kind) return;
            if (_body != null) Destroy(_body);
            var pivot = new GameObject("Visual");
            pivot.transform.SetParent(transform, false);
            // The cloned donor prefab may have a small root scale. Undo it so the body has its world size.
            var body = BuildBody(pivot.transform, kind, transform.lossyScale, Random.Range(0f, 360f));
            mainObjectRenderer = body.GetComponent<MeshRenderer>();
            _body = pivot;
            _built = true;
            _builtKind = kind;
        }

        /// <summary>Builds the flat body under <paramref name="pivot"/>. The world look and the pop-up share it.</summary>
        private static GameObject BuildBody(Transform pivot, SlimeType kind, Vector3 rootScale, float yaw)
        {
            pivot.localScale = new Vector3(PropFit.InverseScale(rootScale.x), PropFit.InverseScale(rootScale.y), PropFit.InverseScale(rootScale.z));
            pivot.localRotation = Quaternion.Euler(0f, yaw, 0f);
            var body = SlimeVisualFactory.Build(pivot, kind, BabySlimeRegistration.DonorMaterial, SlimeEmotion.Dead);
            // Flat and a little wide: a limp puddle of a slime.
            var local = body.transform.localScale;
            body.transform.localScale = new Vector3(local.x * 1.3f, local.y * 0.4f, local.z * 1.3f);
            body.transform.localPosition = new Vector3(0f, -SlimeVisualFactory.BottomOffset * 0.4f, 0f);
            return body;
        }

        public void BuildPopupLook(Transform displayRoot, Vector3 prefabScale)
        {
            var kind = SlimeKind == SlimeType.None ? SlimeType.Equipment : SlimeKind;
            var pivot = new GameObject("PopupVisual");
            pivot.transform.SetParent(displayRoot, false);
            BuildBody(pivot.transform, kind, prefabScale, 0f);
            ScrapPopupLook.Tilt(pivot.transform);
        }

        public override int GetItemDataToSave()
        {
            try { return (int)(SlimeKind == SlimeType.None ? SlimeType.Equipment : SlimeKind); }
            catch (System.Exception e)
            {
                ModLog.Warn($"Could not save a Dead Slime: {e.Message}");
                return (int)SlimeType.Equipment;
            }
        }

        public override void LoadItemSaveData(int saveData)
        {
            base.LoadItemSaveData(saveData);
            try { LoadDeadData(saveData); }
            catch (System.Exception e)
            {
                ModLog.Warn($"Could not load a Dead Slime (save data {saveData}): {e.Message}");
            }
        }

        private void LoadDeadData(int saveData)
        {
            var manager = NetworkManager.Singleton;
            if (manager == null || !manager.IsServer) return;
            if (RemovedKinds.IsRemoved(saveData)) { DropRemovedKind(saveData); return; }
            var kind = EggKinds.FromSave(saveData);
            if (kind == SlimeType.None) kind = SlimeType.Equipment;
            Kind.Value = (int)kind;
        }

        /// <summary>Runs on every peer after the slime died. Sets the item down where it died, as a dropped item lands.</summary>
        [ClientRpc]
        public void PlaceClientRpc(Vector3 position, bool inShip)
        {
            try
            {
                PlaceClientRpc_Local(position, inShip);
            }
            catch (System.Exception faultEx)
            {
                ModFault.Report("DeadSlimeItem.PlaceClientRpc", faultEx);
            }
        }

        private void PlaceClientRpc_Local(Vector3 position, bool inShip)
        {
            var round = StartOfRound.Instance;
            if (round == null) return;
            var parent = inShip ? round.elevatorTransform : round.propsContainer;
            if (parent != null) transform.SetParent(parent, true);
            transform.position = position; // a world point
            transform.rotation = Quaternion.Euler(0f, transform.eulerAngles.y, 0f); // flat: this path skips the vanilla fall
            isInElevator = inShip;
            isInShipRoom = inShip;
            fallTime = 1f;
            hasHitGround = true;
            reachedFloorTarget = true;
            startFallingPosition = transform.localPosition;
            targetFloorPosition = transform.localPosition;
        }

        /// <summary>Runs on every peer after an explosive death. The item arcs from where it died to a landing a few metres away, and lies flat.</summary>
        [ClientRpc]
        public void ThrowClientRpc(Vector3 startWorld, Vector3 landingWorld, bool inShip)
        {
            try
            {
                PlaceClientRpc_Local(startWorld, inShip);
                StartCoroutine(ThrowArc(startWorld, landingWorld));
            }
            catch (System.Exception faultEx)
            {
                ModFault.Report("DeadSlimeItem.ThrowClientRpc", faultEx);
            }
        }

        private System.Collections.IEnumerator ThrowArc(Vector3 start, Vector3 landing)
        {
            yield return null; // GrabbableObject.Start has run
            float dist = Vector3.Distance(start, landing);
            float dur = Mathf.Max(0.5f, SpitArc.Duration(dist));
            float peak = Mathf.Max(1.5f, SpitArc.Peak(dist, 1f) * 2f);
            float t = 0f;
            while (t < dur)
            {
                if (this == null) yield break;
                if (isHeld || isHeldByEnemy) yield break;
                float u = t / dur;
                var pos = Vector3.Lerp(start, landing, u) + Vector3.up * HopArc.Height(u, peak);
                fallTime = 1f;
                reachedFloorTarget = true;
                hasHitGround = true;
                transform.position = pos;
                targetFloorPosition = transform.localPosition;
                t += Time.deltaTime;
                yield return null;
            }
            if (this == null || isHeld || isHeldByEnemy) yield break;
            transform.position = landing;
            transform.rotation = Quaternion.Euler(0f, transform.eulerAngles.y, 0f); // land flat
            targetFloorPosition = transform.localPosition;
            startFallingPosition = transform.localPosition;
            try { PlayDropSFX(); } catch { }
        }
    }
}
