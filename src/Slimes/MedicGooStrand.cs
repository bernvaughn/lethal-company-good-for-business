using UnityEngine;

namespace GoodForBusiness.Slimes
{
    /// <summary>
    /// A goo blob that flies from a giant Medic to the slime that bites it, with a thin strand behind it.
    /// Built in code, like the Scavenger tendril. It reads both transforms every frame, because orbit slimes move.
    /// </summary>
    internal sealed class MedicGooStrand : MonoBehaviour
    {
        private const float Seconds = 1f;
        private Transform? _from, _to;
        private Transform? _blob, _strand;
        private float _age;
        private static Material? _mat;

        public static void Show(Transform from, Transform to)
        {
            var go = new GameObject("MedicGooStrand");
            var s = go.AddComponent<MedicGooStrand>();
            s._from = from;
            s._to = to;
            s.Build();
        }

        private Transform Piece(PrimitiveType type)
        {
            var p = GameObject.CreatePrimitive(type);
            var col = p.GetComponent<Collider>();
            if (col != null) Destroy(col);
            p.transform.SetParent(transform, false);
            var rend = p.GetComponent<Renderer>();
            if (_mat == null)
            {
                var shader = Shader.Find("HDRP/Lit");
                _mat = shader != null ? new Material(shader) : new Material(rend.sharedMaterial);
                var c = new Color(0.95f, 0.55f, 0.6f, 1f);
                foreach (var n in new[] { "_BaseColor", "_Color" })
                    if (_mat.HasProperty(n)) _mat.SetColor(n, c);
                if (_mat.HasProperty("_Smoothness")) _mat.SetFloat("_Smoothness", 0.5f);
                _mat.name = "GoodForBusiness_MedicGooStrand";
            }
            rend.sharedMaterial = _mat;
            return p.transform;
        }

        private void Build()
        {
            _blob = Piece(PrimitiveType.Sphere);
            _strand = Piece(PrimitiveType.Capsule);
            _blob.localScale = Vector3.one * 0.45f;
        }

        private void Update()
        {
            using var frameTimer = FrameWatch.Time("medic strand");
            try
            {
                _age += Time.deltaTime;
                if (_from == null || _to == null || _blob == null || _strand == null || _age >= Seconds) { Destroy(gameObject); return; }
                float t = _age / Seconds;
                var a = _from.position + Vector3.up * 0.5f;
                var b = _to.position + Vector3.up * 0.4f;
                var pos = Vector3.Lerp(a, b, t) + Vector3.down * (Mathf.Sin(t * Mathf.PI) * Mathf.Min(2f, (b - a).magnitude * 0.08f));
                _blob.position = pos;
                _blob.localScale = Vector3.one * (0.45f * (1f - 0.4f * t));
                var d = pos - a;
                float len = d.magnitude;
                if (len < 0.05f) return;
                // A capsule is 2 units tall along Y. Lay it from the Medic to the blob.
                _strand.position = a + d * 0.5f;
                _strand.rotation = Quaternion.FromToRotation(Vector3.up, d / len);
                _strand.localScale = new Vector3(0.08f, len * 0.5f, 0.08f);
            }
            catch (System.Exception faultEx)
            {
                ModFault.Report("MedicGooStrand.Update", faultEx);
            }
        }
    }
}
