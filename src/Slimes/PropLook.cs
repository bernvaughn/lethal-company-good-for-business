using GoodForBusiness.Logic;
using UnityEngine;

namespace GoodForBusiness.Slimes
{
    /// <summary>Code-built meshes and flat materials shared by the prop looks (Silk Bundle, Lucky Chip).</summary>
    internal static class PropLook
    {
        private static readonly System.Collections.Generic.Dictionary<Color, Material> Mats = new System.Collections.Generic.Dictionary<Color, Material>();

        public static Material Solid(Color color)
        {
            if (Mats.TryGetValue(color, out var m) && m != null) return m;
            var shader = Shader.Find("HDRP/Lit") ?? Shader.Find("Standard");
            var mat = new Material(shader) { name = "GoodForBusiness_Prop_" + ColorUtility.ToHtmlStringRGB(color) };
            foreach (var n in new[] { "_BaseColor", "_Color" })
                if (mat.HasProperty(n)) mat.SetColor(n, color);
            if (mat.HasProperty("_Smoothness")) mat.SetFloat("_Smoothness", 0.25f);
            if (mat.HasProperty("_Metallic")) mat.SetFloat("_Metallic", 0f);
            Mats[color] = mat;
            return mat;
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
