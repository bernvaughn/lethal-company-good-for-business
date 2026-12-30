using UnityEngine;

namespace GoodForBusiness.Slimes
{
    /// <summary>
    /// The layers a slime may stand on: what the mod always used, plus the surfaces a player walks on. The probe, the walk map and
    /// the hop all read this one mask, so a dock part on a walkable layer counts as floor everywhere. Players, enemies, props and
    /// triggers are never in it.
    /// </summary>
    public static class FloorMask
    {
        // Modded dungeons can put their static geometry on custom layers.
        public static readonly int Facility = Physics.AllLayers & ~LayerMask.GetMask(
            "Player", "Enemies", "Props", "InteractableObject", "Triggers", "PhysicsObject", "Ignore Raycast");

        public static int Of(StartOfRound round)
        {
            int walk = round.walkableSurfacesMask;
            int not = (1 << LayerMask.NameToLayer("Player")) | (1 << LayerMask.NameToLayer("Enemies")) | (1 << LayerMask.NameToLayer("Props"))
                | (1 << LayerMask.NameToLayer("InteractableObject")) | (1 << LayerMask.NameToLayer("Triggers"));
            return round.collidersAndRoomMaskAndDefault | (walk & ~not);
        }
    }
}
