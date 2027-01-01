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
            if (_sync == null || _sync.HoldKind != HoldKind.Friendly) { _seated = false; return; }
            var host = _sync.SeatObject;
            if (host == null) { _seated = false; return; }
            var local = new Vector3(_sync.SeatX.Value, _sync.SeatY.Value, _sync.SeatZ.Value);
            int index = _sync.SeatIndex.Value;
            var world = host.transform.TransformPoint(local);
            if (index > 0)
            {
                // A stack seat: a small hop onto it, then a slow sway, and the top rider's happy hop now and then.
                float now = Time.time;
                if (!_seated) { _seated = true; _seatedAt = now; _seatFrom = transform.position; }
                float t = now - _seatedAt;
                world += host.transform.right * StackRules.Sway(index, now, NetworkObjectId);
                world.y += StackRules.HopOffset(now - _sync.StackHopAt);
                if (t < StackRules.JoinSeconds)
                {
                    float u = t / StackRules.JoinSeconds;
                    world = Vector3.Lerp(_seatFrom, world, u) + Vector3.up * StackRules.JoinArc(t);
                }
            }
            transform.position = world;
        }
    }
}
