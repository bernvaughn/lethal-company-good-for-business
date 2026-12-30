namespace GoodForBusiness.Logic
{
    public static class FacilitySide
    {
        public static bool Crosses(bool startInside, bool endInside) => startInside != endInside;
    }
}
