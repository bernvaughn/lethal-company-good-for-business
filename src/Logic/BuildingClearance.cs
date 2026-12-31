using System;
using System.Globalization;

namespace GoodForBusiness.Logic
{
    /// <summary>What the game knows about a collider that a too-big slime's body overlaps.</summary>
    public struct ColliderFacts
    {
        public bool IsTrigger;
        public bool IsOwn;
        public bool IsShip;
        public bool IsItem;
        public bool IsCreature;
        public bool IsSlime;
        /// <summary>The longest side of the collider's bounding box, in metres.</summary>
        public float LargestExtent;
        /// <summary>The longest horizontal side of the collider's bounding box, in metres.</summary>
        public float LargestFlatExtent;
        /// <summary>The collider is ground: a TerrainCollider, or a name with "terrain" in it.</summary>
        public bool IsTerrain;
        /// <summary>How far the collider's nearest point rises above the floor under the body, in metres.</summary>
        public float RiseAboveFloor;
    }

    public enum ClearMove { Hop, Drift, Teleport }

    /// <summary>
    /// Room for the whole body of a too-big slime outside: a sphere of the real body radius plus a margin must not
    /// overlap a building, wall or large prop (also one that another mod spawned). No Unity types.
    /// </summary>
    public static class BuildingClearance
    {
        public const float CheckSeconds = 3f;
        /// <summary>Colliders smaller than this (largest side) are debris and never count.</summary>
        public const float SmallPropMeters = 0.5f;
        private const int MaxCandidates = 400;

        public static float TestRadius(float bodyRadius, float clearance) => bodyRadius + Math.Max(0f, clearance);

        /// <summary>The sphere is lifted for the bigger radius, so flat or sloped ground (up to 35 degrees) never counts.</summary>
        public static float CenterY(float floorY, float testRadius) => floorY + HopLanding.OutsideBodyLift(testRadius);

        /// <summary>Ground rises this much before it counts as a wall. Low ground by the ship platform never does.</summary>
        public const float TerrainWallMeters = 1.5f;

        public static bool Counts(ColliderFacts f) =>
            !(f.IsTrigger || f.IsOwn || f.IsShip || f.IsItem || f.IsCreature || f.IsSlime || f.LargestExtent < SmallPropMeters
              || (f.IsTerrain && f.RiseAboveFloor <= TerrainWallMeters));

        /// <summary>Props narrower than this (stools, chips, poles) are not walls to a slime inside the casino.</summary>
        public const float CasinoNarrowPropMeters = 0.8f;

        /// <summary>What a door-size slime inside the casino treats as a wall: as Counts, minus narrow props (largest horizontal side under 0.8 m).</summary>
        public static bool CasinoCounts(ColliderFacts f) => Counts(f) && f.LargestFlatExtent >= CasinoNarrowPropMeters;

        /// <summary>True when the body at this ground spot overlaps nothing. The callback gets the lifted sphere centre and the test radius.</summary>
        public static bool IsSpotClear(float x, float z, float floorY, float testRadius, Func<(float x, float y, float z), float, bool> overlaps) =>
            !overlaps((x, CenterY(floorY, testRadius), z), testRadius);

        public static float MaxSearch(float testRadius) => Math.Max(12f, 3f * testRadius);

        /// <summary>The nearest spot with ground whose body is clear. False when none lies within the search distance.</summary>
        public static bool NearestClear((float x, float z) start, float testRadius, float maxSearch,
            Func<(float x, float z), (bool ground, float y)> floorAt, Func<(float x, float y, float z), float, bool> overlaps,
            Func<(float x, float z), bool>? allowed, out (float x, float y, float z) spot)
        {
            spot = default;
            float step = Math.Max(ClearSpots.Step, testRadius / 4f);
            // Keep the spiral to about MaxCandidates points: widen the step when the search is wide.
            while (Math.Pow(maxSearch / step, 2) * Math.PI > MaxCandidates * 1.5) step *= 1.25f;
            var cands = ClearSpots.Candidates(start, step, maxSearch, (-1e6f, -1e6f), (1e6f, 1e6f), 0f, null, 0f);
            int n = 0;
            foreach (var c in cands)
            {
                if (++n > MaxCandidates * 2) break;
                if (allowed != null && !allowed(c)) continue;
                var (ground, y) = floorAt(c);
                if (!ground) continue;
                if (!IsSpotClear(c.x, c.z, y, testRadius, overlaps)) continue;
                spot = (c.x, y, c.z);
                return true;
            }
            return false;
        }

        public static ClearMove MoveFor(float distance, float hopMax, float radius)
        {
            if (distance <= hopMax) return ClearMove.Hop;
            if (distance <= Math.Max(3f, 1.5f * radius)) return ClearMove.Drift;
            return ClearMove.Teleport;
        }

        public static string MovedLine(string name, string layer, float d, int cargo) =>
            string.Format(CultureInfo.InvariantCulture, "Slime moved clear of {0} (layer {1}), {2:0.0} m", name, layer, d) + (cargo > 0 ? string.Format(CultureInfo.InvariantCulture, " (keeps {0} cargo)", cargo) : "");
    }
}
