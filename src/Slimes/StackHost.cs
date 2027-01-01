using System.Collections.Generic;
using GoodForBusiness.Core;
using GoodForBusiness.Logic;
using UnityEngine;

namespace GoodForBusiness.Slimes
{
    /// <summary>
    /// Host only. Forms, checks and breaks the idle slime stacks. A rider is a friendly hold (holder id: this mod's GUID) on a seat on its base.
    /// Every peer draws the rider from the seat values in network state. A rider does no path planning, no hop drive and no job search:
    /// the one cost is the wake check, once per <see cref="StackRules.WakeSeconds"/> for the whole herd.
    /// </summary>
    internal static class StackHost
    {
        private sealed class Stack
        {
            public BusinessGooAI Base = null!;
            public readonly List<BusinessGooAI> Riders = new List<BusinessGooAI>(); // lowest first
            public readonly Dictionary<BusinessGooAI, float> Heights = new Dictionary<BusinessGooAI, float>();
            public Vector3 Spot;
            public float HopAt;
        }

        private static readonly Dictionary<BusinessGooAI, Stack> ByBase = new Dictionary<BusinessGooAI, Stack>();
        private static readonly Dictionary<BusinessGooAI, Stack> ByRider = new Dictionary<BusinessGooAI, Stack>();
        private static readonly List<StackCandidate> Candidates = new List<StackCandidate>();
        private static readonly List<BusinessGooAI> CandidateGoos = new List<BusinessGooAI>();
        private static readonly List<Stack> Scratch = new List<Stack>();
        private static float _nextWake;
        private static NapSignals _checkSignals;
        private static bool _haveSignals;

        /// <summary>Counted work: monster scans and body measures done for joins and seats.</summary>
        public static int MonsterScans { get; private set; }
        public static int Measures { get; private set; }
        public static void CountMeasure() => Measures++;
        public static int NappingRiders { get; private set; }

        public static int StackCount => ByBase.Count;
        public static int RiderCount => ByRider.Count;

        public static void Reset()
        {
            ByBase.Clear();
            ByRider.Clear();
            _nextWake = 0f;
            NappingRiders = 0;
        }

        public static bool IsRider(BusinessGooAI goo) => ByRider.ContainsKey(goo);
        public static bool HasRiders(BusinessGooAI goo) => ByBase.ContainsKey(goo);

        /// <summary>True when the hold on this slime is this mod's stack seat.</summary>
        public static bool IsOwnHold(SlimeNetworkSync sync) => sync.HoldKind == HoldKind.Friendly && sync.HolderId == PluginInfo.GUID;

        /// <summary>The base dozes or wakes: its riders show the nap (the network bool only, no nap of their own).</summary>
        public static void OnBaseNap(BusinessGooAI baseGoo, bool on, WakeShow show = WakeShow.None)
        {
            if (!ByBase.TryGetValue(baseGoo, out var stack)) return;
            foreach (var r in stack.Riders) SetRiderNap(r, on, show);
        }

        private static void SetRiderNap(BusinessGooAI r, bool on, WakeShow show = WakeShow.None)
        {
            var sync = r.Sync;
            if (sync == null || !sync.IsServer || !sync.IsSpawned || sync.Napping.Value == on) return;
            if (!on) sync.WakeShow.Value = (int)show; // before Napping, so one delta carries both
            sync.Napping.Value = on;
            NappingRiders += on ? 1 : -1;
            if (NappingRiders < 0) NappingRiders = 0;
        }

        // ---- Join ----

        public static bool TryJoin(BusinessGooAI self, StartOfRound round, float monster)
        {
            if (!self.IsServer || self.isEnemyDead || self.Sync == null) return false;
            var me = self.StackFactsNow(round, monster, false);
            if (!StackRules.MayRide(me)) return false;
            Candidates.Clear();
            CandidateGoos.Clear();
            var here = self.transform.position;
            foreach (var g in GooSpawner.Live)
            {
                if (g == null || g == self || g.isEnemyDead || !g.IsSpawned || g.IsStackRider) continue;
                float d = Vector3.Distance(g.transform.position, here);
                if (d > StackRules.JoinReach) continue;
                int riders = ByBase.TryGetValue(g, out var s) ? s.Riders.Count : 0;
                Candidates.Add(new StackCandidate(g.StackFactsNow(round, monster, false), riders, d));
                CandidateGoos.Add(g);
            }
            int pick = StackRules.PickBase(me, Candidates);
            if (pick < 0) return false;
            // One monster scan, for the picked base only: the candidates took the joiner's own distance.
            MonsterScans++;
            if (CandidateGoos[pick].NearestMonsterDistance() < BusinessGooAI.StackMonsterRange) return false;
            return Join(self, CandidateGoos[pick]);
        }

        private static bool Join(BusinessGooAI rider, BusinessGooAI baseGoo)
        {
            bool formed = !ByBase.TryGetValue(baseGoo, out var stack);
            if (formed) stack = new Stack { Base = baseGoo, Spot = baseGoo.transform.position, HopAt = Time.time + StackRules.NextHop(Random.value) };
            float height = rider.StackHeight();
            var slots = new List<StackSlot>();
            foreach (var r in stack!.Riders) slots.Add(new StackSlot(stack.Heights[r], r.NetworkObjectId));
            int at = StackRules.SeatFor(height, rider.NetworkObjectId, slots);
            var seat = SeatLocal(baseGoo, at, slots, height);
            if (!rider.Sync!.TryHold(HoldKind.Friendly, PluginInfo.GUID, baseGoo.gameObject, seat)) return false;
            stack.Riders.Insert(at, rider);
            stack.Heights[rider] = height;
            ByBase[baseGoo] = stack;
            ByRider[rider] = stack;
            rider.StackLease();
            Reseat(stack);
            if (baseGoo.IsNapping) SetRiderNap(rider, true);
            if (ModLog.DebugOn) ModLog.Debug($"Slime stack {(formed ? "formed" : "joined")}: {rider.Kind} slime on a {baseGoo.Kind} slime ({stack.Riders.Count} up).");
            return true;
        }

        // ---- Seats ----

        private static Vector3 SeatLocal(BusinessGooAI baseGoo, int index, List<StackSlot> slots, float newHeight)
        {
            var all = new List<StackSlot>(slots);
            all.Insert(index, new StackSlot(newHeight, 0));
            return SeatsFor(baseGoo, all)[index];
        }

        private static Vector3[] SeatsFor(BusinessGooAI baseGoo, IReadOnlyList<StackSlot> slots)
        {
            var seats = new Vector3[slots.Count];
            float scale = Mathf.Max(0.01f, baseGoo.transform.lossyScale.y);
            var shape = baseGoo.StackShape();
            float topOffset = shape.top / scale;
            if (baseGoo.IsTooBig)
            {
                // Riders sit side by side on top of a giant.
                float radius = Mathf.Max(0.1f, shape.extentX * 0.35f / scale);
                for (int i = 0; i < slots.Count; i++)
                {
                    float a = (Mathf.PI * 2f / Mathf.Max(1, slots.Count)) * i;
                    seats[i] = new Vector3(Mathf.Cos(a) * radius, topOffset, Mathf.Sin(a) * radius);
                }
                return seats;
            }
            var heights = StackRules.SeatHeights(topOffset * scale, slots);
            for (int i = 0; i < seats.Length; i++) seats[i] = new Vector3(0f, heights[i] / scale, 0f);
            return seats;
        }

        private static void Reseat(Stack stack)
        {
            var slots = new List<StackSlot>();
            foreach (var r in stack.Riders) slots.Add(new StackSlot(stack.Heights[r], r.NetworkObjectId));
            var seats = SeatsFor(stack.Base, slots);
            for (int i = 0; i < stack.Riders.Count; i++) stack.Riders[i].Sync?.SetSeat(seats[i], i + 1);
        }

        // ---- Leave ----

        public static void Leave(BusinessGooAI rider, StackLeave why) => Leave(rider, why.ToString());

        public static void Leave(BusinessGooAI rider, string why)
        {
            if (!ByRider.TryGetValue(rider, out var stack)) return;
            ByRider.Remove(rider);
            stack.Riders.Remove(rider);
            stack.Heights.Remove(rider);
            rider.StackCooldown();
            SetRiderNap(rider, false);
            var sync = rider.Sync;
            if (sync != null && sync.IsSpawned && IsOwnHold(sync))
            {
                var round = StartOfRound.Instance;
                sync.ForceRelease(round != null ? HopOffSpot(round, stack.Base, rider) : (Vector3?)null);
            }
            if (ModLog.DebugOn) ModLog.Debug($"Slime stack left ({why}): {rider.Kind} slime.");
            if (stack.Riders.Count == 0) ByBase.Remove(stack.Base);
            else Reseat(stack);
        }

        public static void DropAll(BusinessGooAI baseGoo, string why)
        {
            if (!ByBase.TryGetValue(baseGoo, out var stack)) return;
            foreach (var r in stack.Riders.ToArray()) Leave(r, why);
            ByBase.Remove(baseGoo);
        }

        /// <summary>Walkable ground on a ring round the base, clear of the ship hull and of other slimes. Falls back to the ground at the base foot.</summary>
        private static Vector3 HopOffSpot(StartOfRound round, BusinessGooAI baseGoo, BusinessGooAI rider)
        {
            var center = baseGoo.transform.position;
            float radius = Mathf.Max(1.2f, baseGoo.StackShape().extentX + 0.9f);
            float start = Random.value * Mathf.PI * 2f;
            for (int i = 0; i < 8; i++)
            {
                float a = start + i * Mathf.PI / 4f;
                var p = center + new Vector3(Mathf.Cos(a), 0f, Mathf.Sin(a)) * radius;
                if (!UnityEngine.AI.NavMesh.SamplePosition(p, out var hit, 1.5f, UnityEngine.AI.NavMesh.AllAreas)) continue;
                if (ShipHullBox.Distance(round, hit.position) < 1.5f) continue;
                if (NearSlime(hit.position, rider)) continue;
                return hit.position;
            }
            return GooSpawner.SnapToWalkable(center);
        }

        private static bool NearSlime(Vector3 p, BusinessGooAI except)
        {
            foreach (var g in GooSpawner.Live)
                if (g != null && g != except && (g.transform.position - p).sqrMagnitude < 0.64f) return true;
            return false;
        }

        // ---- Events ----

        public static void OnHit(BusinessGooAI goo)
        {
            if (IsRider(goo)) Leave(goo, StackLeave.Hurt);
            else if (HasRiders(goo)) DropAll(goo, goo.IsTooBig ? StackLeave.GiantBusy.ToString() : StackLeave.BaseMoved.ToString());
        }

        public static void OnFed(BusinessGooAI goo) { if (IsRider(goo)) Leave(goo, StackLeave.Fed); }
        public static void OnScared(BusinessGooAI goo) { if (IsRider(goo)) Leave(goo, StackLeave.Scared); else if (HasRiders(goo)) DropAll(goo, StackLeave.GiantBusy.ToString()); }

        /// <summary>The slime is gone or about to be: its riders hop off, or it leaves its stack without a ground spot.</summary>
        public static void OnDespawn(BusinessGooAI goo)
        {
            if (HasRiders(goo)) DropAll(goo, StackLeave.BaseDied.ToString());
            if (ByRider.TryGetValue(goo, out var stack))
            {
                SetRiderNap(goo, false);
                ByRider.Remove(goo);
                stack.Riders.Remove(goo);
                stack.Heights.Remove(goo);
                if (stack.Riders.Count == 0) ByBase.Remove(stack.Base); else Reseat(stack);
            }
        }

        // ---- The wake check ----

        /// <summary>Once per frame from the host tick. Does one time compare and returns until the wake interval passed.</summary>
        public static void Tick(StartOfRound round)
        {
            if (ByBase.Count == 0 || Time.time < _nextWake) return;
            _nextWake = Time.time + StackRules.WakeSeconds;
            using (FrameWatch.Time("stack wake"))
            {
                Scratch.Clear();
                foreach (var s in ByBase.Values) Scratch.Add(s);
                _haveSignals = false;
                foreach (var s in Scratch) Check(s, round);
                Scratch.Clear();
            }
        }

        private static void Check(Stack stack, StartOfRound round)
        {
            var b = stack.Base;
            if (b == null || !b.IsSpawned || b.isEnemyDead)
            {
                foreach (var r in stack.Riders.ToArray()) Leave(r, StackLeave.BaseDied.ToString());
                ByBase.Remove(stack.Base);
                return;
            }
            float monster = b.NearestMonsterDistance();
            var baseFacts = b.StackFactsNow(round, monster, false);
            bool moved = (b.transform.position - stack.Spot).sqrMagnitude > StackRules.MovedMeters * StackRules.MovedMeters;
            foreach (var r in stack.Riders.ToArray())
            {
                if (r == null || r.Sync == null || !r.Sync.IsSpawned || !IsOwnHold(r.Sync))
                {
                    // Someone else took the rider, or it was released: forget it.
                    if (r != null) { ByRider.Remove(r); stack.Riders.Remove(r); stack.Heights.Remove(r); }
                    continue;
                }
                var f = r.StackFactsNow(round, monster, true);
                f.Held = false;
                var why = StackRules.BreakReason(f, baseFacts, false, moved);
                if (why == StackLeave.None && r.StackLeaseOver)
                {
                    if (!_haveSignals) { _checkSignals = NapHost.FreshSignals(); _haveSignals = true; }
                    if (r.StackLeaseLeave(_checkSignals)) why = StackLeave.JobCheck;
                }
                if (why != StackLeave.None) Leave(r, why);
            }
            if (stack.Riders.Count == 0) { ByBase.Remove(b); return; }
            if (Time.time >= stack.HopAt && !b.IsNapping)
            {
                stack.HopAt = Time.time + StackRules.NextHop(Random.value);
                stack.Riders[stack.Riders.Count - 1].Sync?.StackHopClientRpc();
            }
            RebaseCheck(stack, round, baseFacts);
        }

        private static void RebaseCheck(Stack stack, StartOfRound round, StackFacts baseFacts)
        {
            if (baseFacts.TooBig) return;
            Candidates.Clear();
            var here = stack.Base.transform.position;
            foreach (var g in GooSpawner.Live)
            {
                if (g == null || g == stack.Base || g.isEnemyDead || !g.IsSpawned || g.IsStackRider || g.HasStackRiders) continue;
                float d = Vector3.Distance(g.transform.position, here);
                if (d > StackRules.JoinReach) continue;
                Candidates.Add(new StackCandidate(g.StackFactsNow(round, float.PositiveInfinity, false), 0, d));
            }
            if (Candidates.Count > 0 && StackRules.Rebase(baseFacts, stack.Riders.Count, Candidates))
                DropAll(stack.Base, StackLeave.BiggerBase.ToString());
        }
    }
}
