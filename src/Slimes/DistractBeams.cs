using System.Collections.Generic;
using GoodForBusiness.Logic;
using Unity.Netcode;
using UnityEngine;

namespace GoodForBusiness.Slimes
{
    /// <summary>
    /// The Distraction Slime's mini beams, drawn on every peer from the synced target ids. One cyan BeamLine per target:
    /// the held monster and up to 4 switched-off turrets. A beam is full at once, fades over 0.3 s when its target ends,
    /// and stops at a wall.
    /// </summary>
    internal sealed class DistractBeams
    {
        private sealed class Slot
        {
            public BeamLine Line = null!;
            public Transform? Target;
            public Collider? Body;
            public string Name = "";
            public float Level;
            public bool On;
            public Vector3 End;
            public float Cut = -1f;
            public float NextCast;
            public bool Ended;
        }

        private static readonly Color[] Colors = BuildColors();
        private readonly BusinessGooAI _goo;
        private readonly Dictionary<ulong, Slot> _slots = new Dictionary<ulong, Slot>();
        private readonly List<ulong> _gone = new List<ulong>();
        private readonly List<(ulong id, float meters)> _turrets = new List<(ulong id, float meters)>(4);
        private const int Segments = 4;

        public bool Active => _slots.Count > 0;

        public DistractBeams(BusinessGooAI goo) { _goo = goo; }

        private static Color[] BuildColors()
        {
            var c = DistractBeamRules.Cyan;
            var colors = new Color[Segments];
            for (int i = 0; i < Segments; i++) colors[i] = new Color(c.r, c.g, c.b, 1f) * 3f;
            return colors;
        }

        public void Run(SlimeNetworkSync sync, bool dead)
        {
            var wanted = dead ? new List<ulong>() : Wanted(sync);
            foreach (var kv in _slots) kv.Value.On = wanted.Contains(kv.Key);
            foreach (var id in wanted)
                if (!_slots.ContainsKey(id)) Start(id);
            float dt = Time.deltaTime;
            float scale = _goo.transform.lossyScale.x;
            float width = DistractBeamRules.Width(scale);
            float pulse = DistractBeamRules.Pulse(PulseTime());
            _gone.Clear();
            foreach (var kv in _slots)
            {
                var s = kv.Value;
                if (s.Target == null) s.On = false;
                if (s.On) s.Ended = false;
                if (!s.On && !s.Ended) { s.Ended = true; if (ModLog.DebugOn) ModLog.Debug(DistractBeamRules.EndLog(s.Name)); }
                s.Level = DistractBeamRules.Fade(s.Level, s.On, dt);
                if (s.Level <= 0f) { _gone.Add(kv.Key); continue; }
                Draw(s, width, pulse, scale);
            }
            foreach (var id in _gone)
            {
                _slots[id].Line.Destroy();
                _slots.Remove(id);
            }
        }

        private List<ulong> Wanted(SlimeNetworkSync sync)
        {
            _turrets.Clear();
            var nm = NetworkManager.Singleton;
            Vector3 from = _goo.transform.position;
            for (int i = 0; i < DistractBeamRules.MaxTurrets; i++)
            {
                ulong id = sync.BeamTurret(i).Value;
                if (id == 0UL || !Resolve(nm, id, out var t)) continue;
                _turrets.Add((id, Vector3.Distance(from, t.position)));
            }
            ulong monster = sync.BeamMonster.Value;
            if (monster != 0UL && !Resolve(nm, monster, out _)) monster = 0UL;
            return DistractBeamRules.Pick(monster, _turrets);
        }

        private static bool Resolve(NetworkManager? nm, ulong id, out Transform t)
        {
            t = null!;
            if (nm == null || nm.SpawnManager == null) return false;
            if (!nm.SpawnManager.SpawnedObjects.TryGetValue(id, out var obj) || obj == null) return false;
            t = obj.transform;
            return true;
        }

        private float PulseTime()
        {
            if (_goo.LastSirenTime >= 0f) return Time.time - _goo.LastSirenTime;
            var nm = NetworkManager.Singleton;
            return nm != null ? (float)nm.ServerTime.Time : Time.time;
        }

        private void Start(ulong id)
        {
            if (!Resolve(NetworkManager.Singleton, id, out var t)) return;
            var origin = _goo.transform.Find("DistractBeacon");
            var line = origin != null
                ? new BeamLine(origin, Vector3.zero, "DistractBeamPivot", "DistractBeamSegment", Segments, true)
                : new BeamLine(_goo.transform, new Vector3(0f, 0.6f, 0f), "DistractBeamPivot", "DistractBeamSegment", Segments, true);
            string name = t.GetComponent<Turret>() != null ? "Turret" : (t.GetComponent<EnemyAI>()?.enemyType?.enemyName ?? t.name);
            var s = new Slot { Line = line, Target = t, Body = t.GetComponentInChildren<Collider>(), Name = name, Level = 1f, On = true };
            s.End = Centre(s);
            _slots[id] = s;
            if (ModLog.DebugOn) ModLog.Debug(DistractBeamRules.StartLog(name));
        }

        private static Vector3 Centre(Slot s)
        {
            if (s.Target == null) return s.End;
            return s.Body != null ? s.Body.bounds.center : s.Target.position + Vector3.up;
        }

        private void Draw(Slot s, float width, float pulse, float scale)
        {
            var pivot = s.Line.Pivot;
            Vector3 origin = pivot.position;
            if (s.Target != null) s.End = Centre(s);
            Vector3 to = s.End - origin;
            float dist = to.magnitude;
            if (dist < 0.05f) { s.Line.Hide(); return; }
            pivot.rotation = Quaternion.LookRotation(to / dist);
            if (s.On && Time.time >= s.NextCast)
            {
                s.NextCast = Time.time + DistractBeamRules.RecastSeconds;
                var round = StartOfRound.Instance;
                int mask = round != null ? round.collidersAndRoomMaskAndDefault : Physics.DefaultRaycastLayers;
                bool hit = Physics.Raycast(origin, to / dist, out var h, dist, mask, QueryTriggerInteraction.Ignore);
                s.Cut = DistractBeamRules.Length(dist, hit, hit ? h.distance : 0f);
            }
            float length = s.On && s.Cut >= 0f ? Mathf.Min(s.Cut, dist) : dist;
            bool blocked = s.On && DistractBeamRules.Blocked(dist, length);
            var c = DistractBeamRules.Cyan;
            float glow = blocked ? 0f : DistractBeamRules.GlowMeters * DistractBeamRules.WidthFactor(scale);
            s.Line.Draw(length, width, s.Level * pulse, Colors, glow, new Color(c.r, c.g, c.b, 1f) * 2f);
        }

        /// <summary>Removes every beam at once (setting off, slime gone).</summary>
        public void Off()
        {
            foreach (var kv in _slots) kv.Value.Line.Destroy();
            _slots.Clear();
        }
    }
}
