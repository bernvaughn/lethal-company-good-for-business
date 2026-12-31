using System.Collections.Generic;
using GoodForBusiness.Core;
using GoodForBusiness.Logic;
using UnityEngine;

namespace GoodForBusiness.Slimes
{
    /// <summary>
    /// The goo a dying slime throws. One root object per burst drives all its blobs, so it outlives the slime.
    /// The blobs have no collider and no rigidbody: they only look like goo. They fade by shrinking, not by alpha.
    /// </summary>
    internal class GooBurst : MonoBehaviour
    {
        private const float RestMin = 3f, RestMax = 5f, ShrinkSeconds = 1f, HardLife = 8f, Gravity = 14f;

        /// <summary>Blobs alive on this peer. The burst plan reads it for the cap.</summary>
        internal static int LiveBlobs;
        private static Material? _mat;
        private static SlimeType _matKind = SlimeType.None;
        private static AudioClip? _small, _big;

        private sealed class Blob
        {
            public Transform T = null!;
            public Vector3 Vel;
            public bool Landed;
            public float LandedAt, Rest, Size;
            public Vector3 FlatScale;
        }

        private readonly List<Blob> _blobs = new List<Blob>();
        private float _born;
        private int _mask;

        internal static void ResetStatics() { LiveBlobs = 0; _mat = null; _matKind = SlimeType.None; }

        internal static void Spawn(Vector3 origin, SlimeType kind, in BurstPlan plan, bool explosive, Vector3 blastDir, bool aboard, Material? donor)
        {
            var round = StartOfRound.Instance;
            var go = new GameObject("GooBurst");
            go.transform.position = origin;
            if (aboard && round != null && round.elevatorTransform != null) go.transform.SetParent(round.elevatorTransform, true);
            var burst = go.AddComponent<GooBurst>();
            burst._born = Time.time;
            burst._mask = round != null ? round.collidersAndRoomMaskAndDefault : ~0;
            var mat = GetMaterial(kind, donor);
            var rng = new System.Random(origin.GetHashCode() ^ (int)(Time.time * 1000f));
            for (int i = 0; i < plan.Blobs; i++)
            {
                var prim = GameObject.CreatePrimitive(PrimitiveType.Sphere);
                var col = prim.GetComponent<Collider>();
                if (col != null) Destroy(col);
                prim.name = "Blob";
                prim.transform.SetParent(go.transform, true);
                float size = plan.BlobSize * (0.6f + 0.8f * (float)rng.NextDouble());
                prim.transform.position = origin + Vector3.up * 0.3f;
                prim.transform.localScale = Vector3.one * size;
                var r = prim.GetComponent<Renderer>();
                r.sharedMaterial = mat;
                r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
                double ang = rng.NextDouble() * System.Math.PI * 2.0;
                float reach = 0.4f + 0.6f * (float)rng.NextDouble();
                var dir = new Vector3((float)System.Math.Cos(ang), 0f, (float)System.Math.Sin(ang));
                if (explosive && blastDir.sqrMagnitude > 0.01f) dir = (dir + blastDir.normalized * 0.8f).normalized;
                float up = plan.Height * (0.6f + 0.4f * (float)rng.NextDouble());
                // v0 for a given height h: sqrt(2 g h). Horizontal speed from the spread and the flight time.
                float vy = Mathf.Sqrt(2f * Gravity * up);
                float flight = 2f * vy / Gravity;
                float vh = Mathf.Min(plan.Speed, plan.Spread * reach / Mathf.Max(0.2f, flight));
                burst._blobs.Add(new Blob { T = prim.transform, Vel = dir * vh + Vector3.up * vy, Size = size });
            }
            LiveBlobs += burst._blobs.Count;
            burst.PlaySplat(plan.Volume, explosive);
        }

        private static Material GetMaterial(SlimeType kind, Material? donor)
        {
            if (_mat != null && _matKind == kind) return _mat;
            var shader = donor != null ? donor.shader : Shader.Find("HDRP/Lit");
            var m = donor != null ? new Material(donor) : new Material(shader != null ? shader : Shader.Find("Standard"));
            var c = SlimeShape.BodyColor(kind, 0.5f);
            var col = new Color(c.R, c.G, c.B, 1f);
            foreach (var n in new[] { "_BaseColor", "_Color" })
                if (m.HasProperty(n)) m.SetColor(n, col);
            if (m.HasProperty("_BaseColorMap")) m.SetTexture("_BaseColorMap", null);
            if (m.HasProperty("_MainTex")) m.SetTexture("_MainTex", null);
            if (m.HasProperty("_Smoothness")) m.SetFloat("_Smoothness", 0.85f);
            m.name = "GoodForBusiness_Goo";
            _mat = m;
            _matKind = kind;
            return m;
        }

        private void PlaySplat(float volume, bool big)
        {
            try
            {
                var clip = big ? (_big ??= Make("GfbSplatBig", true)) : (_small ??= Make("GfbSplat", false));
                var src = gameObject.AddComponent<AudioSource>();
                src.spatialBlend = 1f;
                src.rolloffMode = AudioRolloffMode.Linear;
                src.minDistance = 3f;
                src.maxDistance = big ? 60f : 40f;
                src.playOnAwake = false;
                src.PlayOneShot(clip, volume);
                var extra = BabySlime.FindEatClip();
                if (extra != null) src.PlayOneShot(extra, volume * 0.5f);
            }
            catch (System.Exception e) { ModLog.WarnEvery("Splat sound failed: " + e.Message); }
        }

        private static AudioClip Make(string name, bool big)
        {
            var d = SplatSound.Samples(big);
            var clip = AudioClip.Create(name, d.Length, 1, SplatSound.SampleRate, false);
            clip.SetData(d, 0);
            return clip;
        }

        private void Update()
        {
            using var frameTimer = FrameWatch.Time("goo burst");
            try
            {
                float now = Time.time, dt = Time.deltaTime;
                bool forceEnd = now - _born > HardLife;
                for (int i = _blobs.Count - 1; i >= 0; i--)
                {
                    var b = _blobs[i];
                    if (b.T == null) { Remove(i); continue; }
                    if (forceEnd) { Remove(i); continue; }
                    if (!b.Landed)
                    {
                        b.Vel += Vector3.down * Gravity * dt;
                        var step = b.Vel * dt;
                        var from = b.T.position;
                        if (Physics.Raycast(from, step.normalized, out var hit, step.magnitude + b.Size * 0.5f, _mask, QueryTriggerInteraction.Ignore))
                        {
                            b.Landed = true;
                            b.LandedAt = now;
                            b.Rest = Random.Range(RestMin, RestMax);
                            b.T.position = hit.point + hit.normal * 0.01f;
                            b.T.rotation = Quaternion.FromToRotation(Vector3.up, hit.normal);
                            b.FlatScale = new Vector3(b.Size * 1.6f, b.Size * 0.25f, b.Size * 1.6f);
                            b.T.localScale = b.FlatScale;
                        }
                        else b.T.position = from + step;
                    }
                    else
                    {
                        float t = now - b.LandedAt - b.Rest;
                        if (t >= ShrinkSeconds) { Remove(i); continue; }
                        if (t > 0f) b.T.localScale = b.FlatScale * (1f - t / ShrinkSeconds);
                    }
                }
                if (_blobs.Count == 0) Destroy(gameObject, 1.5f); // let the sound finish
            }
            catch (System.Exception faultEx)
            {
                ModFault.Report("Blob.Update", faultEx);
            }
        }

        private void Remove(int i)
        {
            var b = _blobs[i];
            if (b.T != null) Destroy(b.T.gameObject);
            _blobs.RemoveAt(i);
            if (LiveBlobs > 0) LiveBlobs--;
        }

        private void OnDestroy()
        {
            LiveBlobs = Mathf.Max(0, LiveBlobs - _blobs.Count);
            _blobs.Clear();
        }
    }
}
