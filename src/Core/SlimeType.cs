namespace GoodForBusiness.Core
{
    /// <summary>Saved ids are explicit. Never renumber a kind. Ids 6 (Banana) and 8 (Battery) are retired, never reuse them.</summary>
    public enum SlimeType
    {
        None = 0,
        Equipment = 1,
        BeeLover = 2,
        Medic = 3,
        Lantern = 4,
        Scout = 5,
        Prospector = 7,
        Rescue = 9,
        Porter = 10,
        Scavenger = 11,
        Casino = 12,
        Distraction = 13,
        Cooking = 14,
        Forager = 15
    }
}
