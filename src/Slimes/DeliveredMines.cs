using System.Collections.Generic;
using GoodForBusiness.Compat;
using GoodForBusiness.Logic;
using GoodForBusiness.Patches;
using Unity.Netcode;
using UnityEngine;

namespace GoodForBusiness.Slimes
{
    /// <summary>
    /// Host only. The live landmines that the dropship delivered: spawned and not yet gone off. The facility's own mines are never
    /// listed here. The list refreshes twice a second.
    /// </summary>
    public static class DeliveredMines
    {
        private static float _at = -10f;
        private static readonly List<(Landmine mine, NetworkObject no)> Cache = new List<(Landmine, NetworkObject)>();

        public static List<(Landmine mine, NetworkObject no)> Live()
        {
            if (Time.time - _at < 0.5f) return Cache;
            _at = Time.time;
            Cache.Clear();
            if (!RandomDelivery.Loaded || DropshipOpenPatch.Delivered.Count == 0) return Cache;
            var seen = new HashSet<int>();
            void Add(Landmine? m)
            {
                if (m == null || m.hasExploded) return;
                var no = m.NetworkObject;
                if (no == null || !no.IsSpawned || !seen.Add(unchecked((int)no.NetworkObjectId))) return;
                Cache.Add((m, no));
            }
            foreach (var t in RandomDelivery.Traps(DropshipOpenPatch.Delivered)) if (t != null) Add(t.GetComponentInChildren<Landmine>());
            float r2 = PorterRules.TrapFallbackMeters * PorterRules.TrapFallbackMeters;
            foreach (var m in Object.FindObjectsOfType<Landmine>())
            {
                if (m == null) continue;
                foreach (var i in DropshipOpenPatch.Delivered)
                    if (i != null && (i.transform.position - m.transform.position).sqrMagnitude <= r2) { Add(m); break; }
            }
            return Cache;
        }

        /// <summary>The landmine has already gone off.</summary>
        public static bool IsSpent(NetworkObject? t)
        {
            var m = t != null ? t.GetComponentInChildren<Landmine>() : null;
            return m != null && m.hasExploded;
        }

        /// <summary>The keep-clear disks of the live delivered mines for a body of this radius, without <paramref name="skip"/>.</summary>
        public static List<(MineDisk disk, NetworkObject no)> Disks(float body, NetworkObject? skip)
        {
            var list = new List<(MineDisk, NetworkObject)>();
            foreach (var (m, no) in Live())
            {
                if (m == null || no == null || no == skip) continue;
                var p = m.transform.position;
                list.Add((new MineDisk(p.x, p.z, body), no));
            }
            return list;
        }
    }
}
