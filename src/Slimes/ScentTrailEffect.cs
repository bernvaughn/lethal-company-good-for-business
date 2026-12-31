using System.Collections.Generic;
using GoodForBusiness.Core;
using GoodForBusiness.Logic;
using Unity.Netcode;
using UnityEngine;

namespace GoodForBusiness.Slimes
{
    /// <summary>
    /// The scent trail of a too-big Scout Slime. The host keeps the route for the whole landing. Each peer draws it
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
        private readonly List<(float x, float y, float z)> _route = new List<(float x, float y, float z)>();
        private List<float> _spawn = new List<float>();
        private float _length, _lifetime;
        private Vector3 _launchFrom, _launchTo;
        private double _startedAt;
        private int _held, _requested, _lastSerial;
        private float _retryAt;
        private float _cloudAlpha;
        private ScoutCloudState? _cloudState;
        private bool _drawn;
        private Material? _lit;
        private BusinessGooAI? _goo;
        private SlimeHopper? _hopper;

        private readonly NetworkVariable<int> _serial = new NetworkVariable<int>(
            0, NetworkVariableReadPermission.Everyone, NetworkVariableWritePermission.Server);
        private Vector3[] _corners = System.Array.Empty<Vector3>();
        private float _spacing;
        public bool Active => _serial.Value != 0;

        // Publish the serial first. Each observer fetches the route when ready, including on late spawn.
        // A one-shot broadcast could arrive before its serial or before the observer finished loading.
        public void HostStart(Vector3[] route, Vector3 launchTo, float lifetime, float spacing)
        {
            if (!IsServer || !IsSpawned || route.Length < 2) return;
            _corners = route;
            _spacing = spacing;
            _serial.Value = ++_lastSerial;
            Receive(_serial.Value, route, transform.position, launchTo, lifetime, spacing, NetworkManager.ServerTime.Time);
        }

        public void HostStop()
        {
            if (!IsServer || !Active) return;
            _serial.Value = 0;
            _corners = System.Array.Empty<Vector3>();
            Clear("host stopped");
        }

        [ServerRpc(RequireOwnership = false)]
        private void RequestTrailServerRpc(int serial, ServerRpcParams request = default)
        {
            try
            {
                if (!IsSpawned || !ScentTrailSync.Matches(_serial.Value, serial)) return;
                var target = new ClientRpcParams
                {
                    Send = new ClientRpcSendParams { TargetClientIds = new[] { request.Receive.SenderClientId } }
                };
                StartTrailClientRpc(serial, _corners, _launchFrom, _launchTo, _lifetime, _spacing, _startedAt, target);
            }
            catch (System.Exception faultEx)
            {
                ModFault.Report("ScentTrailEffect.RequestTrailServerRpc", faultEx);
            }
        }

        [ClientRpc]
        private void StartTrailClientRpc(int serial, Vector3[] route, Vector3 launchFrom, Vector3 launchTo, float lifetime, float spacing,
            double startedAt, ClientRpcParams _ = default)
        {
            try
            {
                if (!IsSpawned || !ScentTrailSync.Matches(_serial.Value, serial) || serial == _held) return;
                if (route == null || route.Length < 2)
                {
                    if (DebugEnabled) Log($"Scent trail {serial} received an empty route. Will retry.");
                    return;
                }
                Receive(serial, route, launchFrom, launchTo, lifetime, spacing, startedAt);
            }
            catch (System.Exception faultEx)
            {
                ModFault.Report("ScentTrailEffect.StartTrailClientRpc", faultEx);
            }
        }

        private void Receive(int serial, Vector3[] route, Vector3 launchFrom, Vector3 launchTo, float lifetime, float spacing, double startedAt)
        {
            Clear("replaced");
            foreach (var p in route) _route.Add((p.x, p.y + MoteLift, p.z));
            _length = ScentTrail.Length(_route);
            _spawn = ScentTrail.SpawnDistances(_length, spacing);
            _lifetime = lifetime;
            _launchFrom = launchFrom;
            _launchTo = launchTo;
            _startedAt = startedAt;
            _held = serial;
            if (DebugEnabled) Log(ScentTrailSync.Received(serial, route.Length, _length));
        }

        private static bool DebugEnabled => ModLog.DebugOn;
        private void Log(string line) => ModLog.Debug($"Slime {NetworkObjectId} {line}");

        public override void OnNetworkDespawn()
        {
            Clear("despawn");
            _cloudAlpha = 0f;
            _requested = 0;
            _cloudState = null;
            if (_ps != null) _ps.Clear();
            base.OnNetworkDespawn();
        }

        public override void OnDestroy()
        {
            if (_lit != null) Destroy(_lit);
            if (_ps != null) Destroy(_ps.gameObject);
            base.OnDestroy();
        }

        private void Clear(string reason)
        {
            if (_held == 0) return;
            if (DebugEnabled) Log(ScentTrailSync.Cleared(_held, reason));
            _held = 0;
            _drawn = false;
            _route.Clear();
            _spawn.Clear();
            if (_ps != null) _ps.Clear();
        }

        private void EnsureSystem()
        {
            if (_ps != null) return;
            var go = new GameObject("ScentTrail");
            _ps = go.AddComponent<ParticleSystem>();
            _ps.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
            var main = _ps.main;
            main.simulationSpace = ParticleSystemSimulationSpace.World;
            // The system origin can be far outside the indoor camera's view.
            main.cullingMode = ParticleSystemCullingMode.AlwaysSimulate;
            main.loop = true;
            main.playOnAwake = false;
            main.maxParticles = ScentTrail.MaxMotes + LaunchMotes + ScoutMoteCloud.MaxMotes;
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
            if (shader != null && shader.isSupported)
            {
                var mat = _lit = new Material(shader);
                if (mat.HasProperty("_BaseColor")) mat.SetColor("_BaseColor", Mint);
                if (mat.HasProperty("_EmissiveColor")) mat.SetColor("_EmissiveColor", new Color(0.4f, 2.6f, 1.4f));
                if (mat.HasProperty("_UseEmissiveIntensity")) mat.SetFloat("_UseEmissiveIntensity", 0f);
                mat.EnableKeyword("_EMISSIVE_COLOR_MAP");
                mat.globalIlluminationFlags = MaterialGlobalIlluminationFlags.RealtimeEmissive;
                r.sharedMaterial = mat;
            }
            else
            {
                r.sharedMaterial = GlowMaterials.Additive();
                var block = new MaterialPropertyBlock();
                block.SetColor(GlowMaterials.ColorId, Mint);
                block.SetColor(GlowMaterials.EmissiveId, Mint * 2.6f);
                r.SetPropertyBlock(block);
            }
            _buf = new ParticleSystem.Particle[ScentTrail.MaxMotes + LaunchMotes + ScoutMoteCloud.MaxMotes];
            _ps.Play();
        }

        private void LateUpdate()
        {
            using var frameTimer = FrameWatch.Time("scent trail");
            try
            {
                if (!IsSpawned) return;
                int serial = _serial.Value;
                if (_held != 0 && _held != serial) Clear(serial == 0 ? "host stopped" : "replaced");
                if (!IsServer && ScentTrailSync.Request(serial, _held, _requested, Time.unscaledTime, _retryAt))
                {
                    if (DebugEnabled) Log($"Scent trail {serial} requesting route.");
                    _requested = serial;
                    _retryAt = Time.unscaledTime + ScentTrailSync.RetrySeconds;
                    RequestTrailServerRpc(serial);
                }

                Draw(serial);
            }
            catch (System.Exception faultEx)
            {
                ModFault.Report("ScentTrailEffect.LateUpdate", faultEx);
            }
        }

        private void Draw(int serial)
        {
            if (_goo == null) _goo = GetComponent<BusinessGooAI>();
            var goo = _goo;
            if (goo == null) return;
            bool scout = goo.Kind == SlimeType.Scout;
            if (!scout && !Active && _cloudAlpha <= 0f) return;
            if (_hopper == null) _hopper = GetComponent<SlimeHopper>();
            var state = ScentTrailSync.Cloud(scout, goo.GiantOnMoon.Value,
                GoodForBusinessPlugin.ModConfig.ScoutMoteCloud.Value, _hopper != null);
            if (_cloudState != state && DebugEnabled) Log("Scout cloud " + state + ".");
            _cloudState = state;
            bool wantCloud = state == ScoutCloudState.On;
            bool drawTrail = ScentTrailSync.Matches(serial, _held);
            if (!goo.GiantOnMoon.Value) _cloudAlpha = 0f;
            if (wantCloud || drawTrail) EnsureSystem();
            if (_ps == null || _buf == null) return;
            _cloudAlpha = ScoutMoteCloud.Step(_cloudAlpha, Time.deltaTime, ScoutMoteCloud.Target(wantCloud, drawTrail));

            double now = NetworkManager.ServerTime.Time;
            int n = 0;
            if (drawTrail)
            {
                float since = ScentTrailSync.Elapsed(now, _startedAt);
                if (since < ScentTrail.LaunchSeconds + LaunchTravelSeconds)
                {
                    for (int i = 0; i < LaunchMotes; i++)
                    {
                        float t = (since - i * (ScentTrail.LaunchSeconds / LaunchMotes)) / LaunchTravelSeconds;
                        if (t < 0f || t > 1f) continue;
                        float a = t < 0.15f ? t / 0.15f : (t > 0.7f ? (1f - t) / 0.3f : 1f);
                        Put(n++, Vector3.Lerp(_launchFrom, _launchTo, t) + Vector3.up * MoteLift, a);
                    }
                }
                for (int i = 0; i < _spawn.Count && n < ScentTrail.MaxMotes + LaunchMotes; i++)
                {
                    var m = ScentTrail.Mote(_spawn[i], ScentTrail.Phase(i, _lifetime), since, _lifetime, ScentTrail.MoteSpeed, _length);
                    if (m.alpha <= 0f) continue;
                    var (pos, _) = ScentTrail.PointAt(_route, m.distance);
                    Put(n++, new Vector3(pos.x, pos.y, pos.z), m.alpha);
                }
            }
            int trailCount = n;
            if (_cloudAlpha > 0f && _hopper != null)
            {
                int count = ScoutMoteCloud.Count(goo.SizeStage.Value, goo.FirstGiantStage.Value);
                float r = _hopper.Radius;
                var centre = transform.position + Vector3.up * (SlimeBody.Height(_hopper.BodyScale) * 0.5f);
                int shown = ScoutMoteCloud.Shown(count, _cloudAlpha);
                float scale = ScoutMoteCloud.MoteScale(_cloudAlpha);
                for (int i = 0; i < shown && n < _buf.Length; i++)
                {
                    var (ox, oy, oz) = ScoutMoteCloud.Offset(i, count, (float)now, r);
                    Put(n++, centre + new Vector3(ox, oy, oz), scale);
                }
            }
            _ps.SetParticles(_buf, n);
            if (!_drawn && trailCount > 0)
            {
                _drawn = true;
                if (DebugEnabled) Log(ScentTrailSync.Drawn(_held, trailCount, _lit != null ? _lit.shader.name : "additive fallback"));
            }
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
