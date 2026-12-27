using UnityEngine;

namespace GoodForBusiness.Slimes
{
    /// <summary>
    /// A local, look-only copy of an item, so the eat show can fly it into the mouth after the real item is gone.
    /// No colliders, no scripts, not networked.
    /// </summary>
    internal static class EatProxy
    {
        private const int MaxParts = 8;

        /// <summary>Copy each enabled mesh of the item at its world pose. Null when nothing renders.</summary>
        public static GameObject? Snapshot(GrabbableObject item)
        {
            if (item == null) return null;
            var root = new GameObject("GfbEatProxy");
            root.transform.SetPositionAndRotation(item.transform.position, item.transform.rotation);
            int parts = 0;
            foreach (var mr in item.GetComponentsInChildren<MeshRenderer>(false))
            {
                if (parts >= MaxParts) break;
                var mf = mr.GetComponent<MeshFilter>();
                if (!mr.enabled || mf == null || mf.sharedMesh == null) continue;
                var part = NewPart(root.transform, mr.transform, mr.transform.lossyScale);
                part.AddComponent<MeshFilter>().sharedMesh = mf.sharedMesh;
                part.AddComponent<MeshRenderer>().sharedMaterials = mr.sharedMaterials;
                parts++;
            }
            foreach (var sk in item.GetComponentsInChildren<SkinnedMeshRenderer>(false))
            {
                if (parts >= MaxParts) break;
                if (!sk.enabled || sk.sharedMesh == null) continue;
                var baked = new Mesh();
                sk.BakeMesh(baked, true);
                var part = NewPart(root.transform, sk.transform, Vector3.one);
                part.AddComponent<MeshFilter>().sharedMesh = baked;
                part.AddComponent<MeshRenderer>().sharedMaterials = sk.sharedMaterials;
                parts++;
            }
            if (parts == 0) { Object.Destroy(root); return null; }
            return root;
        }

        private static GameObject NewPart(Transform root, Transform src, Vector3 worldScale)
        {
            var go = new GameObject("Part");
            go.transform.SetParent(root, false);
            go.transform.SetPositionAndRotation(src.position, src.rotation);
            go.transform.localScale = worldScale;
            return go;
        }
    }
}
