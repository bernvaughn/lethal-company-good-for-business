using Unity.Netcode;

namespace GoodForBusiness.Bees
{
    /// <summary>
    /// The Slimed Beehive. It is plain scrap. The host sets its value through the game's
    /// SyncScrapValuesClientRpc, so it needs no network variable.
    /// </summary>
    public class SlimedBeehiveItem : PhysicsProp
    {
        /// <summary>Runs on every peer after the slime spits the hive out. Marks it as ship loot on the floor.</summary>
        [ClientRpc]
        public void PlaceInShipClientRpc()
        {
            try
            {
                isInElevator = true;
                isInShipRoom = true;
                fallTime = 1f;
                hasHitGround = true;
                reachedFloorTarget = true;
                startFallingPosition = transform.localPosition;
                targetFloorPosition = transform.localPosition;
            }
            catch (System.Exception faultEx)
            {
                ModFault.Report("SlimedBeehiveItem.PlaceInShipClientRpc", faultEx);
            }
        }
    }
}
