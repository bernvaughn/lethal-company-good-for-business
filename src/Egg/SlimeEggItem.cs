using GoodForBusiness.Core;
using GoodForBusiness.Logic;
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

        public override void OnNetworkSpawn()
        {
            base.OnNetworkSpawn();
            if (GoodForBusinessPlugin.ModConfig.DebugLogging.Value)
                GoodForBusinessPlugin.Log.LogInfo($"[GoodForBusiness] Slime egg spawned at {transform.position} (server: {IsServer}).");
            if (IsServer && EggType == SlimeType.None)
                PickKind();
        }

        /// <summary>Runs on every peer just before the host despawns the egg. Clears a holder's slot.</summary>
        [ClientRpc]
        public void HatchClientRpc()
        {
            if (IsHatching) return;
            IsHatching = true;
            var holder = playerHeldBy;
            if (holder == null || holder.ItemSlots == null) return;
            for (int i = 0; i < holder.ItemSlots.Length; i++)
            {
                if (holder.ItemSlots[i] == this)
                {
                    holder.DestroyItemInSlot(i);
                    break;
                }
            }
        }

        public override int GetItemDataToSave()
        {
            return (int)EggType;
        }

        public override void LoadItemSaveData(int saveData)
        {
            base.LoadItemSaveData(saveData);
            if (!IsServer) return;

            var kind = EggKinds.FromSave(saveData);
            if (kind == SlimeType.None)
            {
                GoodForBusinessPlugin.Log.LogWarning($"[GoodForBusiness] Egg save data {saveData} is not a slime kind. Picking a new one.");
                PickKind();
                return;
            }
            _kind.Value = (int)kind;
        }

        private void PickKind()
        {
            var cfg = GoodForBusinessPlugin.ModConfig;
            var kind = EggKinds.Pick(cfg.EnableEquipmentSlime.Value, cfg.EnableBeeLoverSlime.Value, Random.Range(0, 1000));
            _kind.Value = (int)kind;
            if (cfg.DebugLogging.Value)
                GoodForBusinessPlugin.Log.LogInfo($"[GoodForBusiness] Slime egg kind: {kind}.");
        }
    }
}
