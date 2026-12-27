using System.Collections.Generic;
using GoodForBusiness.Patches;

namespace GoodForBusiness.Slimes
{
    /// <summary>
    /// Host only. Cargo that a too-big slime delivered this landing, by spitting it into the ship or by leaving it on the deck.
    /// No Porter or Scavenger takes it again. The set clears itself when a new landing starts.
    /// </summary>
    internal static class FinishedCargo
    {
        private static int _landing = -1;
        private static readonly HashSet<GrabbableObject> Items = new HashSet<GrabbableObject>();
        private static readonly HashSet<int> Bodies = new HashSet<int>();

        private static void Refresh()
        {
            if (_landing == SlimeLaunch.LandingId) return;
            _landing = SlimeLaunch.LandingId;
            Items.Clear();
            Bodies.Clear();
        }

        public static void Add(GrabbableObject? g)
        {
            if (g == null) return;
            Refresh();
            Items.Add(g);
            DropshipOpenPatch.Delivered.Remove(g);
            PorterRun.Dropped.Remove(g);
        }

        public static void AddBody(int player) { Refresh(); Bodies.Add(player); }

        public static bool Contains(GrabbableObject? g) { Refresh(); return g != null && Items.Contains(g); }

        public static bool ContainsBody(int player) { Refresh(); return Bodies.Contains(player); }
    }
}
