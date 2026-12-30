namespace GoodForBusiness.Logic
{
    /// <summary>
    /// Per-facility state (ladder, climb and landing data, refusals, door memories) belongs to one landing.
    /// A slime lives across moons, so it clears that state when the landing number changes.
    /// </summary>
    public static class FacilityState
    {
        /// <summary>True when the landing differs from the one the slime last saw. The caller then stores the new number and clears.</summary>
        public static bool Changed(int seenLanding, int landing) => seenLanding != landing;
    }
}
