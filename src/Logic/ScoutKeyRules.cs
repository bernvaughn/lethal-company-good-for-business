using System.Collections.Generic;

namespace GoodForBusiness.Logic
{
    public struct KeyFacts
    {
        public bool IsKey;
        public bool HeldByPlayer;
        public bool HeldByEnemy;
        public bool HasParent;
        public bool InShip;
        public bool InFacility;
        public bool Spawned;
        public bool ClaimedByOther;
        public bool OnCompanyCounter;
    }

    /// <summary>What a grown Scout may take and how it carries and drops keys. No Unity types.</summary>
    public static class ScoutKeyRules
    {
        public const int ShownKeys = 3;
        /// <summary>Two dropped keys are at least this far apart, in meters.</summary>
        public const float DropGapMeters = 0.35f;

        /// <summary>Null when the Scout may take the key. Else the reason it may not.</summary>
        public static string? TakeWhy(KeyFacts f)
        {
            if (!f.IsKey) return "not a key";
            if (!f.Spawned) return "not spawned";
            if (f.HeldByPlayer) return "held by a player";
            if (f.HeldByEnemy) return "held by a creature";
            if (f.HasParent) return "on a parent";
            if (f.InShip) return "in the ship";
            if (f.OnCompanyCounter) return "on the Company counter";
            if (!f.InFacility) return "not in the facility";
            if (f.ClaimedByOther) return "claimed by another slime";
            return null;
        }

        public static bool Shown(int slot) => slot >= 0 && slot < ShownKeys;

        /// <summary>The place of a shown key on the hat band, as fractions of body radius (x, z) and body height (y).</summary>
        public static (float x, float y, float z) HatSlot(int slot)
        {
            int s = slot < 0 ? 0 : slot >= ShownKeys ? ShownKeys - 1 : slot;
            double a = (90.0 + 120.0 * s) * System.Math.PI / 180.0;
            return ((float)(System.Math.Cos(a) * 0.32), 0.98f, (float)(System.Math.Sin(a) * 0.32));
        }

        public static string TagLine(int keys) => keys <= 0 ? "" : "Keys: " + keys;

        /// <summary>True when a new spot is too close to one chosen already.</summary>
        public static bool TooClose(IReadOnlyList<(float x, float z)> chosen, float x, float z)
        {
            foreach (var c in chosen)
            {
                float dx = c.x - x, dz = c.z - z;
                if (dx * dx + dz * dz < DropGapMeters * DropGapMeters) return true;
            }
            return false;
        }

        /// <summary>The drop spots for a number of keys around a point, none inside another. Offsets, not world points.</summary>
        public static List<(float x, float z)> DropOffsets(int count, float bodyRadius)
        {
            var result = new List<(float x, float z)>();
            var cands = DropSpots.Candidates(0f, DropSpots.RadiiFor(bodyRadius), 12);
            foreach (var c in cands)
            {
                if (result.Count >= count) break;
                if (!TooClose(result, c.x, c.z)) result.Add(c);
            }
            return result;
        }

        /// <summary>
        /// True when the carried keys go down now: the Scout is aboard again (end of trip, head-home, recall, take-off), or it grew too big.
        /// Death, capture and despawn drop the keys at once on their own paths.
        /// </summary>
        public static bool DropNow(int carried, bool tooBig, bool inFacility, bool aboard)
            => carried > 0 && (tooBig || (!inFacility && aboard));
    }
}
