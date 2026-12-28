using GoodForBusiness.Logic;
using UnityEngine;

namespace GoodForBusiness.Slimes
{
    /// <summary>
    /// Live physics test of a too-big slime's body against buildings, walls and large props outside. It reads the colliders
    /// that exist now, so a building another mod spawned (the casino) is seen with no map.
    /// </summary>
    internal static class BuildingProbe
    {
        private static readonly Collider[] Buffer = new Collider[64];

        public static float Clearance => GoodForBusinessPlugin.ModConfig.BuildingClearanceMeters.Value;

        /// <summary>True when a sphere of the test radius, lifted off the ground at this point, overlaps a counted collider.</summary>
        public static bool Blocked(Vector3 ground, float testRadius, Transform? self, out Collider? hit)
        {
            hit = null;
            var round = StartOfRound.Instance;
            if (round == null) return false;
            var center = new Vector3(ground.x, BuildingClearance.CenterY(ground.y, testRadius), ground.z);
            int n = Physics.OverlapSphereNonAlloc(center, testRadius, Buffer, round.collidersAndRoomMaskAndDefault, QueryTriggerInteraction.Ignore);
            for (int i = 0; i < n; i++)
            {
                var c = Buffer[i];
                if (c == null || !BuildingClearance.Counts(FactsOf(c, self, round))) continue;
                hit = c;
                return true;
            }
            return false;
        }

        /// <summary>
        /// Height of the ground collider's nearest point to a probe 2 m above the body. Flat or sloped ground beneath gives about 0 or less.
        /// A wall or cliff near the body gives its height. Only convex colliders and terrain support ClosestPoint.
        /// </summary>
        private static float RiseOf(Collider c, Transform? self)
        {
            if (self == null) return 0f;
            bool ok = c is TerrainCollider || c is BoxCollider || c is SphereCollider || c is CapsuleCollider || (c is MeshCollider m && m.convex);
            var probe = self.position + Vector3.up * 2f;
            var p = ok ? c.ClosestPoint(probe) : c.bounds.ClosestPoint(probe);
            return p.y - self.position.y;
        }

        internal static ColliderFacts FactsOf(Collider c, Transform? self, StartOfRound round)
        {
            var size = c.bounds.size;
            return new ColliderFacts
            {
                IsTrigger = c.isTrigger,
                IsOwn = self != null && c.transform.IsChildOf(self),
                IsShip = round.elevatorTransform != null && c.transform.IsChildOf(round.elevatorTransform),
                IsItem = c.GetComponentInParent<GrabbableObject>() != null,
                IsCreature = c.GetComponentInParent<EnemyAI>() is EnemyAI e && !(e is BusinessGooAI) || c.GetComponentInParent<GameNetcodeStuff.PlayerControllerB>() != null,
                IsSlime = c.GetComponentInParent<BusinessGooAI>() != null,
                LargestExtent = Mathf.Max(size.x, Mathf.Max(size.y, size.z)),
                IsTerrain = c is TerrainCollider || c.name.IndexOf("terrain", System.StringComparison.OrdinalIgnoreCase) >= 0,
                RiseAboveFloor = RiseOf(c, self),
            };
        }
    }
}
