using UnityEngine;

namespace GoodForBusiness.Slimes
{
    /// <summary>Shared additive unlit material for the beacon column and the searchlight outline. Built once.</summary>
    internal static class GlowMaterials
    {
        public static readonly Color Lantern = new Color(1f, 0.8f, 0.45f);
        public static readonly int ColorId = Shader.PropertyToID("_UnlitColor");
        public static readonly int EmissiveId = Shader.PropertyToID("_EmissiveColor");
        private static Material? _additive;

        /// <summary>HDRP/Unlit, transparent, additive, no depth write, fog off so it shows through fog.</summary>
        public static Material Additive()
        {
            if (_additive != null) return _additive;
            var shader = Shader.Find("HDRP/Unlit") ?? Shader.Find("Unlit/Color") ?? Shader.Find("Sprites/Default");
            var m = new Material(shader) { name = "GFB_LanternGlow" };
            m.SetFloat("_SurfaceType", 1f);
            m.SetFloat("_BlendMode", 1f);
            m.SetFloat("_SrcBlend", 1f);
            m.SetFloat("_DstBlend", 1f);
            m.SetFloat("_AlphaSrcBlend", 1f);
            m.SetFloat("_AlphaDstBlend", 1f);
            m.SetFloat("_ZWrite", 0f);
            m.SetFloat("_EnableFogOnTransparent", 0f);
            m.SetFloat("_CullMode", 0f);
            m.SetFloat("_CullModeForward", 0f);
            m.SetFloat("_DoubleSidedEnable", 1f);
            m.EnableKeyword("_SURFACE_TYPE_TRANSPARENT");
            m.EnableKeyword("_BLENDMODE_ADD");
            m.SetOverrideTag("RenderType", "Transparent");
            m.SetColor(ColorId, new Color(0f, 0f, 0f, 1f));
            try { UnityEngine.Rendering.HighDefinition.HDMaterial.ValidateMaterial(m); }
            catch (System.Exception e) { ModLog.WarnEvery("Glow material keeps hand-set keywords: " + e.Message); }
            m.renderQueue = 3100;
            _additive = m;
            return m;
        }

        private static Material? _core;

        /// <summary>Opaque emissive material, built like the lit dome lamp. Colour goes per renderer on EmissiveId.</summary>
        public static Material Core()
        {
            if (_core != null) return _core;
            var m = new Material(PropLook.Solid(Color.black)) { name = "GFB_GlowCore" };
            if (m.HasProperty("_UseEmissiveIntensity")) m.SetFloat("_UseEmissiveIntensity", 0f);
            m.EnableKeyword("_EMISSIVE_COLOR_MAP");
            m.globalIlluminationFlags = MaterialGlobalIlluminationFlags.RealtimeEmissive;
            _core = m;
            return m;
        }

        public static void SetCore(Renderer r, MaterialPropertyBlock block, Color col)
        {
            col.a = 1f;
            r.GetPropertyBlock(block);
            block.SetColor(EmissiveId, col);
            r.SetPropertyBlock(block);
        }

        public static string Describe(Material m) =>
            (m.shader != null ? m.shader.name : "none") + "|" + string.Join(" ", m.shaderKeywords) + "|" + m.renderQueue;
    }
}
