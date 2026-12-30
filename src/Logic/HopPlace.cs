namespace GoodForBusiness.Logic
{
    public enum HopPlace { Ship, Ground, Facility, Casino }

    public static class HopLocation
    {
        public static HopPlace Of(bool inFacility, bool aboard, bool onGround) => Of(inFacility, aboard, onGround, false);

        /// <summary>A Casino Slime inside the casino building has its own place. Hop physics stay as outside; a super jump never runs there.</summary>
        public static HopPlace Of(bool inFacility, bool aboard, bool onGround, bool inCasino) =>
            inFacility ? HopPlace.Facility : inCasino ? HopPlace.Casino : aboard && !onGround ? HopPlace.Ship : HopPlace.Ground;

        public static string Line(HopPlace place, string interior) =>
            place == HopPlace.Facility ? $"place {place}, interior {interior}" : $"place {place}";
    }
}
