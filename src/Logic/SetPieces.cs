namespace GoodForBusiness.Logic
{
    /// <summary>Items that another mod places as a fixed set-up. The Forager never takes them. The test is the item's type name.</summary>
    public static class SetPieces
    {
        /// <summary>The type of the beer mugs on the Lethal Casino bar (<c>BeerMugSpawner</c> spawns 4, with no parent or marker).</summary>
        public const string CasinoBeerTypeName = "LethalCasino.Custom.CasinoBeer";

        /// <summary>The label of the set-up that an item type belongs to, or null when it belongs to none.</summary>
        public static string? Of(string? typeName)
            => typeName == CasinoBeerTypeName ? "the Lethal Casino bar" : null;
    }
}
