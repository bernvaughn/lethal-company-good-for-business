namespace GoodForBusiness.Logic
{
    /// <summary>
    /// The version of everything this mod writes into a save slot. Bump it together with
    /// <see cref="GrownSlimeSave.Version"/> when the grown slime JSON changes in a way an older build cannot read.
    /// </summary>
    public static class SaveFormat
    {
        public const int Current = 1;
        public const string Key = "GoodForBusiness_SaveFormat";

        /// <summary>True when the stored number comes from a newer build. A missing key means version 1.</summary>
        public static bool IsNewer(int? stored) => (stored ?? 1) > Current;

        /// <summary>The number to write: never lower than a number already stored.</summary>
        public static int ToWrite(int? stored) => stored.HasValue && stored.Value > Current ? stored.Value : Current;
    }
}
