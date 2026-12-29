using System.Collections.Generic;
using GoodForBusiness.Logic;
using UnityEngine;

namespace GoodForBusiness.Slimes
{
    /// <summary>
    /// Host only. What a too-big slime makes outdoors (a forage item, a dish, a store item, a Silk Bundle) goes over the hull onto the ship floor
    /// when the slime is within spit range of the landed ship. Otherwise the caller drops it beside the slime, marked "made by a slime".
    /// The choice is in <see cref="MadeItemPlace"/>.
    /// </summary>
    internal static class MadeItemSpit
    {
        private static readonly List<Vector3> Used = new List<Vector3>();
        private static int _usedLanding = -1;

        /// <summary>Spits the item over the hull when the rule says so. True when it did. False: the caller drops it beside the slime.</summary>
        public static bool TrySpit(BusinessGooAI goo, Item item, int value, string who, StartOfRound round, bool happy = true)
        {
            if (!goo.IsTooBig || round == null || round.elevatorTransform == null) return false;
            bool debug = GoodForBusinessPlugin.ModConfig.DebugLogging.Value;
            try
            {
                bool aboard = round.shipInnerRoomBounds != null && ShipClearance.InShip(goo.transform.position);
                bool hasDoor = CargoDoor.TryGet(goo, round, out var door);
                float flat = 0f;
                if (hasDoor)
                {
                    var d = goo.transform.position - door.Threshold;
                    flat = new Vector2(d.x, d.z).magnitude;
                }
                float radius = EquipmentDrop.BodyRadius(goo);
                var place = MadeItemPlace.Choose(true, aboard, round.shipHasLanded, round.shipIsLeaving, hasDoor, flat, radius, out string why);
                if (place != MadeItemPlaceKind.ShipFloor)
                {
                    if (debug) GoodForBusinessPlugin.Log.LogInfo($"[GoodForBusiness] {who} leaves {item.itemName} beside it: {why}.");
                    return false;
                }
                if (_usedLanding != SlimeLaunch.LandingId) { Used.Clear(); _usedLanding = SlimeLaunch.LandingId; }
                if (!CargoSpitter.FindFloor(door, round, Used, null, out var spot)
                    && !ShipWalkMap.NearestShipFloor(door.Threshold - door.Outward * 1.5f, out spot)) spot = ShipWalkMap.InsideDoor(round);
                var mouth = goo.transform.position + Vector3.up * (0.8f * EquipmentDrop.BodyHeight(goo));
                float peak = 0f;
                if (ShipHullBox.TryGetTop(round, out float top))
                {
                    var ship = round.elevatorTransform;
                    var a = ship.InverseTransformPoint(mouth);
                    var b = ship.InverseTransformPoint(spot);
                    peak = LaunchPath.PeakClearing(Vector3.Distance(a, b), a.y, b.y, top);
                }
                var grab = EquipmentDrop.SpitPrefab(goo, item.spawnPrefab, spot, true, round, value, null, happy, mark: false, peak: peak, credit: true);
                Used.Add(spot);
                FinishedCargo.Add(grab);
                var local = round.elevatorTransform.InverseTransformPoint(spot);
                GoodForBusinessPlugin.Log.LogInfo($"[GoodForBusiness] {CargoSpit.LandLine(who, item.itemName, local.x, local.y, local.z, "over the hull")}.");
                return true;
            }
            catch (System.Exception e)
            {
                GoodForBusinessPlugin.Log.LogWarning($"[GoodForBusiness] Spit to the ship failed ({e.Message}); the item lands beside the slime.");
                return false;
            }
        }
    }
}
