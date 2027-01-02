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
            public StackPlace Place;
            public Vector3 LocalSpot;   // ship stack: ship-local spot, so the ship can move under it
            public float Headroom = StackRules.OpenRoom;
            public float Top;
            public int KeepVersion;
            public bool Ship => Place == StackPlace.Ship;
        }

        private static readonly Dictionary<BusinessGooAI, Stack> ByBase = new Dictionary<BusinessGooAI, Stack>();
        private static readonly Dictionary<BusinessGooAI, Stack> ByRider = new Dictionary<BusinessGooAI, Stack>();
        private static readonly List<StackCandidate> Candidates = new List<StackCandidate>();
        private static readonly List<BusinessGooAI> CandidateGoos = new List<BusinessGooAI>();
        private static readonly List<Stack> Scratch = new List<Stack>();
        private static float _nextWake;
        private static NapSignals _checkSignals;
        private static bool _haveSignals;
        private static bool _wasLanded;

        /// <summary>Counted work: monster scans done for joins.</summary>
        public static int MonsterScans { get; private set; }
        /// <summary>Rider job probes run (each is one AI interval). Counted for the benchmark.</summary>
        public static int Probes { get; private set; }
        public static int NappingRiders { get; private set; }

        /// <summary>Counted work: joins made on the ship, and stacks that formed there.</summary>
        public static int ShipJoins { get; private set; }
        public static int ShipFormed { get; private set; }

        /// <summary>Counted work: join tries made just before a nap, and ship join refusals by reason.</summary>
        public static int NapJoinTries { get; private set; }
        private static readonly int[] Refusals = new int[System.Enum.GetValues(typeof(StackRules.ShipJoinRefusal)).Length];

        private static void Refuse(StackRules.ShipJoinRefusal why, string detail = "")
        {
            Refusals[(int)why]++;
            if (!ModLog.DebugOn) return;
            ModLog.DebugRepeat("stack|refused|" + why, StackRules.RefusalLine(why, Refusals[(int)why], RefusalText(), detail, InviteText()), 30f);
        }

        // ---- The invite: a napping host asks a neighbour onto its head ----

        private static readonly StackInviteQueue Invites = new StackInviteQueue();
        private static readonly Dictionary<ulong, BusinessGooAI> InviteHosts = new Dictionary<ulong, BusinessGooAI>();
        private static readonly List<ulong> DueIds = new List<ulong>();
        private static readonly List<(BusinessGooAI goo, float d)> Guests = new List<(BusinessGooAI, float)>();
        private static readonly int[] InviteRefused = new int[System.Enum.GetValues(typeof(StackRules.InviteRefusal)).Length];
        private static readonly Dictionary<string, int> BlockedPlaces = new Dictionary<string, int>();

        /// <summary>Counted work: invite tries (one per due host), joins they made, and invites run in the latest frame (the benchmark reads the peak).</summary>
        public static int InvitesSent { get; private set; }
        public static int InvitesAccepted { get; private set; }
        public static int InvitesThisFrame { get; private set; }
        public static int InvitesPeakPerFrame { get; private set; }
        private static int _inviteFrame = -1;

        /// <summary>A host that starts a nap asks for a rider at once, then again on a slow timer.</summary>
        public static void EnrollInvite(BusinessGooAI host)
        {
            if (!host.IsServer || host.isEnemyDead) return;
            Invites.Enroll(host.NetworkObjectId, Time.time);
            InviteHosts[host.NetworkObjectId] = host;
        }

        public static void RemoveInvite(BusinessGooAI host)
        {
            Invites.Remove(host.NetworkObjectId);
            InviteHosts.Remove(host.NetworkObjectId);
        }

        private static void CountInvite(StackRules.InviteRefusal why, string place = "")
        {
            InviteRefused[(int)why]++;
            if (place.Length > 0) { BlockedPlaces.TryGetValue(place, out int n); BlockedPlaces[place] = n + 1; }
            if (ModLog.DebugOn)
                ModLog.DebugRepeat("stack|invite|" + why, "Slime stack invite (" + why + (place.Length > 0 ? ": " + place : "") + "): " + InviteText() + ".", 30f);
        }

        /// <summary>"invites sent 9, accepted 3, refused Busy 4, HostBlocked 2 [Station:Terminal 2]".</summary>
        public static string InviteText()
        {
            var list = new List<(int, int)>();
            for (int i = 1; i < InviteRefused.Length; i++) if (InviteRefused[i] > 0) list.Add((InviteRefused[i], i));
            list.Sort((a, b) => b.Item1 != a.Item1 ? b.Item1.CompareTo(a.Item1) : a.Item2.CompareTo(b.Item2));
            var sb = new System.Text.StringBuilder();
            foreach (var (n, i) in list) sb.Append(sb.Length > 0 ? ", " : "").Append((StackRules.InviteRefusal)i).Append(' ').Append(n);
            if (BlockedPlaces.Count > 0)
            {
                var places = new List<KeyValuePair<string, int>>(BlockedPlaces);
                places.Sort((a, b) => b.Value != a.Value ? b.Value.CompareTo(a.Value) : string.CompareOrdinal(a.Key, b.Key));
                sb.Append(" [");
                for (int i = 0; i < places.Count && i < 5; i++) sb.Append(i > 0 ? ", " : "").Append(places[i].Key).Append(' ').Append(places[i].Value);
                sb.Append(']');
            }
            return StackRules.InviteText(InvitesSent, InvitesAccepted, sb.ToString());
        }

        /// <summary>
        /// Up to <see cref="StackRules.InvitesPerFrame"/> due napping hosts each look for the nearest slime that may ride them and send it onto their head.
        /// Each host retries in 15 to 30 s. A host that woke, despawned or became a rider leaves the queue.
        /// </summary>
        private static void InviteTick(StartOfRound round)
        {
            if (Invites.Count == 0) return;
            if (_inviteFrame != Time.frameCount) { _inviteFrame = Time.frameCount; InvitesThisFrame = 0; }
            Invites.TakeDue(Time.time, StackRules.InvitesPerFrame, DueIds);
            foreach (var id in DueIds)
            {
                if (!InviteHosts.TryGetValue(id, out var host) || host == null || !host.IsSpawned || host.isEnemyDead || !host.IsNapping)
                {
                    Invites.Remove(id); InviteHosts.Remove(id);
                    continue;
                }
                InvitesThisFrame++;
                if (InvitesThisFrame > InvitesPeakPerFrame) InvitesPeakPerFrame = InvitesThisFrame;
                using (FrameWatch.Time("stack invite")) InviteFrom(host, round);
                Invites.Requeue(id, Time.time, Random.value);
            }
            DueIds.Clear();
        }

        private static void InviteFrom(BusinessGooAI host, StartOfRound round)
        {
            if (IsRider(host)) return;
            InvitesSent++;
            var hf = host.StackFactsNow(round, float.PositiveInfinity, false);
            hf.Resting = true; // it naps
            var place = hf.InRoom ? StackPlace.Ship : StackPlace.Surface;
            var hostPos = host.transform.position;
            int riders = ByBase.TryGetValue(host, out var hs) ? hs.Riders.Count : 0;
            if (place == StackPlace.Ship)
            {
                if (round.elevatorTransform == null || !ShipWalkMap.Ready || !ShipStackSpots.Ready) { CountInvite(StackRules.InviteRefusal.HostNotBase); return; }
                if (riders == 0 && ShipStackSpots.Blocked(round, hostPos, host.BodyRadiusPublic))
                {
                    CountInvite(StackRules.InviteRefusal.HostBlocked, ShipStackSpots.BlockedWhy(round, hostPos, host.BodyRadiusPublic));
                    return;
                }
            }
            if (!StackRules.MayBeBase(hf, riders, place))
            {
                CountInvite(riders >= StackRules.RiderCap(hf.TooBig) ? StackRules.InviteRefusal.Full : StackRules.InviteRefusal.HostNotBase);
                return;
            }
            float reach = place == StackPlace.Ship ? StackRules.ShipJoinReach : StackRules.JoinReach;
            Guests.Clear();
            foreach (var g in GooSpawner.Live)
            {
                if (g == null || g == host || g.isEnemyDead || !g.IsSpawned || g.IsStackRider || g.HasStackRiders) continue;
                var gp = g.transform.position;
                if (FloorJump.OtherFloor(hostPos.y, gp.y)) continue;
                float d = Vector3.Distance(gp, hostPos);
                if (d <= reach) Guests.Add((g, d));
            }
            if (Guests.Count == 0) return;
            Guests.Sort((a, b) => a.d.CompareTo(b.d));
            MonsterScans++;
            float monster = host.NearestMonsterDistance();
            if (monster < BusinessGooAI.StackMonsterRange) { CountInvite(StackRules.InviteRefusal.Monster); return; }
            for (int i = 0; i < Guests.Count && i < StackRules.InviteTries; i++)
            {
                var (g, d) = Guests[i];
                var gf = g.InviteFactsNow(round, monster);
                var why = StackRules.InviteCheck(hf, riders, gf, d, false, place);
                if (why != StackRules.InviteRefusal.None)
                {
                    CountInvite(why);
                    if (why == StackRules.InviteRefusal.HostNotBase || why == StackRules.InviteRefusal.Full) return;
                    continue;
                }
                float headroom;
                if (place == StackPlace.Ship)
                {
                    if (!ShipFits(host, g, round, out headroom, out _, out bool blocked))
                    {
                        CountInvite(blocked ? StackRules.InviteRefusal.HostBlocked : StackRules.InviteRefusal.TooLow);
                        continue;
                    }
                }
                else
                {
                    headroom = SurfaceHeadroomFor(host, round);
                    if (!StackRules.FitsUnder(headroom, TopWith(host, g))) { CountInvite(StackRules.InviteRefusal.TooLow); continue; }
                }
                if (Join(g, host, place == StackPlace.Ship ? round : null, headroom)) { InvitesAccepted++; return; }
                CountInvite(StackRules.InviteRefusal.HoldRefused);
            }
        }

        /// <summary>Refusal counts, most frequent first: "TooLow 12, Blocked 7".</summary>
        public static string RefusalText()
        {
            var list = new List<(int, int)>();
            for (int i = 1; i < Refusals.Length; i++) if (Refusals[i] > 0) list.Add((Refusals[i], i));
            list.Sort((a, b) => b.Item1 != a.Item1 ? b.Item1.CompareTo(a.Item1) : a.Item2.CompareTo(b.Item2));
            var sb = new System.Text.StringBuilder();
            foreach (var (n, i) in list) sb.Append(sb.Length > 0 ? ", " : "").Append((StackRules.ShipJoinRefusal)i).Append(' ').Append(n);
            return sb.Length > 0 ? sb.ToString() : "none";
        }

        public static int RefusalTotal { get { int n = 0; for (int i = 1; i < Refusals.Length; i++) n += Refusals[i]; return n; } }

        /// <summary>The Frame window field.</summary>
        public static string SummaryText() => $"ship stacks {ShipStackCount}, joins {ShipJoins}, refused {RefusalText()}, invites {InvitesSent}/{InvitesAccepted}";

        public static int ShipStackCount { get { int n = 0; foreach (var s in ByBase.Values) if (s.Ship) n++; return n; } }

        public static int StackCount => ByBase.Count;
        public static int RiderCount => ByRider.Count;

        public static void Reset()
        {
            // Leaving the save: the whole table goes at once, so no per-rider leave line.
            ByBase.Clear();
            ByRider.Clear();
            BusinessGooAI.ClearSeatTable();
            _nextWake = 0f;
            NappingRiders = 0;
            _wasLanded = false;
            ShipStackSpots.Reset();
            System.Array.Clear(Refusals, 0, Refusals.Length);
            System.Array.Clear(InviteRefused, 0, InviteRefused.Length);
            BlockedPlaces.Clear();
            Invites.Clear();
            InviteHosts.Clear();
            InvitesSent = 0; InvitesAccepted = 0; InvitesThisFrame = 0; InvitesPeakPerFrame = 0; _inviteFrame = -1;
            NapJoinTries = 0;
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

        public static bool TryJoin(BusinessGooAI self, StartOfRound round, float monster, bool fromDrive = false)
        {
            if (!self.IsServer || self.isEnemyDead || self.Sync == null) return false;
            var me = self.StackFactsNow(round, monster, false);
            if (fromDrive) me.Resting = true; // the drive asks for a destination: the slime is between rests
            if (me.InRoom) return TryJoinShip(self, me, round, monster);
            if (me.Aboard && !me.ShipLanded && !me.InFacility) { Refuse(StackRules.ShipJoinRefusal.NotInRoom); return false; } // aboard, not on the deck: no surface stack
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
            var pickedBase = CandidateGoos[pick];
            float headroom = SurfaceHeadroomFor(pickedBase, round);
            if (!StackRules.FitsUnder(headroom, TopWith(pickedBase, self))) return false;
            return Join(self, pickedBase, null, headroom);
        }

        /// <summary>Casts up from a surface base, for the counters and the benchmark.</summary>
        public static int SurfaceHeadroomCasts { get; private set; }
        private static readonly Dictionary<(ulong, int, int, int), float> SurfaceCache = new Dictionary<(ulong, int, int, int), float>();
        private const int SurfaceCacheMax = 256;

        /// <summary>Clear metres above a surface base. A live stack keeps the value it formed with; else one cast up, cached per base and spot (0.1 m).</summary>
        private static float SurfaceHeadroomFor(BusinessGooAI baseGoo, StartOfRound round)
        {
            if (ByBase.TryGetValue(baseGoo, out var st)) return st.Headroom;
            var foot = baseGoo.transform.position;
            var key = (baseGoo.NetworkObjectId, Mathf.RoundToInt(foot.x * 10f), Mathf.RoundToInt(foot.y * 10f), Mathf.RoundToInt(foot.z * 10f));
            if (SurfaceCache.TryGetValue(key, out float cached)) return cached;
            SurfaceHeadroomCasts++;
            float r = Mathf.Max(0.1f, baseGoo.BodyRadiusPublic * 0.9f);
            var origin = foot + Vector3.up * (0.3f + r);
            bool hit = Physics.SphereCast(origin, r, Vector3.up, out var h, StackRules.SurfaceCastMeters, round.collidersAndRoomMaskAndDefault, QueryTriggerInteraction.Ignore);
            float head = StackRules.SurfaceHeadroom(hit, hit ? h.point.y : 0f, foot.y);
            if (SurfaceCache.Count >= SurfaceCacheMax) SurfaceCache.Clear();
            SurfaceCache[key] = head;
            return head;
        }

        /// <summary>Top of the stack of this base with the newcomer seated, by size.</summary>
        private static float TopWith(BusinessGooAI baseGoo, BusinessGooAI newcomer)
        {
            var slots = new List<StackSlot>();
            if (ByBase.TryGetValue(baseGoo, out var st)) foreach (var r in st.Riders) slots.Add(new StackSlot(st.Heights[r], r.NetworkObjectId));
            return ShipTop(baseGoo.StackHeight(), StackRules.Insert(slots, new StackSlot(newcomer.StackHeight(), newcomer.NetworkObjectId)));
        }

        /// <summary>
        /// A grown slime inside the ship looks for a larger grown slime in reach on the same floor. The base spot must be clear of stations
        /// and walkways, and the stack with the newcomer must fit under the measured ceiling. At most two bases are tried; a base
        /// spot is measured once (cached).
        /// </summary>
        private static bool TryJoinShip(BusinessGooAI self, in StackFacts me, StartOfRound round, float monster)
        {
            var own = StackRules.ShipRefusal(me, ShipWalkMap.Ready && ShipStackSpots.Ready);
            if (own != StackRules.ShipJoinRefusal.None) { Refuse(own, own == StackRules.ShipJoinRefusal.NotIdle ? StackRules.NotIdleTerm(me) ?? "" : ""); return false; }
            if (round.elevatorTransform == null) { Refuse(StackRules.ShipJoinRefusal.NotInRoom); return false; }
            Candidates.Clear();
            CandidateGoos.Clear();
            var here = self.transform.position;
            var lastWhy = StackRules.ShipJoinRefusal.NoBase;
            var lastSpot = Vector3.zero;
            float lastHead = 0f;
            foreach (var g in GooSpawner.Live)
            {
                if (g == null || g == self || g.isEnemyDead || !g.IsSpawned || g.IsStackRider) continue;
                var gp = g.transform.position;
                if (FloorJump.OtherFloor(here.y, gp.y)) continue;
                float d = Vector3.Distance(gp, here);
                if (d > StackRules.ShipJoinReach) continue;
                int riders = 0;
                if (ByBase.TryGetValue(g, out var s))
                {
                    // A known stack is judged from its cached headroom: no physics, and a full stack never takes a pick.
                    if (!s.Ship || !StackFitsNewcomer(s, self)) continue;
                    riders = s.Riders.Count;
                }
                else
                {
                    // A spot known to be blocked or too low is dropped here: no physics, and the next base gets its turn.
                    ShipStackSpots.TryCached(round, gp, g.BodyRadiusPublic, out bool knownBlocked, out bool hasHead, out float knownHead);
                    if (knownBlocked) { lastWhy = StackRules.ShipJoinRefusal.Blocked; lastSpot = gp; continue; }
                    if (hasHead && !StackRules.FitsUnder(knownHead, ShipTopWith(g, self))) { lastWhy = StackRules.ShipJoinRefusal.TooLow; lastSpot = gp; lastHead = knownHead; continue; }
                }
                Candidates.Add(new StackCandidate(g.StackFactsNow(round, monster, false), riders, d));
                CandidateGoos.Add(g);
            }
            for (int attempt = 0; attempt < 2; attempt++)
            {
                int pick = StackRules.PickBase(me, Candidates, StackPlace.Ship);
                if (pick < 0) { RefuseShip(round, lastWhy, lastSpot, lastHead); return false; }
                var baseGoo = CandidateGoos[pick];
                var bad = Candidates[pick].Facts;
                bad.Dead = true; // out of the next pick
                Candidates[pick] = new StackCandidate(bad, Candidates[pick].Riders, Candidates[pick].Distance);
                if (!ShipFits(baseGoo, self, round, out float headroom, out float top, out bool blocked))
                {
                    lastWhy = blocked ? StackRules.ShipJoinRefusal.Blocked : StackRules.ShipJoinRefusal.TooLow;
                    lastSpot = baseGoo.transform.position; lastHead = headroom;
                    continue;
                }
                MonsterScans++;
                if (baseGoo.NearestMonsterDistance() < BusinessGooAI.StackMonsterRange) { Refuse(StackRules.ShipJoinRefusal.Monster); return false; }
                if (Join(self, baseGoo, round, headroom)) return true;
                Refuse(StackRules.ShipJoinRefusal.HoldRefused);
                return false;
            }
            RefuseShip(round, lastWhy, lastSpot, lastHead);
            return false;
        }

        private static void RefuseShip(StartOfRound round, StackRules.ShipJoinRefusal why, Vector3 spot, float head)
        {
            string detail = "";
            var ci = System.Globalization.CultureInfo.InvariantCulture;
            if (why == StackRules.ShipJoinRefusal.TooLow) detail = "headroom " + head.ToString("0.00", ci) + " m, " + ShipStackSpots.HeadroomSource(round, spot);
            else if (why == StackRules.ShipJoinRefusal.Blocked && round.elevatorTransform != null)
            {
                var l = round.elevatorTransform.InverseTransformPoint(spot);
                detail = "ship-local " + l.x.ToString("0.0", ci) + ", " + l.z.ToString("0.0", ci);
            }
            Refuse(why, detail);
        }

        private static float ShipTopWith(BusinessGooAI baseGoo, BusinessGooAI newcomer)
        {
            var slots = new List<StackSlot>();
            var all = StackRules.Insert(slots, new StackSlot(newcomer.StackHeight(), newcomer.NetworkObjectId));
            return ShipTop(baseGoo.StackHeight(), all);
        }

        /// <summary>One join try just before a nap starts. Counted.</summary>
        public static bool TryJoinBeforeNap(BusinessGooAI self, StartOfRound round)
        {
            NapJoinTries++;
            return TryJoin(self, round, float.PositiveInfinity, true);
        }

        /// <summary>The base spot is clear of keep-clear places and the stack with this newcomer fits under the ceiling.</summary>
        private static bool ShipFits(BusinessGooAI baseGoo, BusinessGooAI newcomer, StartOfRound round, out float headroom, out float top, out bool blocked)
        {
            headroom = StackRules.OpenRoom; top = 0f; blocked = false;
            var foot = baseGoo.transform.position;
            float radius = baseGoo.BodyRadiusPublic;
            bool has = ByBase.TryGetValue(baseGoo, out var stack);
            if (!has && ShipStackSpots.Blocked(round, foot, radius)) { blocked = true; return false; }
            headroom = has && stack!.Ship ? stack.Headroom : ShipStackSpots.Headroom(round, foot, radius);
            var slots = new List<StackSlot>();
            if (has) foreach (var r in stack!.Riders) slots.Add(new StackSlot(stack.Heights[r], r.NetworkObjectId));
            float h = newcomer.StackHeight();
            var all = StackRules.Insert(slots, new StackSlot(h, newcomer.NetworkObjectId));
            top = ShipTop(baseGoo.StackHeight(), all);
            return StackRules.FitsUnder(headroom, top);
        }

        private static bool StackFitsNewcomer(Stack stack, BusinessGooAI newcomer)
        {
            var slots = new List<StackSlot>();
            foreach (var r in stack.Riders) slots.Add(new StackSlot(stack.Heights[r], r.NetworkObjectId));
            var all = StackRules.Insert(slots, new StackSlot(newcomer.StackHeight(), newcomer.NetworkObjectId));
            return StackRules.FitsUnder(stack.Headroom, ShipTop(stack.Base.StackHeight(), all));
        }

        private static float ShipTop(float baseSeatTop, IReadOnlyList<StackSlot> slots)
        {
            var seats = StackRules.SeatHeights(baseSeatTop, slots);
            return StackRules.StackTop(baseSeatTop, seats, slots.Count == 0 ? baseSeatTop : slots[slots.Count - 1].Size);
        }

        private static bool Join(BusinessGooAI rider, BusinessGooAI baseGoo, StartOfRound? shipRound, float headroom)
        {
            bool formed = !ByBase.TryGetValue(baseGoo, out var stack);
            if (formed)
            {
                stack = new Stack { Base = baseGoo, Spot = baseGoo.transform.position, HopAt = Time.time + StackRules.NextHop(Random.value), Headroom = headroom };
                if (shipRound != null)
                {
                    stack.Place = StackPlace.Ship;
                    stack.LocalSpot = shipRound.elevatorTransform.InverseTransformPoint(baseGoo.transform.position);
                    stack.KeepVersion = ShipStackSpots.Version;
                }
            }
            float height = rider.StackHeight();
            var slots = new List<StackSlot>();
            foreach (var r in stack!.Riders) slots.Add(new StackSlot(stack.Heights[r], r.NetworkObjectId));
            int at = StackRules.SeatFor(height, rider.NetworkObjectId, slots);
            var seat = SeatLocal(baseGoo, at, slots, height);
            // A napping guest keeps napping on the seat: its own nap ends first with no wake (the hold would wake it with a show).
            bool wasNapping = rider.IsNapping;
            if (wasNapping) rider.NapHandToSeat();
            if (!rider.Sync!.TryHold(HoldKind.Friendly, PluginInfo.GUID, baseGoo.gameObject, seat))
            {
                if (wasNapping && rider.Sync.IsServer && rider.Sync.IsSpawned) rider.Sync.Napping.Value = false; // the nap is lost: it stands awake
                return false;
            }
            stack.Riders.Insert(at, rider);
            stack.Heights[rider] = height;
            ByBase[baseGoo] = stack;
            ByRider[rider] = stack;
            rider.StackLease();
            if (stack.Ship) IdleSpotHost.Release(rider.NetworkObjectId); // the rider gives its floor claim back
            Reseat(stack);
            if (wasNapping)
            {
                NappingRiders++; // the bool was already true: SetRiderNap would skip it
                if (!baseGoo.IsNapping) SetRiderNap(rider, false);
            }
            else if (baseGoo.IsNapping) SetRiderNap(rider, true);
            if (stack.Ship)
            {
                ShipJoins++;
                if (formed) ShipFormed++;
                if (ModLog.DebugOn)
                    ModLog.Debug(StackRules.FormLine(formed ? "formed" : "joined", rider.Kind.ToString(), baseGoo.Kind.ToString(), stack.Riders.Count,
                        stack.LocalSpot.x, stack.LocalSpot.y, stack.LocalSpot.z, stack.Top, stack.Headroom));
            }
            else if (ModLog.DebugOn)
                ModLog.Debug($"Slime stack {(formed ? "formed" : "joined")}: {rider.Kind} slime on a {baseGoo.Kind} slime ({stack.Riders.Count} up), top "
                    + stack.Top.ToString("0.00", System.Globalization.CultureInfo.InvariantCulture)
                    + (stack.Headroom >= StackRules.OpenRoom ? " m, open sky." : " m under " + stack.Headroom.ToString("0.00", System.Globalization.CultureInfo.InvariantCulture) + " m."));
            return true;
        }

        // ---- Seats ----

        private static Vector3 SeatLocal(BusinessGooAI baseGoo, int index, List<StackSlot> slots, float newHeight)
        {
            var all = new List<StackSlot>(slots);
            all.Insert(index, new StackSlot(newHeight, 0));
            return SeatsFor(baseGoo, all)[index];
        }

        /// <summary>One column: every seat is on the base axis. Heights come from the neutral (awake) seat tops; each peer then follows the live pose.</summary>
        private static Vector3[] SeatsFor(BusinessGooAI baseGoo, IReadOnlyList<StackSlot> slots)
        {
            float scale = Mathf.Max(0.01f, baseGoo.transform.lossyScale.y);
            var heights = StackRules.SeatHeights(baseGoo.StackHeight(), slots);
            var seats = new Vector3[slots.Count];
            for (int i = 0; i < seats.Length; i++) seats[i] = new Vector3(0f, heights[i] / scale, 0f);
            return seats;
        }

        private static void Reseat(Stack stack)
        {
            var slots = new List<StackSlot>();
            foreach (var r in stack.Riders) slots.Add(new StackSlot(stack.Heights[r], r.NetworkObjectId));
            var seats = SeatsFor(stack.Base, slots);
            stack.Top = ShipTop(stack.Base.StackHeight(), slots);
            float room = StackRules.HopRoom(stack.Headroom, stack.Top, StackRules.OpenRoom);
            for (int i = 0; i < stack.Riders.Count; i++) stack.Riders[i].Sync?.SetSeat(seats[i], i + 1, room);
            if (ModLog.DebugOn && stack.Riders.Count > 0)
            {
                var b = stack.Base;
                float scale = Mathf.Max(0.01f, b.transform.lossyScale.y);
                var ys = new float[seats.Length];
                for (int i = 0; i < ys.Length; i++) ys[i] = seats[i].y * scale;
                ModLog.Debug(StackRules.SeatLine(b.Kind.ToString(), b.SizeStage.Value, b.IsTooBig, b.IsNapping, b.StackHeight(), b.StackSeatTopLive(), ys));
            }
        }

        // ---- Leave ----

        public static void Leave(BusinessGooAI rider, StackLeave why) => Leave(rider, why.ToString());

        public static void Leave(BusinessGooAI rider, string why)
        {
            if (!ByRider.TryGetValue(rider, out var stack)) return;
            RemoveRider(rider, stack, why);
            rider.StackCooldown();
            var sync = rider.Sync;
            if (sync != null && sync.IsSpawned && IsOwnHold(sync))
            {
                var round = StartOfRound.Instance;
                sync.ForceRelease(round != null ? HopOffSpot(round, stack.Base, rider) : (Vector3?)null);
            }
            FinishLeave(stack);
        }

        /// <summary>The one place a rider leaves the maps. It clears the nap and always writes the leave line.</summary>
        private static void RemoveRider(BusinessGooAI rider, Stack stack, string why)
        {
            ByRider.Remove(rider);
            stack.Riders.Remove(rider);
            stack.Heights.Remove(rider);
            SetRiderNap(rider, false);
            if (ModLog.DebugOn) ModLog.Debug($"Slime stack left{(stack.Ship ? " (ship, " : " (")}{why}): {rider.Kind} slime.");
        }

        private static void FinishLeave(Stack stack)
        {
            if (stack.Riders.Count == 0) ByBase.Remove(stack.Base);
            else Reseat(stack);
        }

        public static void DropAll(BusinessGooAI baseGoo, string why)
        {
            if (!ByBase.TryGetValue(baseGoo, out var stack)) return;
            var riders = stack.Riders.ToArray();
            foreach (int i in StackRules.LeaveOrder(riders.Length)) Leave(riders[i], why); // top down
            ByBase.Remove(baseGoo);
        }

        /// <summary>Walkable ground on a ring round the base, clear of the ship hull and of other slimes. Falls back to the ground at the base foot.</summary>
        private static Vector3 HopOffSpot(StartOfRound round, BusinessGooAI baseGoo, BusinessGooAI rider)
        {
            var center = baseGoo.transform.position;
            if (ByBase.TryGetValue(baseGoo, out var st) && st.Ship)
            {
                // On the ship the nav mesh ring refuses points near the hull. Ask the ship floor search, a few candidates only.
                if (ShipClearance.FindClearSpot(center, rider.BodyRadiusPublic, 1.0f, rider.transform, null, 0f, out var spot, 0.6f, 2.5f, 12)) return spot;
                return center;
            }
            float radius = Mathf.Max(1.2f, baseGoo.BodyRadiusPublic + 0.9f);
            float start = Random.value * Mathf.PI * 2f;
            for (int i = 0; i < 8; i++)
            {
                float a = start + i * Mathf.PI / 4f;
                var p = center + Quaternion.Euler(0f, a * Mathf.Rad2Deg, 0f) * Vector3.forward * radius;
                if (!UnityEngine.AI.NavMesh.SamplePosition(p, out var hit, 1.5f, UnityEngine.AI.NavMesh.AllAreas)) continue;
                if (ShipHullBox.Distance(round, hit.position) < 1.5f) continue;
                if (NearSlime(hit.position, rider) || !StackRules.LandingClearOfPlayers(NearestPlayerMeters(round, hit.position))) continue;
                return hit.position;
            }
            return GooSpawner.SnapToWalkable(center);
        }

        private static float NearestPlayerMeters(StartOfRound round, Vector3 p)
        {
            float best = float.PositiveInfinity;
            foreach (var pl in round.allPlayerScripts)
            {
                if (pl == null || !pl.isPlayerControlled || pl.isPlayerDead) continue;
                best = Mathf.Min(best, Vector3.Distance(pl.transform.position, p));
            }
            return best;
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

        public static void OnFed(BusinessGooAI goo)
        {
            if (ByRider.TryGetValue(goo, out var rs) && rs.Ship) { rs.Base.WakeNap(WakeReason.Feed); return; } // a ship slime stays seated; the wake check handles growth
            if (ByBase.TryGetValue(goo, out var bs) && bs.Ship) return;
            if (IsRider(goo)) Leave(goo, StackLeave.Fed);
        }

        /// <summary>True when this slime is a rider or a base in a stack inside the ship.</summary>
        public static bool InShipStack(BusinessGooAI goo) =>
            (ByRider.TryGetValue(goo, out var r) && r.Ship) || (ByBase.TryGetValue(goo, out var b) && b.Ship);

        /// <summary>True when round end must leave this rider seated (a ship rider).</summary>
        public static bool KeepsAtRoundEnd(BusinessGooAI goo) => ByRider.TryGetValue(goo, out var r) && StackRules.RoundEndKeeps(r.Ship ? StackPlace.Ship : StackPlace.Surface);

        public static bool IsShipRider(BusinessGooAI goo) => ByRider.TryGetValue(goo, out var r) && r.Ship;
        public static void OnScared(BusinessGooAI goo) { if (IsRider(goo)) Leave(goo, StackLeave.Scared); else if (HasRiders(goo)) DropAll(goo, StackLeave.GiantBusy.ToString()); }

        /// <summary>The slime is gone or about to be: its riders hop off, or it leaves its stack without a ground spot.</summary>
        public static void OnDespawn(BusinessGooAI goo)
        {
            RemoveInvite(goo);
            if (HasRiders(goo)) DropAll(goo, StackLeave.BaseDied.ToString());
            if (ByRider.TryGetValue(goo, out var stack))
            {
                RemoveRider(goo, stack, StackLeave.Despawned.ToString());
                FinishLeave(stack);
            }
        }

        // ---- The wake check ----

        /// <summary>Once per frame from the host tick. Does one time compare and returns until the wake interval passed.</summary>
        public static void Tick(StartOfRound round)
        {
            bool landed = round.shipHasLanded && !round.shipIsLeaving && !round.inShipPhase;
            bool landingEdge = landed && !_wasLanded;
            _wasLanded = landed;
            ShipStackSpots.Pump(round);
            InviteTick(round);
            if (ByBase.Count == 0) return;
            if (landingEdge) LandingEdge(round);
            if (Time.time < _nextWake) return;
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

        /// <summary>
        /// Touchdown. Kinds that pop out of the ship at landing leave their ship stack at once, with no cooldown, so the landing launch takes them.
        /// A base of such a kind drops all riders. Kinds that stay aboard keep the stack and the nap.
        /// </summary>
        private static void LandingEdge(StartOfRound round)
        {
            Scratch.Clear();
            foreach (var s in ByBase.Values) if (s.Ship) Scratch.Add(s);
            foreach (var st in Scratch)
            {
                if (st.Base != null && st.Base.StackPopsAtLanding(round)) { DropAll(st.Base, StackLeave.Landing.ToString()); continue; }
                foreach (var r in st.Riders.ToArray())
                    if (r != null && r.StackPopsAtLanding(round)) { Leave(r, StackLeave.Landing.ToString()); r.StackCooldownClear(); }
            }
            Scratch.Clear();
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
            bool moved = stack.Ship && round.elevatorTransform != null
                ? (round.elevatorTransform.InverseTransformPoint(b.transform.position) - stack.LocalSpot).sqrMagnitude > StackRules.MovedMeters * StackRules.MovedMeters
                : (b.transform.position - stack.Spot).sqrMagnitude > StackRules.MovedMeters * StackRules.MovedMeters;
            var place = stack.Place;
            bool noJobs = stack.Ship && !(round.shipHasLanded && !round.shipIsLeaving && !round.inShipPhase);
            foreach (var r in stack.Riders.ToArray())
            {
                if (r == null || r.Sync == null || !r.Sync.IsSpawned || !IsOwnHold(r.Sync))
                {
                    // Someone else took the rider, or it was released: forget it.
                    if (r != null) RemoveRider(r, stack, StackLeave.HoldLost.ToString());
                    continue;
                }
                var f = r.StackFactsNow(round, monster, true);
                f.Held = false;
                if (stack.Ship) { f.InRoom = baseFacts.InRoom; f.InFacility = baseFacts.InFacility; f.TooBig = r.IsTooBig; }
                var why = StackRules.BreakReason(f, baseFacts, false, moved, place);
                if (why == StackLeave.None && stack.Ship && r.StackHeight() != stack.Heights[r]) why = ShipGrew(stack, r);
                if (why == StackLeave.None && r.StackLeaseOver)
                {
                    if (!_haveSignals) { _checkSignals = NapHost.FreshSignals(); _haveSignals = true; }
                    if (r.StackProbeDue(_checkSignals, noJobs)) // no jobs run aboard in orbit or in flight: no probe
                    {
                        Probes++;
                        if (StackRules.LeaseLeave(true, r.StackJobProbe(_checkSignals))) why = StackLeave.Job;
                    }
                }
                if (why != StackLeave.None) Leave(r, why);
            }
            if (stack.Riders.Count == 0) { ByBase.Remove(b); return; }
            if (stack.Ship && !ShipStackStillFits(stack, round)) return;
            if (Time.time >= stack.HopAt && !b.IsNapping)
            {
                stack.HopAt = Time.time + StackRules.NextHop(Random.value);
                if (StackRules.LimitedHop(StackRules.HopRoom(stack.Headroom, stack.Top, StackRules.OpenRoom), StackRules.HopHeight) > 0f)
                    stack.Riders[stack.Riders.Count - 1].Sync?.StackHopClientRpc();
            }
            if (!stack.Ship) RebaseCheck(stack, round, baseFacts);
        }

        /// <summary>A rider that grew since it sat: too big leaves; a rider now larger than its neighbour is re-sorted by leaving and joining later.</summary>
        private static StackLeave ShipGrew(Stack stack, BusinessGooAI r)
        {
            stack.Heights[r] = r.StackHeight();
            if (r.IsTooBig) return StackLeave.Grew;
            // A rider larger than the base leaves. Otherwise re-sort in place: the order is by size, largest at the bottom.
            if (r.StackHeight() > stack.Base.StackHeight()) return StackLeave.Grew;
            stack.Riders.Sort((a, c) => stack.Heights[c].CompareTo(stack.Heights[a]));
            Reseat(stack);
            return StackLeave.None;
        }

        /// <summary>Ship stack: the keep-clear list changed and the spot is now blocked, or the top no longer fits: the top rider leaves until it fits. Returns false when the stack is gone.</summary>
        private static bool ShipStackStillFits(Stack stack, StartOfRound round)
        {
            if (stack.KeepVersion != ShipStackSpots.Version)
            {
                stack.KeepVersion = ShipStackSpots.Version;
                if (ShipStackSpots.Blocked(round, stack.Base.transform.position, stack.Base.BodyRadiusPublic)) { DropAll(stack.Base, StackLeave.KeepClear.ToString()); return false; }
            }
            bool baseFits = true;
            while (stack.Riders.Count > 0)
            {
                var slots = new List<StackSlot>();
                foreach (var x in stack.Riders) slots.Add(new StackSlot(stack.Heights[x], x.NetworkObjectId));
                if (StackRules.FitsUnder(stack.Headroom, ShipTop(stack.Base.StackHeight(), slots))) break;
                Leave(stack.Riders[stack.Riders.Count - 1], StackLeave.NoHeadroom.ToString());
                baseFits = false;
            }
            if (stack.Riders.Count == 0) { ByBase.Remove(stack.Base); return false; }
            if (!baseFits) Reseat(stack);
            return true;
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
