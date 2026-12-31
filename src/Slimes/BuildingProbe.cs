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
        private static readonly Collider[] Buffer = new Collider[256];
        private static bool _fullLogged;

        public static float Clearance => GoodForBusinessPlugin.ModConfig.BuildingClearanceMeters.Value;

        /// <summary>True when a sphere of the test radius, lifted off the ground at this point, overlaps a counted collider.</summary>
        public static bool Blocked(Vector3 ground, float testRadius, Transform? self, out Collider? hit)
        {
            using var timer = FrameWatch.Time("building probe");
            hit = null;
            var round = StartOfRound.Instance;
            if (round == null) return false;
            var center = new Vector3(ground.x, BuildingClearance.CenterY(ground.y, testRadius), ground.z);
            int n = Physics.OverlapSphereNonAlloc(center, testRadius, Buffer, round.collidersAndRoomMaskAndDefault, QueryTriggerInteraction.Ignore);
            NoteFull(n);
            for (int i = 0; i < n; i++)
            {
                var c = Buffer[i];
                if (c == null || !BuildingClearance.Counts(FactsOf(c, self, round, ground))) continue;
                hit = c;
                return true;
            }
            // Where the probe grid stands in for the nav mesh (Gordion: containers, rails), the column test sees low boxes beside the body that the sphere misses.
            // Every too-big hop, rest and teleport spot and the live overlap check use this one test, so no spot needs "moved clear" after it.
            if (ProbedGround.Active(round)) return ColumnBlocked(ground, Mathf.Max(0.1f, testRadius - Clearance), 0f, self, out hit);
            return false;
        }

        /// <summary>
        /// The casino body test for a door-size slime: a sphere of the real body radius with no extra clearance, 0.1 m above the floor.
        /// Narrow props, items, creatures and slimes do not count (other slimes are tested by position in the runner).
        /// </summary>
        public static bool CasinoBlocked(Vector3 ground, float bodyRadius, Transform? self, out Collider? hit)
        {
            using var timer = FrameWatch.Time("building probe");
            hit = null;
            var round = StartOfRound.Instance;
            if (round == null) return false;
            var center = new Vector3(ground.x, ground.y + bodyRadius + 0.1f, ground.z);
            int n = Physics.OverlapSphereNonAlloc(center, bodyRadius, Buffer, round.collidersAndRoomMaskAndDefault, QueryTriggerInteraction.Ignore);
            NoteFull(n);
            for (int i = 0; i < n; i++)
            {
                var c = Buffer[i];
                if (c == null || !BuildingClearance.CasinoCounts(FactsOf(c, self, round, ground))) continue;
                hit = c;
                return true;
            }
            return false;
        }

        private static void NoteFull(int n)
        {
            if (n < Buffer.Length || _fullLogged) return;
            _fullLogged = true;
            ModLog.Warn("Body probe buffer is full (" + Buffer.Length + " colliders): a blocking collider may be missed.");
        }

        /// <summary>
        /// Column test for a landing spot: the nearest point of every solid collider (any layer the players collide with, Default included)
        /// to the body axis at a few heights. Catches a low box beside the body that the lifted sphere misses. Non-convex meshes are left to
        /// the sphere test, because their bounds would count a floor mesh as a wall.
        /// </summary>
        public static bool ColumnBlocked(Vector3 ground, float bodyRadius, float margin, Transform? self, out Collider? hit)
        {
            using var timer = FrameWatch.Time("building probe");
            hit = null;
            var round = StartOfRound.Instance;
            if (round == null) return false;
            float reach = bodyRadius + margin;
            var center = new Vector3(ground.x, ground.y + bodyRadius, ground.z);
            int n = Physics.OverlapBoxNonAlloc(center, new Vector3(reach, bodyRadius, reach), Buffer, Quaternion.identity, round.collidersAndRoomMaskAndDefault, QueryTriggerInteraction.Ignore);
            NoteFull(n);
            var heights = BodyClear.SampleHeights(bodyRadius);
            for (int i = 0; i < n; i++)
            {
                var c = Buffer[i];
                if (c == null || !(c is BoxCollider || c is SphereCollider || c is CapsuleCollider || (c is MeshCollider m && m.convex))) continue;
                var facts = FactsOf(c, self, round, ground);
                if (!BuildingClearance.Counts(facts)) continue;
                foreach (float h in heights)
                {
                    var p = ColliderPoint.Closest(c, new Vector3(ground.x, ground.y + h, ground.z));
                    if (!BodyClear.Blocks(facts, (p.x, p.y, p.z), (ground.x, ground.z), ground.y, bodyRadius, margin)) continue;
                    hit = c;
                    return true;
                }
            }
            return false;
        }

        /// <summary>The name and layer of a collider for a log line.</summary>
        public static string Describe(Collider? c) => c == null ? "?" : c.name + " (layer " + LayerMask.LayerToName(c.gameObject.layer) + ")";

        /// <summary>
        /// Height of the ground collider's nearest point to a probe 2 m above the body. Flat or sloped ground beneath gives about 0 or less.
        /// A wall or cliff near the body gives its height. Terrain uses a down raycast; other shapes go through ColliderPoint.
        /// </summary>
        private static float RiseOf(Collider c, Transform? self, Vector3? floorRef)
        {
            if (self == null && !floorRef.HasValue) return 0f;
            var origin = floorRef ?? self!.position;
            var probe = origin + Vector3.up * 2f;
            Vector3 p;
            if (c is TerrainCollider)
            {
                // Unity refuses ClosestPoint on terrain. The ground under the probe is the nearest point that counts.
                p = c.Raycast(new Ray(probe + Vector3.up * 50f, Vector3.down), out var hit, 100f) ? hit.point : ColliderPoint.OnBounds(c.bounds, probe);
            }
            else p = ColliderPoint.Closest(c, probe);
            return p.y - origin.y;
        }

        // Facts that do not depend on the caller, by collider instance id. Cleared every 20 s so a changed collider is read again.
        private struct Fixed { public bool IsShip, IsItem, IsCreature, IsSlime, IsTerrain; public float Largest, LargestFlat; }
        private static readonly System.Collections.Generic.Dictionary<int, Fixed> FixedFacts = new System.Collections.Generic.Dictionary<int, Fixed>();
        private static float _factsClearAt;

        internal static void ClearFactCache() => FixedFacts.Clear();

        internal static ColliderFacts FactsOf(Collider c, Transform? self, StartOfRound round, Vector3? floorRef = null)
        {
            if (Time.time >= _factsClearAt || FixedFacts.Count > 4000) { FixedFacts.Clear(); _factsClearAt = Time.time + 20f; }
            int id = c.GetInstanceID();
            if (!FixedFacts.TryGetValue(id, out var f))
            {
                var size = c.bounds.size;
                f = new Fixed
                {
                    IsShip = round.elevatorTransform != null && c.transform.IsChildOf(round.elevatorTransform),
                    IsItem = c.GetComponentInParent<GrabbableObject>() != null,
                    IsCreature = c.GetComponentInParent<EnemyAI>() is EnemyAI e && !(e is BusinessGooAI) || c.GetComponentInParent<GameNetcodeStuff.PlayerControllerB>() != null,
                    IsSlime = c.GetComponentInParent<BusinessGooAI>() != null,
                    Largest = Mathf.Max(size.x, Mathf.Max(size.y, size.z)),
                    LargestFlat = Mathf.Max(size.x, size.z),
                    IsTerrain = c is TerrainCollider || c.name.IndexOf("terrain", System.StringComparison.OrdinalIgnoreCase) >= 0,
                };
                FixedFacts[id] = f;
            }
            return new ColliderFacts
            {
                IsTrigger = c.isTrigger,
                IsOwn = self != null && c.transform.IsChildOf(self),
                IsShip = f.IsShip,
                IsItem = f.IsItem,
                IsCreature = f.IsCreature,
                IsSlime = f.IsSlime,
                LargestExtent = f.Largest,
                LargestFlatExtent = f.LargestFlat,
                IsTerrain = f.IsTerrain,
                RiseAboveFloor = RiseOf(c, self, floorRef),
            };
        }
    }
}
