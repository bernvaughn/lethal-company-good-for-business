using UnityEngine;

namespace GoodForBusiness.Slimes
{
    /// <summary>
    /// Client look for a calm gorilla: a small yellow banana floats over its head. Added when the host says the
    /// gorilla is calm, removed when it is not. Also plays a short munch when a banana was eaten.
    /// </summary>
    internal class GorillaCalmMark : MonoBehaviour
    {
        private Transform? _mark;
        private float _top = 3f;
        private static AudioClip? _munch;

        public static void Set(GameObject gorilla, bool calm, bool ate)
        {
            var existing = gorilla.GetComponent<GorillaCalmMark>();
            if (!calm)
            {
                if (existing != null) Destroy(existing);
                return;
            }
            if (existing == null) existing = gorilla.AddComponent<GorillaCalmMark>();
            existing.Show();
            if (ate) existing.PlayMunch();
        }

        private void Show()
        {
            if (_mark != null) return;
            float top = 0f;
            foreach (var r in GetComponentsInChildren<Renderer>())
                if (r != null && r.enabled) top = Mathf.Max(top, r.bounds.max.y - transform.position.y);
            _top = top > 0.5f ? top + 0.35f : 3f;
            var pivot = new GameObject("CalmMark");
            pivot.transform.SetParent(transform, false);
            pivot.transform.localPosition = Vector3.up * _top;
            var banana = BananaLook.Build(pivot.transform, "CalmBanana");
            banana.transform.localScale = Vector3.one * 1.6f;
            _mark = pivot.transform;
        }

        private void Update()
        {
            if (_mark == null) return;
            _mark.localPosition = new Vector3(0f, _top + 0.06f * Mathf.Sin(Time.time * 2.2f), 0f);
            _mark.Rotate(0f, 60f * Time.deltaTime, 0f, Space.Self);
        }

        private void OnDestroy()
        {
            if (_mark != null) Destroy(_mark.gameObject);
        }

        private void PlayMunch()
        {
            try
            {
                if (_munch == null)
                {
                    const int rate = 22050;
                    var data = new float[(int)(rate * 0.45f)];
                    var rng = new System.Random(7);
                    for (int i = 0; i < data.Length; i++)
                    {
                        float t = i / (float)rate;
                        // Three soft crunches: short noise bursts that fade out.
                        float phase = t % 0.15f;
                        float env = Mathf.Exp(-phase * 40f);
                        data[i] = ((float)rng.NextDouble() * 2f - 1f) * env * 0.5f;
                    }
                    _munch = AudioClip.Create("GfbMunch", data.Length, 1, rate, false);
                    _munch.SetData(data, 0);
                }
                var src = gameObject.AddComponent<AudioSource>();
                src.spatialBlend = 1f;
                src.minDistance = 3f;
                src.maxDistance = 25f;
                src.rolloffMode = AudioRolloffMode.Linear;
                src.PlayOneShot(_munch, 0.8f);
                Destroy(src, 1f);
            }
            catch (System.Exception e)
            {
                GoodForBusinessPlugin.Log.LogWarning($"[GoodForBusiness] Munch sound failed: {e.Message}");
            }
        }
    }
}
