using System;
using System.Collections.Generic;

namespace GoodForBusiness.Slimes
{
    /// <summary>
    /// One risk-taker per load in a turret's fire, shared by Porters and Scavengers: its owner (0 = none)
    /// and when the last attempt began. Also the signal that a turret was eaten.
    /// </summary>
    internal static class TurretRiskSlots
    {
        public static readonly Dictionary<GrabbableObject, (int owner, float at)> Slots = new Dictionary<GrabbableObject, (int owner, float at)>();

        /// <summary>Each runner kind adds a test: is this slime id on a live job.</summary>
        public static readonly List<Func<int, bool>> LiveTests = new List<Func<int, bool>>();

        /// <summary>Counts up each time a too-big Porter eats a turret. Waiting runners watch it.</summary>
        public static int EatenGeneration { get; private set; }

        public static void RaiseTurretEaten() => EatenGeneration++;

        public static bool OwnerLive(int owner)
        {
            foreach (var t in LiveTests) if (t(owner)) return true;
            return false;
        }

        public static void Sweep()
        {
            List<GrabbableObject>? gone = null;
            foreach (var kv in Slots) if (kv.Key == null) (gone ??= new List<GrabbableObject>()).Add(kv.Key);
            if (gone != null) foreach (var k in gone) Slots.Remove(k);
        }

        public static void FreeAll(int owner)
        {
            List<GrabbableObject>? mine = null;
            foreach (var kv in Slots) if (kv.Value.owner == owner) (mine ??= new List<GrabbableObject>()).Add(kv.Key);
            if (mine != null) foreach (var k in mine) Slots[k] = (0, Slots[k].at);
        }
    }
}
