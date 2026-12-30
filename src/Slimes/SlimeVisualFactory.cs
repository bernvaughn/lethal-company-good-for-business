using System.Collections.Generic;
using GoodForBusiness.Core;
using GoodForBusiness.Logic;
using UnityEngine;

namespace GoodForBusiness.Slimes
{
    /// <summary>Builds the baby slime mesh, texture and material in code.</summary>
    public static class SlimeVisualFactory
    {
        public const float Diameter = DeadSlimeBox.Diameter; // soccer ball
        private const float FloorY = DeadSlimeBox.FloorY; // in unit-sphere space, where the bottom is cut flat
        private const int TexW = 1024, TexH = 512;

        private static Mesh? _mesh;
        private static float _faceU = 0.5f;
        private static readonly Dictionary<(SlimeType, SlimeEmotion, bool, EyeStyle, bool, float, float), Material> Materials = new Dictionary<(SlimeType, SlimeEmotion, bool, EyeStyle, bool, float, float), Material>();

        private static bool Classic => GoodForBusinessPlugin.ModConfig.ClassicLooks.Value;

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
            if (Classic)
            {
                if (kind == SlimeType.Porter) AddHandle(go.transform);
                if (kind == SlimeType.Scavenger) AddBones(go.transform);
                if (kind == SlimeType.Forager) AddLeaves(go.transform);
                if (kind == SlimeType.Cooking) AddChefHat(go.transform, donor);
            }
            else
            {
                DecorBuilder.Build(go.transform, kind, emotion == SlimeEmotion.Dead);
            }
            return go;
        }

        private static bool _seeThroughLogged;

        /// <summary>The Porter body shows what it carries. HDRP transparent surface, alpha from the texture. If HDRP refuses, the body stays solid.</summary>
        internal static void MakeSeeThrough(Material mat)
        {
            try
            {
                UnityEngine.Rendering.HighDefinition.HDMaterial.SetSurfaceType(mat, true);
                UnityEngine.Rendering.HighDefinition.HDMaterial.ValidateMaterial(mat);
            }
            catch (System.Exception e)
            {
                if (_seeThroughLogged) return;
                _seeThroughLogged = true;
                ModLog.WarnEvery("See-through slime body stays solid: " + e.Message);
            }
        }

        private static Material? _boneMaterial;

        /// <summary>A bone or two floating inside the see-through Scavenger body. The body mesh has radius 1 in its own space.</summary>
        private static void AddBones(Transform body)
        {
            if (_boneMaterial == null)
            {
                var shader = Shader.Find("HDRP/Lit");
                _boneMaterial = shader != null ? new Material(shader) : new Material(Shader.Find("Standard"));
                var c = new Color(0.93f, 0.9f, 0.8f, 1f);
                foreach (var n in new[] { "_BaseColor", "_Color" })
                    if (_boneMaterial.HasProperty(n)) _boneMaterial.SetColor(n, c);
                if (_boneMaterial.HasProperty("_Smoothness")) _boneMaterial.SetFloat("_Smoothness", 0.3f);
                if (_boneMaterial.HasProperty("_Metallic")) _boneMaterial.SetFloat("_Metallic", 0f);
                _boneMaterial.name = "GoodForBusiness_Bone";
            }
            foreach (var spec in BoneMesh.Bones)
            {
                var bone = new GameObject("Bone");
                bone.transform.SetParent(body, false);
                bone.transform.localPosition = new Vector3(spec.X, spec.Y, spec.Z);
                bone.transform.localRotation = Quaternion.Euler(0f, 0f, spec.TiltDegrees);
                var shaft = GameObject.CreatePrimitive(PrimitiveType.Capsule);
                var col = shaft.GetComponent<Collider>();
                if (col != null) UnityEngine.Object.Destroy(col);
                shaft.transform.SetParent(bone.transform, false);
                shaft.transform.localScale = new Vector3(spec.Radius * 2f, spec.Length * 0.5f, spec.Radius * 2f);
                shaft.GetComponent<Renderer>().sharedMaterial = _boneMaterial;
                for (int e = -1; e <= 1; e += 2)
                {
                    var knob = GameObject.CreatePrimitive(PrimitiveType.Sphere);
                    var kc = knob.GetComponent<Collider>();
                    if (kc != null) UnityEngine.Object.Destroy(kc);
                    knob.transform.SetParent(bone.transform, false);
                    knob.transform.localPosition = new Vector3(0f, e * spec.Length * 0.5f, 0f);
                    knob.transform.localScale = Vector3.one * (spec.Radius * BoneMesh.KnobScale);
                    knob.GetComponent<Renderer>().sharedMaterial = _boneMaterial;
                }
            }
        }

        private static Material? _leafMaterial, _berryMaterial;

        private static Material FlatMaterial(string name, Color c)
        {
            var shader = Shader.Find("HDRP/Lit");
            var m = shader != null ? new Material(shader) : new Material(Shader.Find("Standard"));
            foreach (var n in new[] { "_BaseColor", "_Color" })
                if (m.HasProperty(n)) m.SetColor(n, c);
            if (m.HasProperty("_Smoothness")) m.SetFloat("_Smoothness", 0.35f);
            if (m.HasProperty("_Metallic")) m.SetFloat("_Metallic", 0f);
            m.name = name;
            return m;
        }

        /// <summary>A few leaves and berries floating inside the see-through Forager body. The body mesh has radius 1 in its own space.</summary>
        private static void AddLeaves(Transform body)
        {
            if (_leafMaterial == null) _leafMaterial = FlatMaterial("GoodForBusiness_Leaf", new Color(0.14f, 0.38f, 0.1f, 1f));
            if (_berryMaterial == null) _berryMaterial = FlatMaterial("GoodForBusiness_Berry", new Color(0.62f, 0.1f, 0.35f, 1f));
            foreach (var spec in ForagerMesh.Leaves)
            {
                var leaf = GameObject.CreatePrimitive(PrimitiveType.Sphere);
                var col = leaf.GetComponent<Collider>();
                if (col != null) UnityEngine.Object.Destroy(col);
                leaf.name = "Leaf";
                leaf.transform.SetParent(body, false);
                leaf.transform.localPosition = new Vector3(spec.X, spec.Y, spec.Z);
                leaf.transform.localRotation = Quaternion.Euler(0f, spec.TurnDegrees, spec.TiltDegrees);
                leaf.transform.localScale = new Vector3(spec.Length, 0.02f, spec.Width); // a flat oval
                leaf.GetComponent<Renderer>().sharedMaterial = _leafMaterial;
            }
            foreach (var spec in ForagerMesh.Berries)
            {
                var berry = GameObject.CreatePrimitive(PrimitiveType.Sphere);
                var col = berry.GetComponent<Collider>();
                if (col != null) UnityEngine.Object.Destroy(col);
                berry.name = "Berry";
                berry.transform.SetParent(body, false);
                berry.transform.localPosition = new Vector3(spec.X, spec.Y, spec.Z);
                berry.transform.localScale = Vector3.one * (spec.Radius * 2f);
                berry.GetComponent<Renderer>().sharedMaterial = _berryMaterial;
            }
        }

        private static Material? _handleMaterial;

        /// <summary>A strap handle on top: an arch of three flattened capsules with no colliders, dark brown like the strap.</summary>
        private static void AddHandle(Transform body)
        {
            if (_handleMaterial == null)
            {
                var shader = Shader.Find("HDRP/Lit");
                var probe = GameObject.CreatePrimitive(PrimitiveType.Capsule);
                _handleMaterial = shader != null ? new Material(shader) : new Material(probe.GetComponent<Renderer>().sharedMaterial);
                UnityEngine.Object.Destroy(probe);
                var c = new Color(0.36f, 0.22f, 0.1f, 1f);
                foreach (var n in new[] { "_BaseColor", "_Color" })
                    if (_handleMaterial.HasProperty(n)) _handleMaterial.SetColor(n, c);
                if (_handleMaterial.HasProperty("_Smoothness")) _handleMaterial.SetFloat("_Smoothness", 0.25f);
                if (_handleMaterial.HasProperty("_Metallic")) _handleMaterial.SetFloat("_Metallic", 0f);
                _handleMaterial.name = "GoodForBusiness_PorterHandle";
            }
            var root = new GameObject("PorterHandle");
            root.transform.SetParent(body, false);
            // Body space is a unit sphere; the top is at y = 0.5.
            AddBar(root.transform, new Vector3(-0.22f, 0.5f, 0f), new Vector3(0f, 0f, 20f), new Vector3(0.07f, 0.12f, 0.07f));
            AddBar(root.transform, new Vector3(0.22f, 0.5f, 0f), new Vector3(0f, 0f, -20f), new Vector3(0.07f, 0.12f, 0.07f));
            AddBar(root.transform, new Vector3(0f, 0.62f, 0f), new Vector3(0f, 0f, 90f), new Vector3(0.07f, 0.2f, 0.07f));
        }

        private static void AddBar(Transform root, Vector3 pos, Vector3 euler, Vector3 scale)
        {
            var bar = GameObject.CreatePrimitive(PrimitiveType.Capsule);
            bar.name = "PorterHandleBar";
            var col = bar.GetComponent<Collider>();
            if (col != null) UnityEngine.Object.Destroy(col);
            bar.transform.SetParent(root, false);
            bar.transform.localPosition = pos;
            bar.transform.localEulerAngles = euler;
            bar.transform.localScale = scale * 2f;
            bar.GetComponent<Renderer>().sharedMaterial = _handleMaterial;
        }

        private static Material? _hatMaterial;

        /// <summary>A chef hat on the Cooking Slime: a white band and a flattened puff. Children of the body, so they follow squash and size.</summary>
        private static void AddChefHat(Transform body, Material? donor)
        {
            if (_hatMaterial == null)
            {
                var shader = Shader.Find("HDRP/Lit");
                _hatMaterial = shader != null ? new Material(shader) : (donor != null ? new Material(donor) : new Material(Shader.Find("Standard")));
                foreach (var n in new[] { "_BaseColor", "_Color" })
                    if (_hatMaterial.HasProperty(n)) _hatMaterial.SetColor(n, new Color(0.97f, 0.97f, 0.95f));
                foreach (var n in new[] { "_BaseColorMap", "_MainTex" })
                    if (_hatMaterial.HasProperty(n)) _hatMaterial.SetTexture(n, null);
                if (_hatMaterial.HasProperty("_Smoothness")) _hatMaterial.SetFloat("_Smoothness", 0.2f);
                _hatMaterial.name = "GoodForBusiness_ChefHat";
            }
            // Body space: the mesh is a radius 1 sphere, so the top of the head is at y = 1.
            MakeHatPart(body, PrimitiveType.Cylinder, "HatBand", new Vector3(0f, 1.0f, 0f), new Vector3(0.9f, 0.15f, 0.9f));
            MakeHatPart(body, PrimitiveType.Sphere, "HatPuff", new Vector3(0f, 1.42f, 0f), new Vector3(1.3f, 0.8f, 1.3f));
        }

        private static void MakeHatPart(Transform parent, PrimitiveType type, string name, Vector3 pos, Vector3 scale)
        {
            var part = GameObject.CreatePrimitive(type);
            part.name = name;
            var col = part.GetComponent<Collider>();
            if (col != null) Object.DestroyImmediate(col);
            part.transform.SetParent(parent, false);
            part.transform.localPosition = pos;
            part.transform.localScale = scale;
            part.GetComponent<Renderer>().sharedMaterial = _hatMaterial;
        }

        /// <summary>Swap the face. Only the material changes, so bobbing, facing and scale are untouched.</summary>
        public static void SetEmotion(Renderer r, SlimeType kind, SlimeEmotion emotion, Material? donor)
            => SetFace(r, kind, emotion, false, donor);

        /// <summary>Swap the face, with the mouth open or closed. An open mouth shows the Happy eyes.</summary>
        public static void SetFace(Renderer r, SlimeType kind, SlimeEmotion emotion, bool open, Material? donor)
        {
            r.sharedMaterial = GetMaterial(kind, emotion, donor, open);
            var view = r.GetComponent<SlimeDecorView>();
            if (view != null) view.SetDead(emotion == SlimeEmotion.Dead);
        }

        /// <summary>Build the open-mouth material once, because a face texture is slow to make.</summary>
        public static void Prewarm(SlimeType kind, Material? donor) => GetMaterial(kind, SlimeEmotion.Happy, donor, true);

        private static Vector3 _mouthLocal = new Vector3(0f, 0.15f, 0.98f);

        /// <summary>Body-local (mesh space, radius 1) point on the front surface at mouth height.</summary>
        public static Vector3 MouthLocal { get { GetMesh(); return _mouthLocal; } }

        private static Mesh GetMesh()
        {
            if (_mesh != null) return _mesh;
            var data = SlimeMesh.Build(floorY: FloorY);
            int n = data.VertexCount;
            var verts = new Vector3[n];
            var normals = new Vector3[n];
            var uvs = new Vector2[n];
            float best = float.MinValue;
            for (int i = 0; i < n; i++)
            {
                verts[i] = new Vector3(data.Positions[i * 3], data.Positions[i * 3 + 1], data.Positions[i * 3 + 2]);
                normals[i] = new Vector3(data.Normals[i * 3], data.Normals[i * 3 + 1], data.Normals[i * 3 + 2]);
                uvs[i] = new Vector2(data.Uvs[i * 2], data.Uvs[i * 2 + 1]);
                if (verts[i].z > best && Mathf.Abs(verts[i].y) < 0.5f)
                {
                    best = verts[i].z;
                    _faceU = uvs[i].x;
                }
            }
            {
                // The face rows centre on texture v 0.55, and the mesh height is y = -cos(pi v).
                float y = -Mathf.Cos(Mathf.PI * 0.55f), ring = Mathf.Sin(Mathf.PI * 0.55f), phi = 2f * Mathf.PI * _faceU;
                _mouthLocal = new Vector3(ring * Mathf.Sin(phi), y, ring * Mathf.Cos(phi));
            }
            var mesh = new Mesh { name = "GoodForBusiness_SlimeMesh" };
            mesh.vertices = verts;
            mesh.uv = uvs;
            mesh.triangles = data.Triangles;
            mesh.normals = normals; // welded by position, so no seam line
            mesh.RecalculateTangents(); // the face normal map needs tangents
            mesh.RecalculateBounds();
            _mesh = mesh;
            return mesh;
        }

        private static Material GetMaterial(SlimeType kind, SlimeEmotion emotion, Material? donor, bool open = false)
        {
            if (open && emotion != SlimeEmotion.Hurt && emotion != SlimeEmotion.Scared && emotion != SlimeEmotion.Dead && emotion != SlimeEmotion.Watching) emotion = SlimeEmotion.Happy;
            else open = false;
            bool classic = Classic;
            var style = GoodForBusinessPlugin.ModConfig.EyeStyle.Value;
            bool recess = style == EyeStyle.Recess;
            float brightness = recess ? SlimeFace.ClampBrightness(GoodForBusinessPlugin.ModConfig.EyeBrightness.Value) : 0f;
            float depth = recess ? SlimeFace.ClampDepth(GoodForBusinessPlugin.ModConfig.EyeDepth.Value) : 0f;
            var key = (kind, emotion, open, style, classic, brightness, depth);
            if (Materials.TryGetValue(key, out var cached) && cached != null) return cached;
            GetMesh(); // sets the face U
            var shader = Shader.Find("HDRP/Lit");
            Material mat = shader != null ? new Material(shader) : (donor != null ? new Material(donor) : new Material(Shader.Find("Standard")));
            var coverage = MakeCoverage(emotion, open, recess);
            Texture2D tex;
            Color32[]? faceGlow = null;
            if (recess)
            {
                if (kind == SlimeType.Lantern) faceGlow = new Color32[TexW * TexH];
                tex = MakeRecessTexture(kind, emotion, open, coverage, classic, brightness, depth, faceGlow, out var relief);
                if (depth > 0f) SetNormalMap(mat, MakeNormalTexture(kind, emotion, relief, depth));
            }
            else tex = MakeTexture(kind, emotion, coverage, classic);
            foreach (var n in new[] { "_BaseColorMap", "_MainTex" })
                if (mat.HasProperty(n)) mat.SetTexture(n, tex);
            foreach (var n in new[] { "_BaseColor", "_Color" })
                if (mat.HasProperty(n)) mat.SetColor(n, Color.white);
            // Soft, slightly glossy jelly. No mirror-like band under the ship lights.
            // The mask map keeps the face matte: smoothness 0 on eyes and mouth, so they read as holes.
            if (mat.HasProperty("_MaskMap"))
            {
                mat.SetTexture("_MaskMap", MakeMaskTexture(kind, emotion, coverage));
                mat.EnableKeyword("_MASKMAP");
                if (mat.HasProperty("_SmoothnessRemapMin")) mat.SetFloat("_SmoothnessRemapMin", 0f);
                if (mat.HasProperty("_SmoothnessRemapMax")) mat.SetFloat("_SmoothnessRemapMax", 0.35f);
            }
            if (mat.HasProperty("_Smoothness")) mat.SetFloat("_Smoothness", 0.35f);
            if (mat.HasProperty("_Glossiness")) mat.SetFloat("_Glossiness", 0.35f);
            if (mat.HasProperty("_Metallic")) mat.SetFloat("_Metallic", 0f);
            if (kind == SlimeType.Lantern)
            {
                if (mat.HasProperty("_EmissiveColorMap"))
                    mat.SetTexture("_EmissiveColorMap", MakeGlowEmissiveTexture(kind, emotion, coverage, classic, faceGlow));
                if (mat.HasProperty("_UseEmissiveIntensity")) mat.SetFloat("_UseEmissiveIntensity", 0f);
                if (mat.HasProperty("_EmissiveColor")) mat.SetColor("_EmissiveColor", LanternFull());
                mat.EnableKeyword("_EMISSIVE_COLOR_MAP");
                mat.globalIlluminationFlags = MaterialGlobalIlluminationFlags.RealtimeEmissive;
            }
            if (SlimeShape.IsSeeThrough(kind, classic)) MakeSeeThrough(mat);
            mat.name = "GoodForBusiness_Slime_" + kind + "_" + emotion + (open ? "_open" : "") + (classic ? "_classic" : "");
            Materials[key] = mat;
            return mat;
        }

        // The face covers 0.3 of the texture width, centred on the forward vertex.
        private const float FaceWidth = SlimeShape.FaceWidth, FaceV0 = SlimeShape.FaceV0, FaceV1 = SlimeShape.FaceV1;

        /// <summary>Face coverage 0..1 for a texel, anti-aliased.</summary>
        private static float Coverage(int x, int y, SlimeEmotion emotion, bool open, bool highlight = true)
        {
            float u = (x + 0.5f) / TexW, v = (y + 0.5f) / TexH;
            float du = u - _faceU;
            if (du > 0.5f) du -= 1f;
            if (du < -0.5f) du += 1f;
            float fu = du / FaceWidth + 0.5f;
            float fv = (v - FaceV0) / (FaceV1 - FaceV0);
            return SlimeShape.FaceCoverage(fu, fv, 0.5f / TexW / FaceWidth, 0.5f / TexH / (FaceV1 - FaceV0), emotion, open, highlight);
        }

        private static float[] MakeCoverage(SlimeEmotion emotion, bool open, bool recess = false)
        {
            var cov = new float[TexW * TexH];
            for (int y = 0; y < TexH; y++)
                for (int x = 0; x < TexW; x++)
                    cov[y * TexW + x] = Coverage(x, y, emotion, open, !recess);
            return cov;
        }

        private static Texture2D MakeTexture(SlimeType kind, SlimeEmotion emotion, float[] coverage, bool classic)
        {
            var tex = new Texture2D(TexW, TexH, TextureFormat.RGBA32, true)
            {
                wrapModeU = TextureWrapMode.Repeat,
                wrapModeV = TextureWrapMode.Clamp,
                filterMode = FilterMode.Trilinear,
                name = "GoodForBusiness_SlimeTex_" + kind + "_" + emotion
            };
            var px = new Color32[TexW * TexH];
            for (int y = 0; y < TexH; y++)
            {
                float v = (y + 0.5f) / TexH;
                for (int x = 0; x < TexW; x++)
                {
                    float u = (x + 0.5f) / TexW;
                    var c = SlimeShape.BodyColor(kind, v, u, emotion, classic);
                    float a = coverage[y * TexW + x];
                    px[y * TexW + x] = new Color32(
                        (byte)(c.R * 255 + (15 - c.R * 255) * a),
                        (byte)(c.G * 255 + (10 - c.G * 255) * a),
                        (byte)(c.B * 255 + (10 - c.B * 255) * a), (byte)(SlimeShape.Opacity(kind, u, v, a, classic) * 255));
                }
            }
            tex.SetPixels32(px);
            tex.Apply(true);
            return tex;
        }

        /// <summary>Albedo with the face as a recess: a deep shade of the body colour, shadowed at the top, with a light lower lip and a dark upper rim.</summary>
        private static Texture2D MakeRecessTexture(SlimeType kind, SlimeEmotion emotion, bool open, float[] coverage, bool classic,
            float brightness, float depth, Color32[]? faceGlow, out SlimeFace.Relief relief)
        {
            var tex = new Texture2D(TexW, TexH, TextureFormat.RGBA32, true)
            {
                wrapModeU = TextureWrapMode.Repeat,
                wrapModeV = TextureWrapMode.Clamp,
                filterMode = FilterMode.Trilinear,
                name = "GoodForBusiness_SlimeTex_" + kind + "_" + emotion
            };
            var deep = new bool[TexW * TexH];
            if (open)
                for (int y = 0; y < TexH; y++)
                    for (int x = 0; x < TexW; x++)
                        if (coverage[y * TexW + x] > 0f) deep[y * TexW + x] = SlimeFace.IsDeepTexel(FaceU(x), FaceV(y), true);
            relief = SlimeFace.Relief.Build(coverage, TexW, TexH, deep);
            var eye = SlimeFace.EyeBase(kind, emotion, false, classic, brightness);
            var mouth = SlimeFace.EyeBase(kind, emotion, true, classic, brightness);
            var px = new Color32[TexW * TexH];
            for (int y = 0; y < TexH; y++)
            {
                float v = (y + 0.5f) / TexH;
                for (int x = 0; x < TexW; x++)
                {
                    int i = y * TexW + x;
                    float u = (x + 0.5f) / TexW;
                    var body = SlimeShape.BodyColor(kind, v, u, emotion, classic);
                    float a = coverage[i];
                    var feature = deep[i] ? mouth : eye;
                    var rgb = SlimeFace.ToBytes(SlimeFace.RecessTexel(body, feature, a, relief.Shadow[i], relief.Rim[i], relief.Lip[i], depth));
                    if (faceGlow != null && a > 0f)
                    {
                        var glow = LanternDim.FaceEmissive(feature, SlimeFace.Value(body), a);
                        // The emissive texture stores sRGB. Encode the linear glow before Unity samples it.
                        faceGlow[i] = new Color(glow.R, glow.G, glow.B).gamma;
                    }
                    px[i] = new Color32(rgb.R, rgb.G, rgb.B, (byte)(SlimeShape.Opacity(kind, u, v, a, classic) * 255));
                }
            }
            tex.SetPixels32(px);
            tex.Apply(true);
            return tex;
        }

        private static float FaceU(int x)
        {
            float du = (x + 0.5f) / TexW - _faceU;
            if (du > 0.5f) du -= 1f;
            if (du < -0.5f) du += 1f;
            return du / FaceWidth + 0.5f;
        }

        private static float FaceV(int y) => ((y + 0.5f) / TexH - FaceV0) / (FaceV1 - FaceV0);

        /// <summary>Tangent-space normal map (linear) that slopes inward round each eye and the mouth.</summary>
        private static Texture2D MakeNormalTexture(SlimeType kind, SlimeEmotion emotion, SlimeFace.Relief relief, float depth)
        {
            var tex = new Texture2D(TexW, TexH, TextureFormat.RGBA32, true, true)
            {
                wrapModeU = TextureWrapMode.Repeat,
                wrapModeV = TextureWrapMode.Clamp,
                filterMode = FilterMode.Trilinear,
                name = "GoodForBusiness_SlimeNormal_" + kind + "_" + emotion
            };
            var px = new Color32[TexW * TexH];
            for (int y = 0; y < TexH; y++)
                for (int x = 0; x < TexW; x++)
                {
                    var e = SlimeFace.EncodeNormal(SlimeFace.NormalAt(relief.HeightMap, x, y, TexW, TexH, SlimeFace.NormalStrength * depth));
                    px[y * TexW + x] = new Color32(e.R, e.G, e.B, e.A);
                }
            tex.SetPixels32(px);
            tex.Apply(true);
            return tex;
        }

        /// <summary>Sets the normal map on an HDRP Lit material. If the material refuses it, the painted look stays and one warning is logged.</summary>
        private static void SetNormalMap(Material mat, Texture2D normal)
        {
            try
            {
                if (!mat.HasProperty("_NormalMap")) throw new System.InvalidOperationException("the material has no _NormalMap");
                mat.SetTexture("_NormalMap", normal);
                if (mat.HasProperty("_NormalScale")) mat.SetFloat("_NormalScale", 1f);
                if (mat.HasProperty("_NormalMapSpace")) mat.SetFloat("_NormalMapSpace", 0f);
                mat.EnableKeyword("_NORMALMAP");
                mat.EnableKeyword("_NORMALMAP_TANGENT_SPACE");
            }
            catch (System.Exception e)
            {
                ModLog.WarnOnce("slime-normal-map", "Slime eye normal map skipped, the painted recess stays: " + e.Message);
            }
        }

        private static Color LanternFull()
        {
            var e = LanternDim.BodyEmissive(GoodForBusinessPlugin.ModConfig.LanternGlowStrength.Value);
            return new Color(e.R, e.G, e.B);
        }

        /// <summary>Glow emissive map (Lantern): keep a dark margin between body glow and the optional recess glow.</summary>
        private static Texture2D MakeGlowEmissiveTexture(SlimeType kind, SlimeEmotion emotion, float[] coverage, bool classic, Color32[]? faceGlow)
        {
            var mask = LanternDim.EmissiveFaceMask(coverage, TexW, TexH, 6);
            var tex = new Texture2D(TexW, TexH, TextureFormat.RGBA32, true)
            {
                wrapModeU = TextureWrapMode.Repeat,
                wrapModeV = TextureWrapMode.Clamp,
                filterMode = FilterMode.Trilinear,
                name = "GoodForBusiness_SlimeEmissive_" + kind + "_" + emotion
            };
            var px = faceGlow ?? new Color32[TexW * TexH];
            for (int y = 0; y < TexH; y++)
            {
                float v = (y + 0.5f) / TexH;
                for (int x = 0; x < TexW; x++)
                {
                    int i = y * TexW + x;
                    if (faceGlow != null && coverage[i] > 0f) continue;
                    var c = SlimeShape.BodyColor(kind, v, (x + 0.5f) / TexW, emotion, classic);
                    float m = mask[i];
                    px[i] = new Color32((byte)(c.R * 255 * m), (byte)(c.G * 255 * m), (byte)(c.B * 255 * m), 255);
                }
            }
            tex.SetPixels32(px);
            tex.Apply(true);
            return tex;
        }

        /// <summary>HDRP mask map (linear): R metallic 0, G occlusion 1, B detail 0, A smoothness. Face texels get smoothness 0.</summary>
        private static Texture2D MakeMaskTexture(SlimeType kind, SlimeEmotion emotion, float[] coverage)
        {
            var tex = new Texture2D(TexW, TexH, TextureFormat.RGBA32, true, true)
            {
                wrapModeU = TextureWrapMode.Repeat,
                wrapModeV = TextureWrapMode.Clamp,
                filterMode = FilterMode.Trilinear,
                name = "GoodForBusiness_SlimeMask_" + kind + "_" + emotion
            };
            var px = new Color32[TexW * TexH];
            for (int y = 0; y < TexH; y++)
                for (int x = 0; x < TexW; x++)
                    px[y * TexW + x] = new Color32(0, 255, 0, (byte)(255 * (1f - coverage[y * TexW + x])));
            tex.SetPixels32(px);
            tex.Apply(true);
            return tex;
        }
    }
}
