using System.Collections.Generic;
using GoodForBusiness.Logic;
using UnityEngine;
using UnityEngine.Rendering.HighDefinition;

namespace GoodForBusiness.Slimes
{
    /// <summary>
    /// A warm light at the ship door and outside the main entrance and each fire exit. One set, run by the leader Lantern.
    /// It tears itself down when the leader stops calling Run.
    /// </summary>
    internal sealed class LanternDoorGlow : MonoBehaviour
    {
        private const float Lumen = 4000f, Range = 8f;
        private static LanternDoorGlow? _inst;
        private readonly List<HDAdditionalLightData> _lights = new List<HDAdditionalLightData>(8);
        private int _lastRun = -10;
        private float _shown = -1f;

        public static void Run(float factor)
        {
            if (_inst == null)
            {
                var go = new GameObject("LanternDoorGlow");
                _inst = go.AddComponent<LanternDoorGlow>();
                _inst.Build();
            }
            _inst._lastRun = Time.frameCount;
            _inst.SetFactor(factor);
        }

        private void Build()
        {
            var points = new List<Vector3>(8);
            var round = StartOfRound.Instance;
            if (ShipExit.TryOutsideWorld(round, out var ship)) points.Add(ship);
            foreach (var e in FindObjectsOfType<EntranceTeleport>())
                if (e != null && e.isEntranceToBuilding && e.entrancePoint != null) points.Add(e.entrancePoint.position);
            foreach (var p in points)
            {
                var go = new GameObject("DoorGlow");
                go.transform.SetParent(transform, false);
                go.transform.position = p + Vector3.up * 1.5f;
                var l = go.AddComponent<Light>();
                l.type = LightType.Point;
                l.range = Range;
                l.color = new Color(1f, 0.75f, 0.4f);
                l.shadows = LightShadows.None;
                var hd = go.GetComponent<HDAdditionalLightData>();
                if (hd == null) hd = go.AddComponent<HDAdditionalLightData>();
                hd.SetLightUnit(LightUnit.Lumen);
                hd.EnableShadows(false);
                hd.SetIntensity(Lumen, LightUnit.Lumen);
                _lights.Add(hd);
            }
            if (ModLog.DebugOn)
                ModLog.Debug(LanternSearchlightRules.DoorLog(points.Count));
        }

        private void SetFactor(float f)
        {
            if (Mathf.Approximately(f, _shown)) return;
            _shown = f;
            for (int i = 0; i < _lights.Count; i++) if (_lights[i] != null) _lights[i].SetIntensity(Lumen * f, LightUnit.Lumen);
        }

        private void Update()
        {
            using var frameTimer = FrameWatch.Time("lantern door");
            try
            {
                if (Time.frameCount - _lastRun > 2) Destroy(gameObject);
            }
            catch (System.Exception faultEx)
            {
                ModFault.Report("LanternDoorGlow.Update", faultEx);
            }
        }

        private void OnDestroy() { if (_inst == this) _inst = null; }
    }
}
