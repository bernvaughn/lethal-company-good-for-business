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
            m.EnableKeyword("_ENABLE_FOG_ON_TRANSPARENT_OFF");
            m.SetOverrideTag("RenderType", "Transparent");
            m.renderQueue = 3100;
            m.SetColor(ColorId, new Color(0f, 0f, 0f, 1f));
            _additive = m;
            return m;
        }
    }
}
