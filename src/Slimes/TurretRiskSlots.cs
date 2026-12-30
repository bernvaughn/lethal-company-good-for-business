namespace GoodForBusiness.Slimes
{
    /// <summary>The signal that a turret was eaten. Waiting runners watch it.</summary>
    internal static class TurretRiskSlots
    {
        /// <summary>Counts up each time a too-big Porter eats a turret.</summary>
        public static int EatenGeneration { get; private set; }

        public static void RaiseTurretEaten() => EatenGeneration++;
    }
}
