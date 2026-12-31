using UnityEngine;

namespace GoodForBusiness.Slimes
{
    /// <summary>
    /// A long, code-built tendril the Scavenger Slime reaches into the facility with. Every peer builds its own from one RPC.
    /// It grows out, wobbles while it reaches, and pulls back.
    /// </summary>
    internal sealed class ScavengerTendril : MonoBehaviour
    {
        public const float Length = 5f;
        private const float Thickness = 0.28f;
        private const float GrowSeconds = 1.5f;

        private Transform? _tube;
        private Vector3 _dir = Vector3.forward;
        private float _age = -1f;
        private float _retractFrom = -1f;
        private static Material? _mat;

        public static void Show(Transform slime, Vector3 worldTarget, bool on)
        {
            var t = slime.GetComponentInChildren<ScavengerTendril>(true);
            if (t == null)
            {
                if (!on) return;
                var go = new GameObject("ScavengerTendril");
                go.transform.SetParent(slime, false);
                t = go.AddComponent<ScavengerTendril>();
            }
            if (on) t.Begin(worldTarget);
            else t.Retract();
        }

        private void Begin(Vector3 worldTarget)
        {
            var d = worldTarget - transform.parent.position;
            d.y = 0f;
            _dir = d.sqrMagnitude > 1e-4f ? d.normalized : transform.parent.forward;
            _age = 0f;
            _retractFrom = -1f;
            Build();
            gameObject.SetActive(true);
        }

        private void Retract()
        {
            if (_age >= 0f && _retractFrom < 0f) _retractFrom = _age;
        }

        private void Build()
        {
            if (_tube != null) return;
            var cap = GameObject.CreatePrimitive(PrimitiveType.Capsule);
            cap.name = "Tube";
            var col = cap.GetComponent<Collider>();
            if (col != null) Destroy(col);
            _tube = cap.transform;
            _tube.SetParent(transform, false);
            var rend = cap.GetComponent<Renderer>();
            if (_mat == null)
            {
                var shader = Shader.Find("HDRP/Lit");
                _mat = shader != null ? new Material(shader) : new Material(rend.sharedMaterial);
                var c = new Color(0.76f, 0.8f, 0.7f, 1f);
                foreach (var n in new[] { "_BaseColor", "_Color" })
                    if (_mat.HasProperty(n)) _mat.SetColor(n, c);
                if (_mat.HasProperty("_Smoothness")) _mat.SetFloat("_Smoothness", 0.35f);
                if (_mat.HasProperty("_Metallic")) _mat.SetFloat("_Metallic", 0f);
                _mat.name = "GoodForBusiness_ScavengerTendril";
            }
            rend.sharedMaterial = _mat;
        }

        private void Update()
        {
            using var frameTimer = FrameWatch.Time("tendril");
            try
            {
                if (_age < 0f || _tube == null) return;
                _age += Time.deltaTime;
                float len;
                if (_retractFrom >= 0f)
                {
                    float back = (_age - _retractFrom) / GrowSeconds;
                    if (back >= 1f) { _age = -1f; gameObject.SetActive(false); return; }
                    len = Length * Mathf.Min(1f, _retractFrom / GrowSeconds) * (1f - back);
                }
                else len = Length * Mathf.Min(1f, _age / GrowSeconds);
                float wobble = Mathf.Sin(_age * 7f) * 0.06f;
                // A capsule is 2 units tall along Y. Lay it along the direction with its base at the slime centre.
                var origin = transform.parent.position + Vector3.up * 0.4f;
                _tube.position = origin + _dir * (len * 0.5f) + Vector3.up * wobble;
                _tube.rotation = Quaternion.FromToRotation(Vector3.up, _dir);
                _tube.localScale = new Vector3(Thickness, Mathf.Max(0.01f, len * 0.5f), Thickness * (1f + 0.15f * Mathf.Sin(_age * 5f)));
            }
            catch (System.Exception faultEx)
            {
                ModFault.Report("ScavengerTendril.Update", faultEx);
            }
        }
    }
}
