using System.Collections.Generic;
using GoodForBusiness.Logic;
using Unity.Netcode;
using UnityEngine;

namespace GoodForBusiness.Slimes
{
    /// <summary>
    /// The scent trail of a too-big Scout Slime. The host sends the route once per landing. Each peer draws it
    /// with one world-space particle system (at most MaxMotes + LaunchMotes particles) filled from the same
    /// formula, so every player sees the same trail. No object is networked per mote.
    /// </summary>
    public class ScentTrailEffect : NetworkBehaviour
    {
        public const int LaunchMotes = 12;
        private const float LaunchTravelSeconds = 3.5f;
        private const float MoteLift = 0.9f;
        private const float MoteSize = 0.16f;
        private static readonly Color Mint = new Color(0.45f, 1f, 0.7f);

        private ParticleSystem? _ps;
        private ParticleSystem.Particle[]? _buf;
        private List<(float x, float y, float z)> _route = new List<(float x, float y, float z)>();
        private List<float> _spawn = new List<float>();
        private float _length, _lifetime;
        private Vector3 _launchTo;
        private float _startedAt;
        private bool _active;

        public bool Active => _active;

        // ---- Host ----

        public void HostStart(Vector3[] route, Vector3 launchTo, float lifetime, float spacing)
        {
            if (!IsServer) return;
            StartTrailClientRpc(route, launchTo, lifetime, spacing);
        }

        public void HostStop()
        {
            if (!IsServer || !_active) return;
            StopTrailClientRpc();
        }

        [ClientRpc]
        private void StartTrailClientRpc(Vector3[] route, Vector3 launchTo, float lifetime, float spacing)
        {
            _route = new List<(float x, float y, float z)>(route.Length);
            foreach (var p in route) _route.Add((p.x, p.y + MoteLift, p.z));
            _length = ScentTrail.Length(_route);
            _spawn = ScentTrail.SpawnDistances(_length, spacing);
            _lifetime = lifetime;
            _launchTo = launchTo + Vector3.up * MoteLift;
            _startedAt = Time.time;
            _active = true;
            EnsureSystem();
        }

        [ClientRpc]
        private void StopTrailClientRpc() => Clear();

        public override void OnNetworkDespawn()
        {
            Clear();
            if (_ps != null) Destroy(_ps.gameObject);
            base.OnNetworkDespawn();
        }

        private void OnDestroy()
        {
            if (_ps != null) Destroy(_ps.gameObject);
        }

        private void Clear()
        {
            _active = false;
            if (_ps != null) _ps.Clear();
        }

        // ---- Every peer ----

        private void EnsureSystem()
        {
            if (_ps != null) return;
            var go = new GameObject("ScentTrail");
            _ps = go.AddComponent<ParticleSystem>();
            _ps.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
            var main = _ps.main;
            main.simulationSpace = ParticleSystemSimulationSpace.World;
            main.loop = true;
            main.playOnAwake = false;
            main.maxParticles = ScentTrail.MaxMotes + LaunchMotes;
            main.startLifetime = 1f;
            var em = _ps.emission;
            em.enabled = false;
            var shape = _ps.shape;
            shape.enabled = false;
            var r = go.GetComponent<ParticleSystemRenderer>();
            r.renderMode = ParticleSystemRenderMode.Mesh;
            r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            r.receiveShadows = false;
            var prim = GameObject.CreatePrimitive(PrimitiveType.Sphere);
            r.mesh = prim.GetComponent<MeshFilter>().sharedMesh;
            Destroy(prim);
            var shader = Shader.Find("HDRP/Lit");
            if (shader != null)
            {
                var mat = new Material(shader);
                if (mat.HasProperty("_BaseColor")) mat.SetColor("_BaseColor", Mint);
                if (mat.HasProperty("_EmissiveColor")) mat.SetColor("_EmissiveColor", new Color(0.4f, 2.6f, 1.4f));
                if (mat.HasProperty("_UseEmissiveIntensity")) mat.SetFloat("_UseEmissiveIntensity", 0f);
                mat.EnableKeyword("_EMISSIVE_COLOR_MAP");
                mat.globalIlluminationFlags = MaterialGlobalIlluminationFlags.RealtimeEmissive;
                r.sharedMaterial = mat;
            }
            _buf = new ParticleSystem.Particle[ScentTrail.MaxMotes + LaunchMotes];
            _ps.Play();
        }

        private void LateUpdate()
        {
            if (!_active || _ps == null || _buf == null) return;
            var round = StartOfRound.Instance;
            if (round == null || !round.shipHasLanded || round.inShipPhase || round.shipIsLeaving) { Clear(); return; }
            var goo = GetComponent<BusinessGooAI>();
            if (goo != null && goo.isEnemyDead) { Clear(); return; }

            int n = 0;
            float since = Time.time - _startedAt;
            if (since < ScentTrail.LaunchSeconds + LaunchTravelSeconds)
            {
                var from = transform.position + Vector3.up * MoteLift;
                for (int i = 0; i < LaunchMotes; i++)
                {
                    float t = (since - i * (ScentTrail.LaunchSeconds / LaunchMotes)) / LaunchTravelSeconds;
                    if (t < 0f || t > 1f) continue;
                    float a = t < 0.15f ? t / 0.15f : (t > 0.7f ? (1f - t) / 0.3f : 1f);
                    Put(n++, Vector3.Lerp(from, _launchTo, t), a);
                }
            }
            for (int i = 0; i < _spawn.Count && n < _buf.Length; i++)
            {
                var m = ScentTrail.Mote(_spawn[i], ScentTrail.Phase(i, _lifetime), Time.time, _lifetime, ScentTrail.MoteSpeed, _length);
                if (m.alpha <= 0f) continue;
                var (pos, _) = ScentTrail.PointAt(_route, m.distance);
                Put(n++, new Vector3(pos.x, pos.y, pos.z), m.alpha);
            }
            _ps.SetParticles(_buf, n);
        }

        private void Put(int i, Vector3 pos, float alpha)
        {
            var p = new ParticleSystem.Particle();
            p.position = pos;
            p.startSize = MoteSize * Mathf.Clamp01(alpha);
            p.startColor = Mint;
            p.remainingLifetime = 1f;
            p.startLifetime = 2f;
            _buf![i] = p;
        }
    }
}
