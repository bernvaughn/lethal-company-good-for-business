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
        // Several jobs can wait for the same turret.
        private static readonly Dictionary<ulong, int> Waiters = new Dictionary<ulong, int>();
        public static bool Wanted(ulong id) => Waiters.ContainsKey(id);
        public static void ResetWaiters() => Waiters.Clear();

        private static void Drop(ulong id)
        {
            if (!Waiters.TryGetValue(id, out int n)) return;
            if (n == 1) Waiters.Remove(id);
            else Waiters[id] = n - 1;
        }

        private readonly TurretHold _hold = new TurretHold();
        private readonly Dictionary<ulong, (Turret turret, Vector3 pos)> _cand = new Dictionary<ulong, (Turret, Vector3)>();
        private readonly System.Action<string> _log;

        public TurretHoldWatch(System.Action<string> log) { _log = log; }

        /// <summary>Notes that this turret keeps a target out of reach. Logs the first time only.</summary>
        public void Note(Turret? t, Vector3 slime)
        {
            if (t == null || !t.IsSpawned) return;
            ulong id = TurretAuraDriver.IdOf(t);
            if (_cand.ContainsKey(id)) return;
            _cand[id] = (t, t.transform.position);
            Check(slime);
        }

        /// <summary>Logs the turrets that started or stopped holding. True when one was released.</summary>
        public bool Check(Vector3 slime)
        {
            if (_cand.Count == 0) return false;
            var now = new List<ulong>();
            foreach (var kv in _cand)
            {
                var t = kv.Value.turret;
                if (DangerScan.IsActive(t) && TurretAuraDriver.IdOf(t) == kv.Key) now.Add(kv.Key);
            }
            var (held, released) = _hold.Update(now);
            foreach (var id in held)
            {
                Waiters.TryGetValue(id, out int n);
                Waiters[id] = n + 1;
                _log(TurretHold.HeldLine(id, Flat(slime, _cand[id].pos)));
            }
            foreach (var id in released)
            {
                var c = _cand[id];
                Drop(id);
                bool gone = c.turret == null || !c.turret.IsSpawned || TurretAuraDriver.IdOf(c.turret) != id;
                if (!gone && TurretAuraHold.IsHeld(c.turret!)) _log(TurretHold.HeldOffLine(id));
                else
                {
                    string why = !gone ? "off" : TurretRiskSlots.WasEaten(id) ? "eaten" : "gone";
                    _log(TurretHold.ReleasedLine(id, why, Flat(slime, c.pos)));
                }
                _cand.Remove(id);
            }
            // A turret that went off before it held anything leaves no line.
            var stale = new List<ulong>();
            foreach (var kv in _cand) if (!_hold.Holds(kv.Key)) stale.Add(kv.Key);
            foreach (var id in stale) _cand.Remove(id);
            return released.Count > 0;
        }

        public void Clear()
        {
            foreach (var id in _cand.Keys) Drop(id);
            _cand.Clear();
            _hold.Clear();
        }

        private static float Flat(Vector3 a, Vector3 b) { float dx = a.x - b.x, dz = a.z - b.z; return Mathf.Sqrt(dx * dx + dz * dz); }
    }
}
