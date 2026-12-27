using Unity.Netcode;

namespace GoodForBusiness.Slimes
{
    public partial class BusinessGooAI
    {
        /// <summary>
        /// The monster a too-big Lantern's searchlight is locked on (its NetworkObjectId). 0 means none. The host writes it
        /// about once a second, only on the leader Lantern, so every peer draws the same target.
        /// </summary>
        public readonly NetworkVariable<ulong> SearchTarget = new NetworkVariable<ulong>(
            0UL, NetworkVariableReadPermission.Everyone, NetworkVariableWritePermission.Server);
    }
}
