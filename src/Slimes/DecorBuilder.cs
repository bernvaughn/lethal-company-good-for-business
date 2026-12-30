using System.Collections.Generic;
using System.Linq;
using GoodForBusiness.Core;
using GoodForBusiness.Logic;
using UnityEngine;
using UnityEngine.Rendering;

namespace GoodForBusiness.Slimes
{
    /// <summary>
    /// Turns the pure part list of a kind into collider-free children of the body. Static parts are baked into one cached mesh per
    /// (kind, group, colour) and use one shared material per colour, so a slime adds only a few draw calls.
    /// </summary>
    internal static class DecorBuilder
    {
        private static readonly Dictionary<(SlimeType, DecorGroup, DecorColor), Mesh> Meshes = new Dictionary<(SlimeType, DecorGroup, DecorColor), Mesh>();
        private static readonly Dictionary<(DecorColor, int), Material> Materials = new Dictionary<(DecorColor, int), Material>();
        private static Mesh? _sphere;

        /// <summary>Adds the kind's shapes under <paramref name="body"/> and the view that drives them. Does nothing for a kind with no shapes.</summary>
        public static SlimeDecorView? Build(Transform body, SlimeType kind, bool dead, bool classic)
        {
            if (classic && kind != SlimeType.Porter) return null;
            var parts = classic ? SlimeDecor.ClassicHandle : SlimeDecor.For(kind);
            if (parts.Count == 0) return null;
            var view = body.gameObject.AddComponent<SlimeDecorView>();
            var root = new GameObject("Decor").transform;
            root.SetParent(body, false);
            Transform? pocket = null;
            if (parts.Any(p => p.Group == DecorGroup.Pocket))
            {
                pocket = new GameObject("Pocket").transform;
                pocket.SetParent(root, false);
                view.SetPocket(pocket);
            }
            foreach (var bucket in parts.Where(p => p.Group != DecorGroup.Steam && p.Group != DecorGroup.Beacon).GroupBy(p => (p.Group, p.Color)))
            {
                var list = bucket.ToList();
                var go = new GameObject("Decor_" + bucket.Key.Group + "_" + bucket.Key.Color);
                go.transform.SetParent(bucket.Key.Group == DecorGroup.Pocket ? pocket : root, false);
                go.AddComponent<MeshFilter>().sharedMesh = MeshFor(kind, bucket.Key.Group, bucket.Key.Color, list);
                var r = go.AddComponent<MeshRenderer>();
                Setup(r, list.Max(p => p.Extent));
                view.Add(r, bucket.Key.Color, SlimeDecor.HidesWhenHeld(bucket.Key.Group), dead);
            }
            foreach (var p in parts.Where(p => p.Group == DecorGroup.Steam || p.Group == DecorGroup.Beacon))
            {
                var go = new GameObject("Decor_" + p.Name);
                go.transform.SetParent(root, false);
                go.transform.localPosition = new Vector3(p.Pos.X, p.Pos.Y, p.Pos.Z);
                go.transform.localScale = new Vector3(p.Scale.X, p.Scale.Y, p.Scale.Z);
                go.AddComponent<MeshFilter>().sharedMesh = SphereMesh();
                var r = go.AddComponent<MeshRenderer>();
                Setup(r, 0f);
                view.Add(r, p.Color, true, dead);
                if (p.Group == DecorGroup.Steam) view.AddSteam(go.transform, go.transform.localPosition, go.transform.localScale);
                else view.SetBeacon(r);
            }
            view.Finish(dead);
            return view;
        }

        private static void Setup(MeshRenderer r, float extent)
        {
            // Small parts cast no shadow. Hats, brims and helmets keep theirs.
            r.shadowCastingMode = extent < SlimeDecor.ShadowMinExtent ? ShadowCastingMode.Off : ShadowCastingMode.On;
            r.receiveShadows = true;
        }

        private static Mesh SphereMesh()
        {
            if (_sphere == null) _sphere = PropLook.ToMesh(DecorMesh.Sphere(), "GoodForBusiness_DecorSphere");
            return _sphere;
        }

        private static Mesh MeshFor(SlimeType kind, DecorGroup group, DecorColor color, List<DecorPart> parts)
        {
            var key = (kind, group, color);
            if (Meshes.TryGetValue(key, out var m) && m != null) return m;
            m = PropLook.ToMesh(DecorMesh.Bake(parts), "GoodForBusiness_Decor_" + kind + "_" + group + "_" + color);
            Meshes[key] = m;
            return m;
        }

        private static Color ToColor((float R, float G, float B) c, float a = 1f) => new Color(c.R, c.G, c.B, a);

        /// <summary>One material per colour for every slime. <paramref name="lit"/> only changes the beacon dome.</summary>
        public static Material MaterialFor(DecorColor color, bool dead, bool lit = false)
        {
            lit &= !dead;
            var key = (color, dead ? 1 : lit ? 2 : 0);
            if (Materials.TryGetValue(key, out var cached) && cached != null) return cached;
            var rgb = SlimeDecor.Rgb(color);
            if (dead) rgb = SlimeShape.DeadTint(rgb);
            Material mat;
            if (SlimeDecor.IsSeeThrough(color))
            {
                mat = new Material(PropLook.Solid(ToColor(rgb))) { name = "GoodForBusiness_DecorWing" + (dead ? "_dead" : "") };
                foreach (var n in new[] { "_BaseColor", "_Color" })
                    if (mat.HasProperty(n)) mat.SetColor(n, ToColor(rgb, SlimeDecor.WingAlpha));
                SlimeVisualFactory.MakeSeeThrough(mat);
            }
            else if (SlimeDecor.IsEmissive(color) && !dead)
            {
                mat = new Material(PropLook.Solid(ToColor(rgb))) { name = "GoodForBusiness_Decor_" + color + (lit ? "_lit" : "") };
                // The lamp glows weakly. The dome is dim until it flashes.
                float k = color == DecorColor.LampYellow ? 0.6f : lit ? 5f : 0.08f;
                if (mat.HasProperty("_UseEmissiveIntensity")) mat.SetFloat("_UseEmissiveIntensity", 0f);
                if (mat.HasProperty("_EmissiveColor")) mat.SetColor("_EmissiveColor", new Color(rgb.R * k, rgb.G * k, rgb.B * k));
                mat.EnableKeyword("_EMISSIVE_COLOR_MAP");
                mat.globalIlluminationFlags = MaterialGlobalIlluminationFlags.RealtimeEmissive;
            }
            else
            {
                mat = PropLook.Solid(ToColor(rgb));
            }
            Materials[key] = mat;
            return mat;
        }
    }
}
