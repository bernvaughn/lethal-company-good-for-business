using GoodForBusiness.Logic;
using UnityEngine;

namespace GoodForBusiness.Slimes
{
    /// <summary>Code-built banana and stem meshes and flat materials. Shared by the Slime Banana, the calm mark and the slime stem.</summary>
    internal static class BananaLook
    {
        public static readonly Color Yellow = new Color(1f, 0.87f, 0.2f);
        public static readonly Color Brown = new Color(0.4f, 0.27f, 0.1f);

        private static Mesh? _banana;
        private static Mesh? _stem;
        private static readonly System.Collections.Generic.Dictionary<Color, Material> Mats = new System.Collections.Generic.Dictionary<Color, Material>();

        /// <summary>A banana about 0.2 m long, bent, lying along X.</summary>
        public static Mesh Banana() => _banana != null ? _banana : (_banana = ToMesh(BananaMesh.Tube(0.2f, 0.028f, 0.008f, 75f, 14, 10), "GoodForBusiness_Banana"));

        /// <summary>A short, slightly bent stem in unit-sphere space (the slime body mesh has radius 0.5 to 1).</summary>
        public static Mesh Stem() => _stem != null ? _stem : (_stem = ToMesh(BananaMesh.Tube(0.28f, 0.07f, 0.06f, 30f, 6, 8), "GoodForBusiness_BananaStem"));

        public static Material Solid(Color color)
        {
            if (Mats.TryGetValue(color, out var m) && m != null) return m;
            var shader = Shader.Find("HDRP/Lit") ?? Shader.Find("Standard");
            var mat = new Material(shader) { name = "GoodForBusiness_Banana_" + ColorUtility.ToHtmlStringRGB(color) };
            foreach (var n in new[] { "_BaseColor", "_Color" })
                if (mat.HasProperty(n)) mat.SetColor(n, color);
            if (mat.HasProperty("_Smoothness")) mat.SetFloat("_Smoothness", 0.25f);
            if (mat.HasProperty("_Metallic")) mat.SetFloat("_Metallic", 0f);
            Mats[color] = mat;
            return mat;
        }

        /// <summary>A banana object: mesh and renderer on a child of <paramref name="parent"/>.</summary>
        public static GameObject Build(Transform parent, string name = "Banana")
        {
            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            go.AddComponent<MeshFilter>().sharedMesh = Banana();
            go.AddComponent<MeshRenderer>().sharedMaterial = Solid(Yellow);
            return go;
        }

        /// <summary>Adds the brown stem to a Banana Slime body. The body is a unit sphere, scaled by the slime diameter.</summary>
        public static GameObject AddStem(Transform body)
        {
            var go = new GameObject("BananaStem");
            go.transform.SetParent(body, false);
            go.AddComponent<MeshFilter>().sharedMesh = Stem();
            go.AddComponent<MeshRenderer>().sharedMaterial = Solid(Brown);
            // The tube lies along X. Stand it up at the top of the body, leaning a little.
            go.transform.localRotation = Quaternion.Euler(0f, 0f, 78f);
            go.transform.localPosition = new Vector3(0.03f, 0.5f, 0f);
            return go;
        }

        internal static Mesh ToMesh(SlimeMeshData data, string name)
        {
            int n = data.VertexCount;
            var v = new Vector3[n];
            var nor = new Vector3[n];
            var uv = new Vector2[n];
            for (int i = 0; i < n; i++)
            {
                v[i] = new Vector3(data.Positions[i * 3], data.Positions[i * 3 + 1], data.Positions[i * 3 + 2]);
                nor[i] = new Vector3(data.Normals[i * 3], data.Normals[i * 3 + 1], data.Normals[i * 3 + 2]);
                uv[i] = new Vector2(data.Uvs[i * 2], data.Uvs[i * 2 + 1]);
            }
            var mesh = new Mesh { name = name, vertices = v, normals = nor, uv = uv, triangles = data.Triangles };
            mesh.RecalculateBounds();
            return mesh;
        }
    }
}
