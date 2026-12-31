using GoodForBusiness.Logic;
using UnityEngine;

namespace GoodForBusiness.Slimes
{
    /// <summary>The only place that asks a collider for its closest point. Unity refuses it on a terrain, a wheel or a non-convex mesh.</summary>
    internal static class ColliderPoint
    {
        public static bool Supported(Collider c) => ClosestPointRule.Supported(ShapeOf(c), c is MeshCollider m && m.convex);

        private static ColliderShape ShapeOf(Collider c) =>
            c is BoxCollider ? ColliderShape.Box
            : c is SphereCollider ? ColliderShape.Sphere
            : c is CapsuleCollider ? ColliderShape.Capsule
            : c is MeshCollider ? ColliderShape.Mesh
            : c is TerrainCollider ? ColliderShape.Terrain
            : c is WheelCollider ? ColliderShape.Wheel : ColliderShape.Other;

        /// <summary>The nearest point of the collider. A shape that Unity refuses answers with the nearest point of its bounds.</summary>
        public static Vector3 Closest(Collider c, Vector3 p) => Supported(c) ? c.ClosestPoint(p) : OnBounds(c.bounds, p);

        public static Vector3 OnBounds(Bounds b, Vector3 p) => b.ClosestPoint(p);
    }
}
