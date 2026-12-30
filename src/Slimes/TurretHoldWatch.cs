using System.Collections.Generic;
using GoodForBusiness.Logic;
using UnityEngine;

namespace GoodForBusiness.Slimes
{
    /// <summary>
    /// One slime's view of the turrets that hold its targets back. It logs one debug line when a turret starts to hold
    /// and one when it lets go (off, gone or eaten). The rules are in <see cref="TurretHold"/>.
    /// </summary>
    internal sealed class TurretHoldWatch
    {
        private readonly TurretHold _hold = new TurretHold();
        private readonly Dictionary<int, (Turret turret, Vector3 pos, int eatGen)> _cand = new Dictionary<int, (Turret, Vector3, int)>();
        private readonly System.Action<string> _log;

        public TurretHoldWatch(System.Action<string> log) { _log = log; }

        /// <summary>Notes that this turret keeps a target out of reach. Logs the first time only.</summary>
        public void Note(Turret? t, Vector3 slime)
        {
            if (t == null) return;
            int id = t.GetInstanceID();
            if (_cand.ContainsKey(id)) return;
            _cand[id] = (t, t.transform.position, TurretRiskSlots.EatenGeneration);
            Check(slime);
        }

        /// <summary>Logs the turrets that started or stopped holding. True when one was released.</summary>
        public bool Check(Vector3 slime)
        {
            if (_cand.Count == 0) return false;
            var now = new List<int>();
            foreach (var kv in _cand) if (DangerScan.IsActive(kv.Value.turret)) now.Add(kv.Key);
            var (held, released) = _hold.Update(now);
            foreach (var id in held) _log(TurretHold.HeldLine(id, Flat(slime, _cand[id].pos)));
            foreach (var id in released)
            {
                var c = _cand[id];
                string why = TurretRiskSlots.EatenGeneration != c.eatGen ? "eaten" : c.turret == null ? "gone" : "off";
                _log(TurretHold.ReleasedLine(id, why, Flat(slime, c.pos)));
                _cand.Remove(id);
            }
            // A turret that went off before it held anything leaves no line.
            var stale = new List<int>();
            foreach (var kv in _cand) if (!_hold.Holds(kv.Key)) stale.Add(kv.Key);
            foreach (var id in stale) _cand.Remove(id);
            return released.Count > 0;
        }

        public void Clear() { _cand.Clear(); _hold.Clear(); }

        private static float Flat(Vector3 a, Vector3 b) { float dx = a.x - b.x, dz = a.z - b.z; return Mathf.Sqrt(dx * dx + dz * dz); }
    }
}
