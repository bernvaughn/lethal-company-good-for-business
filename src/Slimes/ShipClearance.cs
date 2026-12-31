using GoodForBusiness.Logic;
using UnityEngine;

namespace GoodForBusiness.Slimes
{
    /// <summary>
    /// Room checks for a slime's whole body, and the search for a clear spot on the ship floor.
    /// Every spawn, grow, recall, rescue and separation move uses it.
    /// </summary>
    internal static class ShipClearance
    {
        public const float DoorKeepOut = 1.5f;
        private const float MaxSearch = 6f;
        private const float SameFloor = 0.3f;
        private static HangarShipDoor? _door;

        public static HangarShipDoor? Door => _door != null ? _door : (_door = Object.FindObjectOfType<HangarShipDoor>());

        /// <summary>The ship layers a body must not overlap. Slimes and scrap are not in it, so they never block.</summary>
        public static int BodyMask(StartOfRound round) =>
            round.collidersAndRoomMaskAndDefault | LayerMask.GetMask("PlaceableShipObjects", "Railing");

        /// <summary>True when the body is within the door keep-out. Flat distance to the door.</summary>
        public static bool DoorZone(Vector3 pos, float radius)
        {
            if (!ShipExit.TryThresholdWorld(StartOfRound.Instance, out var thr)) return false;
            var d = pos - thr;
            d.y = 0f;
            return d.magnitude < DoorKeepOut + radius;
        }

        private static bool IsMine(Collider c, Transform? root) => root != null && c.transform.IsChildOf(root);

        /// <summary>
        /// True when no wall, door, furniture or frame overlaps the body. A capsule covers the body, then rays from a ring
        /// toward the centre catch a surface inside the body that a concave mesh hides from the capsule.
        /// </summary>
        public static bool IsBodyClear(Vector3 center, float floorY, float radius, float probeHeight, Transform? ignoreRoot, out Collider? hit, float stepAllowance = 0f)
        {
            hit = null;
            var round = StartOfRound.Instance;
            if (round == null) return true;
            int mask = BodyMask(round);
            float bottom = floorY + 0.05f + stepAllowance + radius * 0.5f;
            float top = Mathf.Max(bottom + 0.02f, floorY + probeHeight);
            float half = (top - bottom) * 0.5f;
            var mid = new Vector3(center.x, bottom + half, center.z);
            // A vertical capsule: the round body, not a square box whose corners reach 1.41 radii.
            float lowC = bottom + radius, highC = Mathf.Max(lowC, top - radius);
            foreach (var col in Physics.OverlapCapsule(new Vector3(center.x, lowC, center.z), new Vector3(center.x, highC, center.z), radius, mask, QueryTriggerInteraction.Ignore))
            {
                if (IsMine(col, ignoreRoot)) continue;
                hit = col;
                return false;
            }
            float ring = radius * 1.5f;
            foreach (var (x, z) in SlimeBody.RingPoints(8))
            {
                var dir = new Vector3(-x, 0f, -z);
                var origin = mid + new Vector3(x, 0f, z) * ring;
                foreach (var h in Physics.RaycastAll(origin, dir, ring, mask, QueryTriggerInteraction.Ignore))
                {
                    if (IsMine(h.collider, ignoreRoot)) continue;
                    if (ring - h.distance >= radius) continue; // the surface is outside the body
                    hit = h.collider;
                    return false;
                }
            }
            return true;
        }

        /// <summary>The floor under a point (ray down from 1 m above). onShip is true when it is part of the ship.</summary>
        public static bool FloorAt(Vector3 point, Transform? ignoreRoot, out float y, out bool onShip)
        {
            y = 0f;
            onShip = false;
            var round = StartOfRound.Instance;
            if (round == null) return false;
            float best = float.MaxValue;
            foreach (var h in Physics.RaycastAll(point + Vector3.up, Vector3.down, 5f, round.collidersAndRoomMaskAndDefault, QueryTriggerInteraction.Ignore))
            {
                if (IsMine(h.collider, ignoreRoot) || h.distance >= best) continue;
                best = h.distance;
                y = h.point.y;
                onShip = round.elevatorTransform != null && h.collider.transform.IsChildOf(round.elevatorTransform);
            }
            return best < float.MaxValue;
        }

        /// <summary>
        /// True when the point is on the ship: in the room bounds, or standing on a ship floor.
        /// A second deck or a wider ship lies outside the room bounds, so the floor under the point decides.
        /// </summary>
        /// <summary>True when the doorway keep-out applies now: on the descent and when landed, not in orbit or at take-off.</summary>
        public static bool KeepOutActive(StartOfRound? round) => round != null && DoorKeepOutRule.Active(round.inShipPhase, round.shipIsLeaving);

        public static bool InShip(Vector3 p)
        {
            var round = StartOfRound.Instance;
            if (round == null) return false;
            if (round.shipInnerRoomBounds != null && round.shipInnerRoomBounds.bounds.Contains(p)) return true;
            return FloorAt(p, null, out _, out bool onShip) && onShip;
        }

        /// <summary>
        /// Finds the nearest spot on the ship floor where the whole body fits and no other slime sits. With minMove, a spot closer than that to the start is skipped, and the search returns false when none is left.
        /// Spots on the same floor level come first. With claims, the spot is claimed. With no spot, falls back to the room centre.
        /// </summary>
        public static bool FindClearSpot(Vector3 near, float radius, float probeHeight, Transform? ignoreRoot, SpotClaims? claims, float minFromDoor, out Vector3 spot, float minMove = 0f, float maxSearch = MaxSearch, int maxCandidates = int.MaxValue)
        {
            spot = near;
            var round = StartOfRound.Instance;
            if (round == null || round.shipInnerRoomBounds == null) return false;
            var b = round.shipInnerRoomBounds.bounds;
            if (ShipWalkMap.ShipExtent(out var extent)) b.Encapsulate(extent); // wider and two-storey ships
            (float, float)? doorPos = minFromDoor > 0f && ShipExit.TryThresholdWorld(round, out var thr) ? (thr.x, thr.z) : ((float, float)?)null;
            float startFloor = near.y;
            bool hasStart = FloorAt(near, ignoreRoot, out float sf, out _);
            if (hasStart) startFloor = sf;
            float lift = hasStart ? Mathf.Clamp(near.y - sf, 0f, 0.5f) : 0f;
            var discs = SlimeHopper.CollectDiscs(ignoreRoot);
            var cands = ClearSpots.Candidates((near.x, near.z), ClearSpots.Step, maxSearch, (b.min.x, b.min.z), (b.max.x, b.max.z), radius, doorPos, minFromDoor, minMove);
            for (int pass = 0; pass < 2; pass++)
            {
                int pp = pass;
                float fy = 0f;
                // Cheap filters first (bodies, claims). The limit counts only the physics checks.
                int idx = ClearSpots.Pick(cands,
                    c => HopTargets.IsClear(c, radius, discs) && (claims == null || claims.IsFree(c.x, c.z, radius)),
                    c =>
                    {
                        if (DriveDeadline.Expired) return false;
                        if (!FloorAt(new Vector3(c.x, near.y + 0.5f, c.z), ignoreRoot, out fy, out bool onShip) || !onShip) return false;
                        var cand = new Vector3(c.x, fy, c.z);
                        if (ShipWalkMap.Ready && ShipWalkMap.OverlapsOpening(cand, radius)) return false; // never rest in a doorway
                        if (ShipDoorGate.IsOuterSpot(cand) || ShipDoorGate.Blocks(round, near, cand, DoorCross.Nudge, false)) return false; // never across a shut door
                        if (pp == 0 && hasStart && Mathf.Abs(fy - startFloor) > SameFloor) return false;
                        return IsBodyClear(cand, fy, radius, probeHeight, ignoreRoot, out _);
                    }, maxCandidates);
                if (DriveDeadline.Expired) return false;
                if (idx < 0) continue;
                var found = cands[idx];
                spot = new Vector3(found.x, fy + lift, found.z);
                claims?.Claim(found.x, found.z, radius);
                return true;
            }
            if (minMove > 0f) return false; // the caller widens the search or takes a safe floor point, and logs once
            if (hasStart && ShipWalkMap.NearestShipFloor(near, out var deckFloor, radius) && !ShipDoorGate.Blocks(round, near, deckFloor, DoorCross.Nudge, false))
            {
                spot = new Vector3(deckFloor.x, deckFloor.y + lift, deckFloor.z); // the same deck, before the room centre
                claims?.Claim(spot.x, spot.z, radius);
                return true;
            }
            var centre = b.center;
            spot = FloorAt(centre, ignoreRoot, out float cy, out _) ? new Vector3(centre.x, cy + lift, centre.z) : centre;
            claims?.Claim(spot.x, spot.z, radius);
            if (ModLog.DebugOn) ModLog.DebugEvery($"No clear spot found near {near}. Using the middle of the ship.");
            return true;
        }
    }
}
