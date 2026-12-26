using System;
using GoodForBusiness.Compat;
using GoodForBusiness.Logic;
using Unity.Netcode;
using UnityEngine;

namespace GoodForBusiness.Slimes
{
    /// <summary>
    /// Host only. The Equipment Slime hops to the front of the Self Sorting Storage, then spits the item into it.
    /// Any failure drops the item beside the slime instead.
    /// </summary>
    internal sealed class StorageErrand
    {
        private enum Phase { Walking, Spitting }

        private readonly BusinessGooAI _goo;
        private readonly Item _item;
        private readonly object _unit;
        private readonly int _poolCount;
        private readonly SelectionMode _mode;
        private readonly float _start;
        private Phase _phase = Phase.Walking;
        private GrabbableObject? _flown;
        private float _finishAt;

        public Vector3 Goal { get; }

        public StorageErrand(BusinessGooAI goo, Item item, object unit, Vector3 goal, int poolCount, SelectionMode mode)
        {
            _goo = goo;
            _item = item;
            _unit = unit;
            Goal = goal;
            _poolCount = poolCount;
            _mode = mode;
            _start = Time.time;
        }

        /// <summary>Called from the slime's AI interval.</summary>
        public void Tick()
        {
            if (_goo.Errand != this) return;
            try
            {
                if (_phase == Phase.Spitting)
                {
                    if (Time.time >= _finishAt) FinishSpit();
                    return;
                }
                var round = StartOfRound.Instance;
                if (round == null) { Abort("no round"); return; }
                if (round.shipIsLeaving || round.inShipPhase) { Abort("ship is leaving"); return; }
                float elapsed = Time.time - _start;
                if (elapsed >= StorageRules.ReachTimeoutSeconds) { Abort("not reached within 20 s"); return; }
                if (_unit is UnityEngine.Object o && o == null) { Abort("no storage unit on the ship"); return; }
                if (!round.shipInnerRoomBounds || !_goo.AboardNow(round)) { Abort("slime not aboard"); return; }
                if (_goo.IsTooBig) { Abort("slime too big"); return; }
                if (_goo.Hopping) return;
                var d = SelfSortingStorage.FrontPoint(_unit) - _goo.transform.position;
                d.y = 0f;
                if (d.magnitude > EquipmentDrop.BodyRadius(_goo) + 0.6f + 0.5f) return;
                // Reached. Ask again, because the storage may have filled up on the way.
                var proto = _item.spawnPrefab.GetComponent<GrabbableObject>();
                if (!EquipmentDrop.Recheck(_goo, _unit, proto, elapsed, out var reason, out int slot)) { Abort(reason); return; }
                Spit(round, slot);
            }
            catch (Exception e)
            {
                GoodForBusinessPlugin.Log.LogWarning($"[GoodForBusiness] Storage errand problem: {e.Message}");
                Abort("error");
            }
        }

        private void Spit(StartOfRound round, int slot)
        {
            var landing = SelfSortingStorage.SlotPoint(_unit, slot);
            _flown = EquipmentDrop.SpitAt(_goo, _item, landing, true, round);
            _phase = Phase.Spitting;
            _finishAt = Time.time + SpitArc.Duration(Vector3.Distance(_goo.transform.position, landing)) + 0.3f;
            var cfg = GoodForBusinessPlugin.ModConfig;
            GoodForBusinessPlugin.Log.LogInfo($"[GoodForBusiness] Equipment Slime spat out {_item.itemName} toward the storage (pool {_poolCount}, {_mode}).");
            if (cfg.DebugLogging.Value)
                GoodForBusinessPlugin.Log.LogInfo($"[GoodForBusiness] Equipment Slime storage slot {slot} at {landing}.");
        }

        /// <summary>The arc has ended: store the item and remove the flown copy. A player who caught it keeps it.</summary>
        private void FinishSpit()
        {
            var cfg = GoodForBusinessPlugin.ModConfig;
            _goo.Errand = null;
            var item = _flown;
            _flown = null;
            if (item == null) return;
            if (item.isHeld || item.isHeldByEnemy) return;
            if (_unit is UnityEngine.Object o && o == null) { EquipmentDrop.LogFallback(cfg, "storage unit gone"); return; }
            if (!SelfSortingStorage.TryCheck(_unit, item, out int slot, out var refuse) || refuse != null || slot < 0)
            {
                EquipmentDrop.LogFallback(cfg, refuse != null ? "item refused: " + refuse : "storage full");
                return;
            }
            if (!SelfSortingStorage.Store(_unit, item))
            {
                EquipmentDrop.LogFallback(cfg, "storage store failed");
                return;
            }
            var no = item.NetworkObject;
            if (no != null && no.IsSpawned) no.Despawn(true);
        }

        /// <summary>Ends the errand. Before the spit, the item drops beside the slime. After it, the item is stored now.</summary>
        public void Abort(string reason)
        {
            if (_goo.Errand != this) return;
            if (_phase == Phase.Spitting)
            {
                FinishSpit();
                return;
            }
            _goo.Errand = null;
            var cfg = GoodForBusinessPlugin.ModConfig;
            EquipmentDrop.LogFallback(cfg, reason);
            var round = StartOfRound.Instance;
            if (round == null) return;
            try { EquipmentDrop.DropOnFloor(_goo, _item, round, cfg, _poolCount, _mode); }
            catch (Exception e) { GoodForBusinessPlugin.Log.LogWarning($"[GoodForBusiness] Equipment Slime drop failed: {e.Message}"); }
        }
    }
}
