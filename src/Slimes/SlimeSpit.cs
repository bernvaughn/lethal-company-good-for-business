using UnityEngine;

namespace GoodForBusiness.Slimes
{
    /// <summary>Host only. Spawns an item at a slime and tosses it to a spot beside the slime, with the happy dance. Works on the ship and on the ground.</summary>
    internal static class SlimeSpit
    {
        public static void Spawn(BusinessGooAI goo, Item item, int value, string who, StartOfRound round, bool debug, bool happy = true)
        {
            if (MadeItemSpit.TrySpit(goo, item, value, who, round, happy)) return;
            var origin = goo.transform.position;
            bool aboard = round.shipInnerRoomBounds != null && ShipClearance.InShip(origin);
            var body = origin + Vector3.up * 0.4f;
            float radius = EquipmentDrop.BodyRadius(goo);
            var landing = EquipmentDrop.FindSpot(origin, body, radius, aboard, round, out int index);
            EquipmentDrop.SpitAt(goo, item, landing, aboard, round, value, happy);
            if (debug)
                GoodForBusinessPlugin.Log.LogInfo($"[GoodForBusiness] {who} at {origin}, body radius {radius:0.00}, aboard {aboard}, item lands at {landing} ({(index >= 0 ? "candidate " + index : "fallback")}).");
        }
    }
}
