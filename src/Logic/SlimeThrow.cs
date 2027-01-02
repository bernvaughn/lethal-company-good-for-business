using System;
using System.Collections.Generic;
using System.Globalization;

namespace GoodForBusiness.Logic
{
    /// <summary>Where a delivering slime stands when it throws one thing onto the ship deck.</summary>
    public enum ThrowFrom { Doorway, ThroughDoor, OverHull }

    /// <summary>
    /// The throw: the one action every delivering slime uses to put its cargo on the ship. Pure rules, no Unity types.
    /// A slime first gets to the doorway (walk, hop, squeeze or super jump), then throws each thing onto a free deck spot nearby.
    /// A slime that cannot reach the doorway in time, or is too big to enter, throws from where it stands outside:
    /// through the open door when the line is clear, else over the hull.
    /// </summary>
    public static class SlimeThrow
    {
        /// <summary>Seconds a carrier may go without progress toward the doorway before it throws from outside.</summary>
        public const float ReachSeconds = PorterStuck.OtherApproachSeconds;

        /// <summary>Seconds between two things leaving the slime.</summary>
        public const float GapSeconds = CargoSpit.GapSeconds;

        /// <summary>The squash before each throw, in seconds.</summary>
        public const float WindUpSeconds = 0.25f;

        /// <summary>How far from the door threshold still counts as the doorway, before the body radius.</summary>
        public const float DoorwayMeters = 1.5f;

        /// <summary>Radius of a loose item on the deck, for the spacing rule.</summary>
        public const float ItemRadius = 0.3f;

        /// <summary>Clear gap between the edges of two things on the deck. Same gap as the chips bags.</summary>
        public const float EdgeGap = CasinoChipSpot.BagGap;

        /// <summary>The smaller gap a second pass accepts when the deck is crowded. Things still never overlap.</summary>
        public const float CrowdedEdgeGap = 0.05f;

        /// <summary>Half a body of a player, for the spot rule.</summary>
        public const float PlayerRadius = 0.6f;

        /// <summary>True when the slime stands on the ship floor or the ramp, within reach of the threshold.</summary>
        public static bool InDoorwayZone(float flatToThreshold, float bodyRadius, bool onShipFloorOrRamp) =>
            onShipFloorOrRamp && flatToThreshold <= DoorwayMeters + Math.Max(0f, bodyRadius);

        /// <summary>
        /// Where to throw from. The doorway needs the zone, an open door and a free spot. Else through the door when it is open and
        /// the line is clear. Else over the hull. A thing is never left outside.
        /// </summary>
        public static ThrowFrom Decide(bool inDoorwayZone, bool doorOpen, bool lineClear, bool spotFound)
        {
            if (inDoorwayZone && doorOpen && spotFound) return ThrowFrom.Doorway;
            if (doorOpen && lineClear && spotFound) return ThrowFrom.ThroughDoor;
            return ThrowFrom.OverHull;
        }

        /// <summary>
        /// The point a door-size carrier aims at: the door threshold, ship-local, moved <paramref name="inward"/> metres inside.
        /// A zero inward is the threshold itself. Ship-local metres on the XZ plane. The normal points out of the ship.
        /// </summary>
        public static (float x, float z) DoorwayGoal(float thresholdX, float thresholdZ, float normalX, float normalZ, float inward = 0f) =>
            (thresholdX - normalX * inward, thresholdZ - normalZ * inward);

        /// <summary>Whether a super jump with a goal aboard is turned into a landing on the ground at the foot of the way in.</summary>
        public static bool RetargetsAboardGoal(bool carryHome, bool tooBig, bool startAboard, bool goalAboard) =>
            carryHome && !tooBig && !startAboard && goalAboard;

        /// <summary>True when a deck spot is free: clear of the door lane and stations, of every item, used spot and player.</summary>
        public static bool SpotFree(float x, float z, Func<float, float, bool> keepClear,
            IReadOnlyList<(float x, float z)> items, IReadOnlyList<(float x, float z)> used, IReadOnlyList<(float x, float z)> players, float edgeGap)
        {
            if (keepClear(x, z)) return false;
            float minThing = 2f * ItemRadius + Math.Max(0f, edgeGap);
            foreach (var t in items) if (Dist(x, z, t.x, t.z) < minThing) return false;
            foreach (var t in used) if (Dist(x, z, t.x, t.z) < minThing) return false;
            float minPlayer = ItemRadius + PlayerRadius;
            foreach (var t in players) if (Dist(x, z, t.x, t.z) < minPlayer) return false;
            return true;
        }

        /// <summary>The index of the first free candidate (candidates come nearest first), or -1. A first pass keeps the full gap.</summary>
        public static int PickSpot(IReadOnlyList<(float x, float z)> candidates, Func<float, float, bool> keepClear,
            IReadOnlyList<(float x, float z)> items, IReadOnlyList<(float x, float z)> used, IReadOnlyList<(float x, float z)> players)
        {
            foreach (float gap in new[] { EdgeGap, CrowdedEdgeGap })
                for (int i = 0; i < candidates.Count; i++)
                    if (SpotFree(candidates[i].x, candidates[i].z, keepClear, items, used, players, gap)) return i;
            return -1;
        }

        public static string FromText(ThrowFrom from) => from switch
        {
            ThrowFrom.Doorway => "from the doorway",
            ThrowFrom.ThroughDoor => "from outside, through the door",
            _ => "from outside, over the hull",
        };

        /// <summary>The one log line of a throw.</summary>
        public static string Line(string kind, string item, ThrowFrom from, float x, float y, float z) =>
            kind + " Slime: throws " + item + " " + FromText(from) + " to ship-local (" + F(x) + ", " + F(y) + ", " + F(z) + ")";

        /// <summary>The throws of one landing, by where the slime stood. Printed at take-off.</summary>
        public sealed class ThrowTally
        {
            private int _doorway, _through, _hull;

            public int Total => _doorway + _through + _hull;

            public void Count(ThrowFrom from)
            {
                switch (from)
                {
                    case ThrowFrom.Doorway: _doorway++; break;
                    case ThrowFrom.ThroughDoor: _through++; break;
                    default: _hull++; break;
                }
            }

            public void Reset() { _doorway = 0; _through = 0; _hull = 0; }

            public string Line() =>
                "Slime throws: from the doorway " + _doorway + ", through the door " + _through + ", over the hull " + _hull;
        }

        public static readonly ThrowTally Tally = new ThrowTally();

        private static float Dist(float ax, float az, float bx, float bz)
        {
            float dx = ax - bx, dz = az - bz;
            return (float)Math.Sqrt(dx * dx + dz * dz);
        }

        private static string F(float v) => v.ToString("0.00", CultureInfo.InvariantCulture);
    }
}
