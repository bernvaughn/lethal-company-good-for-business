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

        /// <summary>A number that changes when the set of loose items changes. A napping slime wakes on it. Refreshes the snapshot when due.</summary>
        public static int Fingerprint()
        {
            var items = Items;
            if (Rules.Scans == _fingerScans) return _finger;
            _fingerScans = Rules.Scans;
            unchecked
            {
                int h = items.Length;
                for (int i = 0; i < items.Length; i++)
                {
                    var it = items[i];
                    if (it == null) continue;
                    bool loose = !it.isHeld && !it.isHeldByEnemy && !it.isInShipRoom && !it.isInElevator;
                    if (loose) h = h * 31 + it.GetInstanceID();
                }
                _finger = h;
            }
            return _finger;
        }
        private static int _finger, _fingerScans = -1;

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
