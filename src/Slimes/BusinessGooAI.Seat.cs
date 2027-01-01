using System.Collections.Generic;
using GoodForBusiness.Logic;
using Unity.Netcode;
using UnityEngine;

namespace GoodForBusiness.Slimes
{
    /// <summary>
    /// A grown slime in a friendly hold may ride on a seat: a point in the space of a host NetworkObject.
    /// Every peer reads the host object and the point from network state, so the rider is drawn at the seat on every player's game.
    /// This is the one shared "attached to a host" piece. The ship chain and the Distraction mouth hold keep their own code.
    /// </summary>
    public partial class BusinessGooAI
    {
        private bool _seated;
        private float _seatedAt;
        private Vector3 _seatFrom;

        /// <summary>Every peer, from LateUpdate. Pins the rider to its seat. Nothing happens when there is no seat.</summary>
        private void SeatDrive()
        {
            if (_sync == null || _sync.HoldKind != HoldKind.Friendly) { _seated = false; SeatTableClear(); return; }
            var host = _sync.SeatObject;
            if (host == null) { _seated = false; SeatTableClear(); return; }
            var local = new Vector3(_sync.SeatX.Value, _sync.SeatY.Value, _sync.SeatZ.Value);
            int index = _sync.SeatIndex.Value;
            var world = host.transform.TransformPoint(local);
            if (index > 0)
            {
                world = StackColumnWorld(host, index, world);
                // A stack seat: a small hop onto it, then a slow sway, and the top rider's happy hop now and then.
                float now = Time.time;
                if (!_seated) { _seated = true; _seatedAt = now; _seatFrom = transform.position; }
                float t = now - _seatedAt;
                world += host.transform.right * StackRules.Sway(index, now, NetworkObjectId);
                world.y += StackRules.HopOffset(now - _sync.StackHopAt, _sync.SeatRoom.Value);
                if (t < StackRules.JoinSeconds)
                {
                    float u = t / StackRules.JoinSeconds;
                    world = Vector3.Lerp(_seatFrom, world, u) + Vector3.up * StackRules.JoinArc(t, _sync.SeatRoom.Value);
                }
            }
            transform.position = world;
        }

        // ---- The column table: every peer knows the riders of a stack by seat host and seat index ----

        private static readonly Dictionary<ulong, BusinessGooAI?[]> SeatTable = new Dictionary<ulong, BusinessGooAI?[]>();
        private ulong _seatTableHost;
        private int _seatTableIndex;

        internal static void ClearSeatTable() => SeatTable.Clear();

        /// <summary>A rider writes its own slot each frame; a slot it left is cleared.</summary>
        private void SeatTableSet(ulong hostId, int index)
        {
            if (_seatTableHost != 0UL && (_seatTableHost != hostId || _seatTableIndex != index)) SeatTableClear();
            if (!SeatTable.TryGetValue(hostId, out var row)) SeatTable[hostId] = row = new BusinessGooAI?[StackRules.MaxStack];
            if (index >= 0 && index < row.Length) row[index] = this;
            _seatTableHost = hostId; _seatTableIndex = index;
        }

        internal void SeatTableClear()
        {
            if (_seatTableHost != 0UL && SeatTable.TryGetValue(_seatTableHost, out var row) && _seatTableIndex >= 0 && _seatTableIndex < row.Length && row[_seatTableIndex] == this)
                row[_seatTableIndex] = null;
            _seatTableHost = 0UL;
        }

        /// <summary>
        /// World point of the seat of a stack rider: the base feet, plus the live seat top of each slime below, minus the sink of each
        /// slime above it. Not read from the transform of the slime below (it carries the join arc, the sway and the hop).
        /// Falls back to the network seat height when a level is missing.
        /// </summary>
        private Vector3 StackColumnWorld(NetworkObject host, int index, Vector3 fallback)
        {
            ulong hostId = host.NetworkObjectId;
            SeatTableSet(hostId, index);
            var baseGoo = host.GetComponent<BusinessGooAI>();
            if (baseGoo == null || !SeatTable.TryGetValue(hostId, out var row)) return fallback;
            float y = 0f;
            for (int level = 0; level < index; level++)
            {
                BusinessGooAI? below = level == 0 ? baseGoo : row[level];
                if (below == null || level > 0 && !ValidRider(below, hostId, level)) return fallback;
                var above = level + 1 == index ? this : row[level + 1];
                if (above == null || level + 1 < index && !ValidRider(above, hostId, level + 1)) return fallback;
                y += below.StackSeatTopLive() - StackRules.Sink * above.StackHeight();
            }
            return host.transform.position + host.transform.up * y; // the base's own up: a moving or tilting ship cannot shear the rider off it
        }

        private static bool ValidRider(BusinessGooAI g, ulong hostId, int index) =>
            g != null && g.IsSpawned && g._sync != null && g._sync.SeatHostId.Value == hostId && g._sync.SeatIndex.Value == index;
    }
}
