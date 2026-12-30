using System.Collections.Generic;

namespace GoodForBusiness.Slimes
{
    /// <summary>The signal that a turret was eaten. Waiting runners watch it.</summary>
    internal static class TurretRiskSlots
    {
        /// <summary>Counts up each time a too-big Porter eats a turret.</summary>
        public static int EatenGeneration { get; private set; }

        private static readonly HashSet<ulong> Eaten = new HashSet<ulong>();

        public static bool WasEaten(ulong id) => Eaten.Contains(id);
        public static void ClearEaten() => Eaten.Clear();

        public static void RaiseTurretEaten(ulong id)
        {
            Eaten.Add(id);
            EatenGeneration++;
        }
    }
}
