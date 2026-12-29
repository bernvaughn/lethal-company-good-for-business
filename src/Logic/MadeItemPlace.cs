using System.Globalization;

namespace GoodForBusiness.Logic
{
    public enum MadeItemPlaceKind { Beside, ShipFloor }

    /// <summary>
    /// Pure rule: where an item that a slime makes lands. A too-big slime within spit range of the landed ship spits it over the hull
    /// onto the ship floor, as a too-big Porter spits its cargo. Otherwise it lands beside the slime and wears the "made by a slime" mark.
    /// </summary>
    public static class MadeItemPlace
    {
        public static MadeItemPlaceKind Choose(bool tooBig, bool aboard, bool shipLanded, bool shipLeaving, bool hasDoor, float flatToThreshold, float bodyRadius, out string reason)
        {
            reason = "";
            if (!tooBig) { reason = "not too big"; return MadeItemPlaceKind.Beside; }
            if (aboard) { reason = "aboard"; return MadeItemPlaceKind.Beside; }
            if (!shipLanded) { reason = "ship not landed"; return MadeItemPlaceKind.Beside; }
            if (shipLeaving) { reason = "ship leaving"; return MadeItemPlaceKind.Beside; }
            if (!hasDoor) { reason = "no doorway"; return MadeItemPlaceKind.Beside; }
            if (!CargoSpit.InRange(flatToThreshold, bodyRadius))
            {
                reason = "out of spit range (" + F(flatToThreshold) + " m, range " + F(CargoSpit.Range(bodyRadius)) + " m)";
                return MadeItemPlaceKind.Beside;
            }
            return MadeItemPlaceKind.ShipFloor;
        }

        private static string F(float v) => v.ToString("0.0", CultureInfo.InvariantCulture);
    }
}
