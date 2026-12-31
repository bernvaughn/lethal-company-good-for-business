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
        /// <summary>Every peer, from LateUpdate. Pins the rider to its seat. Nothing happens when there is no seat.</summary>
        private void SeatDrive()
        {
            if (_sync == null || _sync.HoldKind != HoldKind.Friendly) return;
            var host = _sync.SeatObject;
            if (host == null) return;
            transform.position = host.transform.TransformPoint(new Vector3(_sync.SeatX.Value, _sync.SeatY.Value, _sync.SeatZ.Value));
        }
    }
}
