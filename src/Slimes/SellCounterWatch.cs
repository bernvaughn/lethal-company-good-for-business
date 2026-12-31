using GoodForBusiness.Core;
using UnityEngine;

namespace GoodForBusiness.Slimes
{
    /// <summary>The host fact "this item is on a sell counter or the desk is grabbing it". True on every moon. Never throws.</summary>
    internal static class SellCounterWatch
    {
        private static DepositItemsDesk[] _desks = new DepositItemsDesk[0];
        private static int _landing = -1;

        internal static bool Has(GrabbableObject g)
        {
            try
            {
                if (g == null) return false;
                if (_landing != SlimeLaunch.LandingId) { _landing = SlimeLaunch.LandingId; _desks = Object.FindObjectsOfType<DepositItemsDesk>(); }
                for (int n = 0; n < _desks.Length; n++)
                {
                    var desk = _desks[n];
                    if (desk == null) { _desks = Object.FindObjectsOfType<DepositItemsDesk>(); break; }
                }
                foreach (var desk in _desks)
                {
                    if (desk == null) continue;
                    if (desk.itemsOnCounter != null && desk.itemsOnCounter.Contains(g)) return true;
                    if (desk.deskObjectsContainer != null && g.transform.IsChildOf(desk.deskObjectsContainer.transform)) return true;
                    if (desk.triggerCollider != null && desk.triggerCollider.bounds.Contains(g.transform.position)) return true;
                }
            }
            catch (System.Exception e) { ModLog.WarnEvery("Could not check the sell counter: " + e.Message); }
            return false;
        }
    }
}
