using System.Collections.Generic;
using GoodForBusiness.Core;
using GoodForBusiness.Logic;
using UnityEngine;

namespace GoodForBusiness.Slimes
{
    /// <summary>Builds the baby slime mesh, texture and material in code.</summary>
    public static class SlimeVisualFactory
    {
        public const float Diameter = 0.22f; // soccer ball
        private const float FloorY = -0.35f; // in unit-sphere space, where the bottom is cut flat
        private const int TexW = 256, TexH = 128;

        private static Mesh? _mesh;
        private static float _faceU = 0.5f;
        private static readonly Dictionary<(SlimeType, SlimeEmotion), Material> Materials = new Dictionary<(SlimeType, SlimeEmotion), Material>();

        /// <summary>Height of the flat bottom below the body centre, in metres.</summary>
        public static float BottomOffset => FloorY * Diameter;

        public static GameObject Build(Transform parent, SlimeType kind, Material? donor, SlimeEmotion emotion = SlimeEmotion.Happy)
        {
            var go = new GameObject("SlimeBody");
            go.transform.SetParent(parent, false);
            go.AddComponent<MeshFilter>().sharedMesh = GetMesh();
            var rend = go.AddComponent<MeshRenderer>();
            rend.sharedMaterial = GetMaterial(kind, emotion, donor);
            go.transform.localScale = Vector3.one * Diameter;
            // The mesh is built about its centre. Lift it so the flat bottom sits on the parent's origin.
            go.transform.localPosition = new Vector3(0f, -FloorY * Diameter, 0f);
            return go;
        }

        /// <summary>Swap the face. Only the material changes, so bobbing, facing and scale are untouched.</summary>
        public static void SetEmotion(Renderer r, SlimeType kind, SlimeEmotion emotion, Material? donor)
        {
            r.sharedMaterial = GetMaterial(kind, emotion, donor);
        }

        private static Mesh GetMesh()
        {
            if (_mesh != null) return _mesh;
            var tmp = GameObject.CreatePrimitive(PrimitiveType.Sphere);
            var src = tmp.GetComponent<MeshFilter>().sharedMesh;
            var verts = src.vertices; // unit sphere has radius 0.5
            var uvs = src.uv;
            float floor = FloorY * 0.5f;
            float best = float.MinValue;
            for (int i = 0; i < verts.Length; i++)
            {
                verts[i].y = SlimeShape.FlattenY(verts[i].y, floor);
                verts[i] *= 2f; // radius 1
                if (verts[i].z > best && Mathf.Abs(verts[i].y) < 0.5f)
                {
                    best = verts[i].z;
                    _faceU = uvs[i].x;
                }
            }
            var mesh = new Mesh { name = "GoodForBusiness_SlimeMesh" };
            mesh.vertices = verts;
            mesh.uv = uvs;
            mesh.triangles = src.triangles;
            mesh.RecalculateNormals();
            mesh.RecalculateBounds();
            Object.Destroy(tmp);
            _mesh = mesh;
            return mesh;
        }

        private static Material GetMaterial(SlimeType kind, SlimeEmotion emotion, Material? donor)
        {
            if (Materials.TryGetValue((kind, emotion), out var cached) && cached != null) return cached;
            GetMesh(); // sets the face U
            var shader = Shader.Find("HDRP/Lit");
            Material mat = shader != null ? new Material(shader) : (donor != null ? new Material(donor) : new Material(Shader.Find("Standard")));
            var tex = MakeTexture(kind, emotion);
            foreach (var n in new[] { "_BaseColorMap", "_MainTex" })
                if (mat.HasProperty(n)) mat.SetTexture(n, tex);
            foreach (var n in new[] { "_BaseColor", "_Color" })
                if (mat.HasProperty(n)) mat.SetColor(n, Color.white);
            mat.name = "GoodForBusiness_Slime_" + kind + "_" + emotion;
            Materials[(kind, emotion)] = mat;
            return mat;
        }

        private static Texture2D MakeTexture(SlimeType kind, SlimeEmotion emotion)
        {
            var tex = new Texture2D(TexW, TexH, TextureFormat.RGBA32, false)
            {
                wrapMode = TextureWrapMode.Repeat,
                filterMode = FilterMode.Bilinear,
                name = "GoodForBusiness_SlimeTex_" + kind + "_" + emotion
            };
            var px = new Color32[TexW * TexH];
            // The face covers 0.3 of the texture width, centred on the forward vertex.
            const float faceWidth = 0.3f;
            const float faceV0 = 0.25f, faceV1 = 0.85f;
            for (int y = 0; y < TexH; y++)
            {
                float v = (y + 0.5f) / TexH;
                var c = SlimeShape.BodyColor(kind, v);
                for (int x = 0; x < TexW; x++)
                {
                    float u = (x + 0.5f) / TexW;
                    float du = u - _faceU;
                    if (du > 0.5f) du -= 1f;
                    if (du < -0.5f) du += 1f;
                    float fu = du / faceWidth + 0.5f;
                    float fv = (v - faceV0) / (faceV1 - faceV0);
                    bool face = SlimeShape.IsFaceFeature(fu, fv, emotion);
                    px[y * TexW + x] = face
                        ? new Color32(15, 10, 10, 255)
                        : new Color32((byte)(c.R * 255), (byte)(c.G * 255), (byte)(c.B * 255), 255);
                }
            }
            tex.SetPixels32(px);
            tex.Apply();
            return tex;
        }
    }
}
