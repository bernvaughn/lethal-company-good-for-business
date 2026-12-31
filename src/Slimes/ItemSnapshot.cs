using GoodForBusiness.Logic;
using UnityEngine;

namespace GoodForBusiness.Slimes
{
    /// <summary>
    /// One scene scan every two seconds, shared by every slime. A pile build, a body scan or a trap list reads these arrays
    /// and never scans the scene itself. An entry can be destroyed after the scan: the reader tests it for null.
    /// </summary>
    internal static class ItemSnapshot
    {
        private static readonly ItemSnapshotRules Rules = new ItemSnapshotRules();
        private static GrabbableObject[] _items = System.Array.Empty<GrabbableObject>();
        private static Turret[] _turrets = System.Array.Empty<Turret>();
        private static Landmine[] _mines = System.Array.Empty<Landmine>();

        public static int Scans => Rules.Scans;

        private static void Refresh()
        {
            if (!Rules.Due(Time.time)) return;
            _items = Object.FindObjectsOfType<GrabbableObject>();
            _turrets = Object.FindObjectsOfType<Turret>();
            _mines = Object.FindObjectsOfType<Landmine>();
        }

        public static GrabbableObject[] Items { get { Refresh(); return _items; } }
        public static Turret[] Turrets { get { Refresh(); return _turrets; } }
        public static Landmine[] Mines { get { Refresh(); return _mines; } }

        /// <summary>Forces the next read to scan again (a new round).</summary>
        public static void Invalidate() => Rules.Invalidate();
    }
}
