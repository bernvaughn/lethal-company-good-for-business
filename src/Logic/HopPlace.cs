namespace GoodForBusiness.Logic
{
    public enum HopPlace { Ship, Ground, Facility }

    public static class HopLocation
    {
        public static HopPlace Of(bool inFacility, bool aboard, bool onGround) =>
            inFacility ? HopPlace.Facility : aboard && !onGround ? HopPlace.Ship : HopPlace.Ground;

        public static string Line(HopPlace place, string interior) =>
            place == HopPlace.Facility ? $"place {place}, interior {interior}" : $"place {place}";
    }
}
