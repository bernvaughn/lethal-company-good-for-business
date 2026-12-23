using GoodForBusiness.Core;
using Unity.Netcode;
using UnityEngine;

namespace GoodForBusiness.Slimes
{
    /// <summary>
    /// Network state of one baby slime. The host writes it. Every peer, including late joiners,
    /// reads it on spawn. It has no RPCs.
    /// </summary>
    public class SlimeNetworkSync : NetworkBehaviour
    {
        public readonly NetworkVariable<int> Kind = new NetworkVariable<int>(
            0, NetworkVariableReadPermission.Everyone, NetworkVariableWritePermission.Server);

        /// <summary>Position in the ship's local space. The ship moves, so the slime follows it.</summary>
        public readonly NetworkVariable<Vector3> ShipLocalPosition = new NetworkVariable<Vector3>(
            Vector3.zero, NetworkVariableReadPermission.Everyone, NetworkVariableWritePermission.Server);

        public readonly NetworkVariable<float> ShipLocalYaw = new NetworkVariable<float>(
            0f, NetworkVariableReadPermission.Everyone, NetworkVariableWritePermission.Server);

        public SlimeType SlimeKind => (SlimeType)Kind.Value;

        /// <summary>Host only. Call before Spawn().</summary>
        public void Init(SlimeType kind, Vector3 shipLocalPosition, float shipLocalYaw)
        {
            Kind.Value = (int)kind;
            ShipLocalPosition.Value = shipLocalPosition;
            ShipLocalYaw.Value = shipLocalYaw;
        }
    }
}
