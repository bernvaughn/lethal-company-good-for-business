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
            if (TryGetMaterial(kind, emotion, false, donor, out var mat)) rend.sharedMaterial = mat;
            else { rend.sharedMaterial = mat; Waiting[rend] = new WaitingFace(kind, emotion, false); }
            go.transform.localScale = Vector3.one * Diameter;
            // The mesh is built about its centre. Lift it so the flat bottom sits on the parent's origin.
            go.transform.localPosition = new Vector3(0f, -FloorY * Diameter, 0f);
            bool classic = Classic;
            DecorBuilder.Build(go.transform, kind, emotion == SlimeEmotion.Dead, classic);
            if (classic)
            {
                if (kind == SlimeType.Scavenger) AddBones(go.transform);
                if (kind == SlimeType.Forager) AddLeaves(go.transform);
                if (kind == SlimeType.Cooking) AddChefHat(go.transform, donor);
            }
            return go;
        }

        private static bool _seeThroughLogged;

        /// <summary>Classic bodies show their contents. HDRP transparent surface, alpha from the texture. If HDRP refuses, the body stays solid.</summary>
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
            // The old face stays until the new one is ready. A later call for the same renderer replaces the wait.
            if (TryGetMaterial(kind, emotion, open, donor, out var mat))
            {
                Waiting.Remove(r);
                r.sharedMaterial = mat;
                var view = r.GetComponent<SlimeDecorView>();
                if (view != null) view.SetDead(emotion == SlimeEmotion.Dead);
            }
            else Waiting[r] = new WaitingFace(kind, emotion, open);
        }

        /// <summary>Queue the open-mouth and the Asleep material, because a face texture is slow to make. It only queues. A nap never builds a face: it shows the Asleep face only when it is ready.</summary>
        public static void Prewarm(SlimeType kind, Material? donor)
        {
            Queue(MakeKey(kind, SlimeEmotion.Happy, true), donor);
            PrewarmAsleep(kind, donor);
        }

        public static void PrewarmAsleep(SlimeType kind, Material? donor)
        {
            Queue(MakeKey(kind, SlimeEmotion.Asleep, false), donor);
            Queue(MakeKey(kind, SlimeEmotion.Yawn, false), donor);
        }

        /// <summary>True when the face for this emotion is already built, so a swap costs nothing.</summary>
        public static bool FaceReady(SlimeType kind, SlimeEmotion emotion, bool open = false)
            => Materials.TryGetValue(MakeKey(kind, emotion, open), out var m) && m != null;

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

        private readonly struct FaceKey : System.IEquatable<FaceKey>
        {
            public readonly (SlimeType, SlimeEmotion, bool, EyeStyle, bool, float, float) Id;
            public FaceKey((SlimeType, SlimeEmotion, bool, EyeStyle, bool, float, float) id) { Id = id; }
            public bool Equals(FaceKey o) => Id.Equals(o.Id);
            public override bool Equals(object? o) => o is FaceKey k && Equals(k);
            public override int GetHashCode() => Id.GetHashCode();
        }

        /// <summary>One face on its way: pixels on a worker, then one texture per frame on the main thread.</summary>
        private sealed class PendingFace
        {
            public (SlimeType, SlimeEmotion, bool, EyeStyle, bool, float, float) Key;
            public System.Threading.Tasks.Task<FaceTextureData> Task = null!;
            public SlimeType Kind;
            public SlimeEmotion Emotion;
            public bool Open, Classic, Recess;
            public float Depth;
            public Material? Mat, Donor;
            public int Stage;
        }

        private readonly struct WaitingFace
        {
            public readonly SlimeType Kind;
            public readonly SlimeEmotion Emotion;
            public readonly bool Open;
            public WaitingFace(SlimeType kind, SlimeEmotion emotion, bool open) { Kind = kind; Emotion = emotion; Open = open; }
        }

        private static readonly List<PendingFace> Building = new List<PendingFace>();
        private static readonly Dictionary<(SlimeType, SlimeEmotion, bool, EyeStyle, bool, float, float), PendingFace> Queued = new Dictionary<(SlimeType, SlimeEmotion, bool, EyeStyle, bool, float, float), PendingFace>();
        private static readonly Dictionary<Renderer, WaitingFace> Waiting = new Dictionary<Renderer, WaitingFace>();
        private static readonly Dictionary<(SlimeType, bool), Material> Placeholders = new Dictionary<(SlimeType, bool), Material>();
        private static GameObject? _driver;

        /// <summary>The open mouth only shows with the Happy eyes. This is the key the cache uses.</summary>
        private static (SlimeType, SlimeEmotion, bool, EyeStyle, bool, float, float) MakeKey(SlimeType kind, SlimeEmotion emotion, bool open)
        {
            if (open && emotion != SlimeEmotion.Hurt && emotion != SlimeEmotion.Scared && emotion != SlimeEmotion.Dead && emotion != SlimeEmotion.Watching && emotion != SlimeEmotion.Asleep && emotion != SlimeEmotion.Yawn) emotion = SlimeEmotion.Happy;
            else open = false;
            var style = GoodForBusinessPlugin.ModConfig.EyeStyle.Value;
            bool recess = style == EyeStyle.Recess;
            float brightness = recess ? SlimeFace.ClampBrightness(GoodForBusinessPlugin.ModConfig.EyeBrightness.Value) : 0f;
            float depth = recess ? SlimeFace.ClampDepth(GoodForBusinessPlugin.ModConfig.EyeDepth.Value) : 0f;
            return (kind, emotion, open, style, Classic, brightness, depth);
        }

        /// <summary>
        /// The finished face material, or false when it is not ready. A miss queues the build once: the pixels are made on a worker thread
        /// and the textures follow one per frame. Nothing here waits.
        /// </summary>
        private static bool TryGetMaterial(SlimeType kind, SlimeEmotion emotion, bool open, Material? donor, out Material mat)
        {
            var key = MakeKey(kind, emotion, open);
            if (Materials.TryGetValue(key, out var cached) && cached != null) { mat = cached; return true; }
            Queue(key, donor);
            mat = Placeholder(kind, key.Item5);
            return false;
        }

        private static void Queue((SlimeType, SlimeEmotion, bool, EyeStyle, bool, float, float) key, Material? donor)
        {
            if (Queued.ContainsKey(key)) return;
            GetMesh(); // sets the face U
            bool recess = key.Item4 == EyeStyle.Recess;
            var input = new FaceTextureInput(key.Item1, key.Item2, key.Item3, key.Item5, recess, key.Item6, key.Item7, _faceU);
            var p = new PendingFace
            {
                Key = key, Donor = donor, Kind = key.Item1, Emotion = key.Item2, Open = key.Item3, Classic = key.Item5, Recess = recess, Depth = key.Item7,
                Task = System.Threading.Tasks.Task.Run(() => FaceTextureBuild.Build(input))
            };
            Queued[key] = p;
            Building.Add(p);
            EnsureDriver();
        }

        /// <summary>A cheap flat body in the kind's main colour. It shows until the face is ready.</summary>
        private static Material Placeholder(SlimeType kind, bool classic)
        {
            if (Placeholders.TryGetValue((kind, classic), out var m) && m != null) return m;
            var c = SlimeFace.MainBodyColor(kind, classic);
            m = FlatMaterial("GoodForBusiness_SlimeFlat_" + kind, new Color(c.R, c.G, c.B, 1f));
            Placeholders[(kind, classic)] = m;
            return m;
        }

        private static void EnsureDriver()
        {
            if (_driver != null) return;
            _driver = new GameObject("GoodForBusiness_FaceUpload") { hideFlags = HideFlags.HideAndDontSave };
            Object.DontDestroyOnLoad(_driver);
            _driver.AddComponent<FaceUploadDriver>();
        }

        /// <summary>Once per frame. Swaps in the faces that are ready, then makes one more texture of the first finished build, within its share of the frame budget.</summary>
        internal static void Tick()
        {
            if (Waiting.Count > 0)
            {
                List<Renderer>? done = null;
                foreach (var kv in Waiting)
                {
                    var r = kv.Key;
                    if (r == null) { (done ??= new List<Renderer>()).Add(r!); continue; }
                    var w = kv.Value;
                    if (!Materials.TryGetValue(MakeKey(w.Kind, w.Emotion, w.Open), out var mat) || mat == null) continue;
                    r.sharedMaterial = mat;
                    var view = r.GetComponent<SlimeDecorView>();
                    if (view != null) view.SetDead(w.Emotion == SlimeEmotion.Dead);
                    (done ??= new List<Renderer>()).Add(r);
                }
                if (done != null) foreach (var r in done) Waiting.Remove(r);
            }
            if (Building.Count == 0) return;
            double grant = SliceTime.Grant(SliceTime.FaceUpload);
            if (grant <= 0.0) return;
            for (int i = 0; i < Building.Count; i++)
            {
                var p = Building[i];
                if (!p.Task.IsCompleted) continue;
                double t0 = SliceTime.NowMs();
                using (FrameWatch.Time("face upload"))
                {
                    if (p.Task.IsFaulted || p.Task.IsCanceled)
                    {
                        ModLog.WarnOnce("slime-face-build", "A slime face could not be built, the flat body stays: " + p.Task.Exception?.GetBaseException().Message);
                        Materials[p.Key] = Placeholder(p.Kind, p.Classic);
                        Building.RemoveAt(i);
                    }
                    else if (Upload(p, p.Task.Result))
                    {
                        Materials[p.Key] = p.Mat!;
                        Building.RemoveAt(i);
                    }
                }
                SliceTime.Spend(SliceTime.FaceUpload, SliceTime.NowMs() - t0);
                return; // one texture per frame
            }
        }

        private static Texture2D MakeTex(byte[] rgba, bool linear, string name)
        {
            var tex = new Texture2D(FaceTextureBuild.W, FaceTextureBuild.H, TextureFormat.RGBA32, true, linear)
            {
                wrapModeU = TextureWrapMode.Repeat,
                wrapModeV = TextureWrapMode.Clamp,
                filterMode = FilterMode.Trilinear,
                name = name
            };
            // The texture has a mip chain. LoadRawTextureData wants bytes for every level, so it would read past our base-level bytes.
            // SetPixelData(rgba, 0) sets level 0 only, and Apply(true) builds the other levels, as SetPixels32 did before.
            tex.SetPixelData(rgba, 0);
            tex.Apply(true);
            return tex;
        }

        /// <summary>Makes the next texture of a face. True when the material is finished.</summary>
        private static bool Upload(PendingFace p, FaceTextureData data)
        {
            string tail = p.Kind + "_" + p.Emotion;
            while (true)
            {
                switch (p.Stage++)
                {
                    case 0:
                    {
                        var shader = Shader.Find("HDRP/Lit");
                        var mat = shader != null ? new Material(shader) : (p.Donor != null ? new Material(p.Donor) : new Material(Shader.Find("Standard")));
                        p.Mat = mat;
                        var tex = MakeTex(data.Albedo, false, "GoodForBusiness_SlimeTex_" + tail);
                        foreach (var n in new[] { "_BaseColorMap", "_MainTex" })
                            if (mat.HasProperty(n)) mat.SetTexture(n, tex);
                        foreach (var n in new[] { "_BaseColor", "_Color" })
                            if (mat.HasProperty(n)) mat.SetColor(n, Color.white);
                        if (mat.HasProperty("_Smoothness")) mat.SetFloat("_Smoothness", 0.35f);
                        if (mat.HasProperty("_Glossiness")) mat.SetFloat("_Glossiness", 0.35f);
                        if (mat.HasProperty("_Metallic")) mat.SetFloat("_Metallic", 0f);
                        return false;
                    }
                    case 1:
                        if (data.Normal == null) continue;
                        SetNormalMap(p.Mat!, MakeTex(data.Normal, true, "GoodForBusiness_SlimeNormal_" + tail));
                        return false;
                    case 2:
                        if (p.Mat!.HasProperty("_MaskMap"))
                        {
                            // The mask map keeps the face matte: smoothness 0 on eyes and mouth, so they read as holes.
                            p.Mat.SetTexture("_MaskMap", MakeTex(data.Mask, true, "GoodForBusiness_SlimeMask_" + tail));
                            p.Mat.EnableKeyword("_MASKMAP");
                            if (p.Mat.HasProperty("_SmoothnessRemapMin")) p.Mat.SetFloat("_SmoothnessRemapMin", 0f);
                            if (p.Mat.HasProperty("_SmoothnessRemapMax")) p.Mat.SetFloat("_SmoothnessRemapMax", 0.35f);
                            return false;
                        }
                        continue;
                    case 3:
                        if (data.Emissive != null)
                        {
                            var mat = p.Mat!;
                            if (mat.HasProperty("_EmissiveColorMap"))
                                mat.SetTexture("_EmissiveColorMap", MakeTex(data.Emissive, false, "GoodForBusiness_SlimeEmissive_" + tail));
                            if (mat.HasProperty("_UseEmissiveIntensity")) mat.SetFloat("_UseEmissiveIntensity", 0f);
                            if (mat.HasProperty("_EmissiveColor")) mat.SetColor("_EmissiveColor", LanternFull());
                            mat.EnableKeyword("_EMISSIVE_COLOR_MAP");
                            mat.globalIlluminationFlags = MaterialGlobalIlluminationFlags.RealtimeEmissive;
                            return false;
                        }
                        continue;
                    default:
                    {
                        var mat = p.Mat!;
                        if (SlimeShape.IsSeeThrough(p.Kind, p.Classic)) MakeSeeThrough(mat);
                        mat.name = "GoodForBusiness_Slime_" + p.Kind + "_" + p.Emotion + (p.Open ? "_open" : "") + (p.Classic ? "_classic" : "");
                        return true;
                    }
                }
            }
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
    }

    /// <summary>Calls the face upload once per frame.</summary>
    internal sealed class FaceUploadDriver : MonoBehaviour
    {
        private void Update()
        {
            try { SlimeVisualFactory.Tick(); }
            catch (System.Exception e) { ModFault.Report("FaceUploadDriver.Update", e); }
        }
    }
}
