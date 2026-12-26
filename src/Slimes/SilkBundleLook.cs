using GoodForBusiness.Logic;
using UnityEngine;

namespace GoodForBusiness.Slimes
{
    /// <summary>The Silk Bundle look, built in code: a pale spindle with three darker silk bands.</summary>
    internal static class SilkBundleLook
    {
        public static readonly Color Silk = new Color(0.9f, 0.9f, 0.93f);
        public static readonly Color Band = new Color(0.55f, 0.57f, 0.62f);
        private static Mesh? _body, _ring;

        public static GameObject Build(Transform parent)
        {
            var root = new GameObject("SilkBundle");
            root.transform.SetParent(parent, false);
            _body ??= BananaLook.ToMesh(SilkBundleMesh.Spindle(0.3f, 0.07f, 0.6f, 14, 12), "GoodForBusiness_SilkBundle");
            _ring ??= BananaLook.ToMesh(SilkBundleMesh.Spindle(0.05f, 0.078f, 0.2f, 4, 12), "GoodForBusiness_SilkBand");
            root.AddComponent<MeshFilter>().sharedMesh = _body;
            root.AddComponent<MeshRenderer>().sharedMaterial = BananaLook.Solid(Silk);
            foreach (var x in new[] { -0.07f, 0f, 0.07f })
            {
                var ring = new GameObject("Band");
                ring.transform.SetParent(root.transform, false);
                ring.transform.localPosition = new Vector3(x, 0f, 0f);
                ring.AddComponent<MeshFilter>().sharedMesh = _ring;
                ring.AddComponent<MeshRenderer>().sharedMaterial = BananaLook.Solid(Band);
            }
            return root;
        }
    }
}
