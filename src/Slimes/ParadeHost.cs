using System.Collections.Generic;
using GoodForBusiness.Core;
using GoodForBusiness.Logic;
using UnityEngine;

namespace GoodForBusiness.Slimes
{
    /// <summary>
    /// Host only. The idle parade: 3 to 6 awake idle slimes walk one route in a line behind a leader, largest first. The leader picks the goal
    /// and plans the route once, and walks it with its normal hop drive. A follower runs no destination pick, no route plan and no hop search:
    /// it steps onto the leader's trail, one floor probe pair and one disc test, each in turn after the slime ahead landed.
    /// Every peer sees the hops through the normal hop RPC. The place in the line is in network state (for a late joiner).
    /// </summary>
    internal static class ParadeHost
    {
        private sealed class Slot
        {
            public BusinessGooAI Goo = null!;
            public float Radius, Size;
            public int Failed;
            public float NextStepAt;
        }

        private sealed class Parade
        {
            public readonly List<Slot> Line = new List<Slot>(); // the leader first, kept sorted
            public readonly ParadeTrail Trail = new ParadeTrail();
            public readonly List<(float x, float z)> Corners = new List<(float x, float z)>();
            public (float x, float z) Goal;
            public float NextCheck, Born;
        }

        private static readonly List<Parade> All = new List<Parade>();
        private static readonly Dictionary<BusinessGooAI, Parade> ByMember = new Dictionary<BusinessGooAI, Parade>();
        private static readonly List<ParadeCandidate> Candidates = new List<ParadeCandidate>();
        private static readonly List<BusinessGooAI> CandidateGoos = new List<BusinessGooAI>();
        private static readonly List<int> Picked = new List<int>();
        private static readonly List<ParadeMember> Order = new List<ParadeMember>();
        private static readonly List<(float x, float z)> CornerBuffer = new List<(float x, float z)>();
        private static readonly List<float> Radii = new List<float>();
        private static readonly List<Vector3> Doors = new List<Vector3>();
        private static int _doorsLanding = -1;

        /// <summary>Counted work, for the frame line and the tests of the same names. Never reset in a session.</summary>
        public static int Forms, NoForms, DestPicks, RoutePlans, RoomSamples, FollowSteps, FollowRefused, Leaves, Ends;

        /// <summary>For the frame window line: parade steps, far skipped intervals, detail checks and slimes drawn plain.</summary>
        public static string SummaryText() =>
            $"parade steps {FollowSteps}, far skipped intervals {FarHost.Skipped}, detail checks {SlimeHopper.DetailChecks}, detail low {SlimeHopper.DetailLowNow}";

        public static int ParadeCount => All.Count;
        public static int MemberCount => ByMember.Count;

        public static void Reset()
        {
            All.Clear();
            ByMember.Clear();
            _doorsLanding = -1;
        }

        public static bool IsMember(BusinessGooAI goo) => ByMember.Count > 0 && ByMember.ContainsKey(goo);

        public static bool IsLeader(BusinessGooAI goo) =>
            ByMember.Count > 0 && ByMember.TryGetValue(goo, out var p) && p.Line.Count > 0 && p.Line[0].Goo == goo;

        public static bool IsFollower(BusinessGooAI goo) =>
            ByMember.Count > 0 && ByMember.TryGetValue(goo, out var p) && p.Line.Count > 0 && p.Line[0].Goo != goo;

        // ---- Form ----

        /// <summary>The slime that asks gathers the idle slimes near it. The largest leads: it picks the goal and the route once, and the room is checked on the route.</summary>
        public static bool TryForm(BusinessGooAI self, StartOfRound round, float monster)
        {
            if (!self.IsServer || self.Sync == null) return false;
            var me = self.ParadeFactsNow(round, monster);
            if (!ParadeRules.MayJoin(me)) return false;
            Candidates.Clear();
            CandidateGoos.Clear();
            var here = self.transform.position;
            foreach (var g in GooSpawner.Live)
            {
                if (g == null || g == self || g.isEnemyDead || !g.IsSpawned || g.Sync == null || IsMember(g)) continue;
                float d = Flat(g.transform.position, here);
                if (d > ParadeRules.GatherMeters) continue;
                Candidates.Add(new ParadeCandidate(g.ParadeFactsNow(round, g.NapMonsterDistance()), d));
                CandidateGoos.Add(g);
            }
            int count = ParadeRules.Pick(me, Candidates, Picked);
            if (count == 0) return Refused("TooFew");
            var members = new List<BusinessGooAI> { self };
            foreach (int i in Picked) members.Add(CandidateGoos[i]);
            Order.Clear();
            foreach (var m in members) { var f = m.ParadeFactsNow(round, 0f); Order.Add(new ParadeMember(f.Size, f.Radius, m.NetworkObjectId)); }
            ParadeRules.Order(Order);
            var line = new List<BusinessGooAI>();
            foreach (var o in Order) foreach (var m in members) if (m.NetworkObjectId == o.Id) { line.Add(m); break; }
            var leader = line[0];
            if (!leader.BeginSearch(out var turn)) return false; // no think turn this frame: try again on the next try
            using (turn)
            {
                float largest = 0f;
                foreach (var o in Order) if (o.Radius > largest) largest = o.Radius;
                DestPicks++;
                if (!leader.ParadePickGoal(line, out var goal)) return Refused("NoGoal");
                RoutePlans++;
                var corners = new List<(float x, float z)>();
                if (!leader.ParadeRoute(round, goal, corners)) return Refused("NoRoute");
                if (!RoomAlong(leader, round, corners, largest)) return Refused("NoRoom");
                Start(line, Order, corners, goal);
            }
            return true;
        }

        private static bool Refused(string why)
        {
            NoForms++;
            if (ModLog.DebugOn) ModLog.DebugRepeat("parade|no|" + why, $"Slime parade not formed ({why}).", 10);
            return false;
        }

        private static void Start(List<BusinessGooAI> line, List<ParadeMember> order, List<(float x, float z)> corners, Vector3 goal)
        {
            var p = new Parade { Goal = (goal.x, goal.z), Born = Time.time, NextCheck = Time.time + ParadeRules.CheckSeconds };
            p.Corners.AddRange(corners);
            for (int i = 0; i < line.Count; i++)
                p.Line.Add(new Slot { Goo = line[i], Radius = order[i].Radius, Size = order[i].Size });
            // The trail starts as the line as it stands, the last slime first.
            for (int i = line.Count - 1; i >= 0; i--) { var pos = line[i].transform.position; p.Trail.Add(pos.x, pos.y, pos.z); }
            All.Add(p);
            foreach (var s in p.Line) ByMember[s.Goo] = p;
            Forms++;
            line[0].ParadeLead(p.Goal);
            Publish(p);
            if (ModLog.DebugOn)
                ModLog.DebugRepeat("parade|formed", $"Slime parade formed ({line.Count} slimes, leader {line[0].Kind}, {Mathf.Sqrt((goal.x - line[0].transform.position.x) * (goal.x - line[0].transform.position.x) + (goal.z - line[0].transform.position.z) * (goal.z - line[0].transform.position.z)):0} m).", 10);
        }

        /// <summary>Samples the route at most every 2 m, each corner included. Every sample must have room for the largest member.</summary>
        private static bool RoomAlong(BusinessGooAI leader, StartOfRound round, List<(float x, float z)> corners, float largest)
        {
            RefreshDoors(round);
            var at = leader.transform.position;
            foreach (var c in corners)
            {
                float seg = Mathf.Sqrt((c.x - at.x) * (c.x - at.x) + (c.z - at.z) * (c.z - at.z));
                int n = Mathf.Max(1, Mathf.CeilToInt(seg / ParadeRules.SampleMeters));
                for (int k = 1; k <= n; k++)
                {
                    float t = (float)k / n;
                    var p = new Vector3(Mathf.Lerp(at.x, c.x, t), at.y, Mathf.Lerp(at.z, c.z, t));
                    RoomSamples++;
                    if (!leader.ParadeSampleOk(round, p, largest, Doors)) return false;
                }
                at = new Vector3(c.x, at.y, c.z);
            }
            return true;
        }

        private static void RefreshDoors(StartOfRound round)
        {
            if (_doorsLanding == SlimeLaunch.LandingId && Doors.Count > 0) return;
            _doorsLanding = SlimeLaunch.LandingId;
            Doors.Clear();
            foreach (var e in Object.FindObjectsOfType<EntranceTeleport>())
                if (e != null) Doors.Add(e.entrancePoint != null ? e.entrancePoint.position : e.transform.position);
            if (ShipExit.TryThresholdWorld(round, out var door)) Doors.Add(door);
        }

        // ---- Leave and end ----

        public static void Leave(BusinessGooAI goo, ParadeLeave why)
        {
            if (ByMember.Count == 0 || !ByMember.TryGetValue(goo, out var p)) return;
            int at = p.Line.FindIndex(s => s.Goo == goo);
            if (at < 0) { ByMember.Remove(goo); return; }
            bool wasLeader = at == 0;
            p.Line.RemoveAt(at);
            ByMember.Remove(goo);
            Leaves++;
            goo.Sync?.SetParade(0UL, 0);
            // A job has set its own goal already. Anything else: the old leader stops walking the parade route.
            goo.ParadeLeft(why != ParadeLeave.Job);
            if (ModLog.DebugOn) ModLog.DebugRepeat("parade|left|" + why, $"Slime parade left ({why}): {goo.Kind} slime.", 10);
            if (ParadeRules.Ends(p.Line.Count)) { End(p, why == ParadeLeave.Despawn ? ParadeLeave.Despawn : ParadeLeave.TooFew); return; }
            if (wasLeader)
            {
                p.Line[0].Goo.ParadeLead(p.Goal);
                if (ModLog.DebugOn) ModLog.DebugRepeat("parade|leader", "Slime parade leader changed.", 10);
            }
            Publish(p);
        }

        private static void End(Parade p, ParadeLeave why)
        {
            Ends++;
            All.Remove(p);
            foreach (var s in p.Line.ToArray())
            {
                if (s.Goo == null) continue;
                ByMember.Remove(s.Goo);
                if (s.Goo.Sync != null) s.Goo.Sync.SetParade(0UL, 0);
                s.Goo.ParadeLeft(true);
            }
            p.Line.Clear();
            if (ModLog.DebugOn) ModLog.DebugRepeat("parade|ended|" + why, $"Slime parade ended ({why}).", 10);
        }

        /// <summary>Every slime leaves its parade: the ship takes off, or a recall starts.</summary>
        public static void EndAll(ParadeLeave why)
        {
            foreach (var p in All.ToArray()) End(p, why);
        }

        private static void Publish(Parade p)
        {
            ulong leader = p.Line[0].Goo.NetworkObjectId;
            for (int i = 0; i < p.Line.Count; i++) p.Line[i].Goo.Sync?.SetParade(leader, i + 1);
        }

        // ---- Events (one line each at the hook places) ----

        public static void OnHit(BusinessGooAI goo) => Leave(goo, ParadeLeave.Hurt);
        public static void OnFed(BusinessGooAI goo) => Leave(goo, ParadeLeave.Fed);
        public static void OnScared(BusinessGooAI goo) => Leave(goo, ParadeLeave.Scared);
        public static void OnHeld(BusinessGooAI goo) => Leave(goo, ParadeLeave.Held);
        public static void OnDespawn(BusinessGooAI goo) => Leave(goo, ParadeLeave.Despawn);

        // ---- The leader's route ----

        /// <summary>The stored route from the leader's place on. Null when this slime is not the leader.</summary>
        public static List<(float x, float z)>? LeaderCorners(BusinessGooAI goo, Vector3 pos)
        {
            if (ByMember.Count == 0 || !ByMember.TryGetValue(goo, out var p) || p.Line[0].Goo != goo) return null;
            int first = ParadeRules.NextCorner((pos.x, pos.z), p.Corners);
            if (first < 0) return null;
            CornerBuffer.Clear();
            for (int i = first; i < p.Corners.Count; i++) CornerBuffer.Add(p.Corners[i]);
            return CornerBuffer;
        }

        /// <summary>The leader landed: its landing point joins the trail.</summary>
        public static void OnLanded(BusinessGooAI goo, Vector3 pos)
        {
            if (ByMember.Count == 0 || !ByMember.TryGetValue(goo, out var p) || p.Line[0].Goo != goo) return;
            p.Trail.Add(pos.x, pos.y, pos.z);
            p.Trail.Trim(ParadeRules.DistanceBehind(RadiiOf(p), p.Line.Count - 1) + ParadeRules.LostMeters);
            // The plan rests at the goal: end at once, before the leader picks a new destination.
            float toGoal = Mathf.Sqrt((pos.x - p.Goal.x) * (pos.x - p.Goal.x) + (pos.z - p.Goal.z) * (pos.z - p.Goal.z));
            if (goo.ParadePlanResting && ParadeRules.Arrived(toGoal, true)) End(p, ParadeLeave.LeaderArrived);
        }

        private static List<float> RadiiOf(Parade p)
        {
            Radii.Clear();
            foreach (var s in p.Line) Radii.Add(s.Radius);
            return Radii;
        }

        // ---- Per frame ----

        /// <summary>Once per frame from the herd tick. Steps the followers that are due, and checks each parade twice a second.</summary>
        public static void Tick(StartOfRound round)
        {
            if (All.Count == 0) return;
            using (FrameWatch.Time("parade"))
            {
                for (int i = All.Count - 1; i >= 0; i--)
                {
                    if (i >= All.Count) continue;
                    var p = All[i];
                    if (Time.time >= p.NextCheck) { p.NextCheck = Time.time + ParadeRules.CheckSeconds; if (Check(p, round)) continue; }
                    StepFollowers(p);
                }
            }
        }

        /// <summary>True when the parade ended.</summary>
        private static bool Check(Parade p, StartOfRound round)
        {
            if (ParadeRules.TimedOut(Time.time - p.Born)) { End(p, ParadeLeave.Timeout); return true; }
            foreach (var s in p.Line.ToArray())
            {
                var g = s.Goo;
                if (g == null || !g.IsSpawned || g.isEnemyDead) { Leave(g!, ParadeLeave.Despawn); if (!All.Contains(p)) return true; continue; }
                var why = ParadeRules.BreakReason(g.ParadeFactsNow(round, g.NapMonsterDistance()));
                if (why == ParadeLeave.None) continue;
                Leave(g, why);
                if (!All.Contains(p)) return true;
            }
            var leader = p.Line[0].Goo;
            var lp = leader.transform.position;
            float toGoal = Mathf.Sqrt((lp.x - p.Goal.x) * (lp.x - p.Goal.x) + (lp.z - p.Goal.z) * (lp.z - p.Goal.z));
            bool resting = leader.ParadePlanResting;
            if (resting && ParadeRules.Arrived(toGoal, true)) { End(p, ParadeLeave.LeaderArrived); return true; }
            if (resting) { End(p, ParadeLeave.Lost); return true; } // the leader gave up before the goal
            // The leader waits while the last slime lags behind.
            if (p.Line.Count > 1)
            {
                var tail = p.Line[p.Line.Count - 1];
                if (p.Trail.PointBehind(ParadeRules.DistanceBehind(RadiiOf(p), p.Line.Count - 1), out var at)
                    && ParadeRules.LeaderWaits(Flat(tail.Goo.transform.position, new Vector3(at.x, 0f, at.z)))) leader.ParadeDelay(ParadeRules.CheckSeconds + 0.1f);
            }
            return false;
        }

        private static void StepFollowers(Parade p)
        {
            if (p.Line.Count < 2) return;
            var radii = RadiiOf(p);
            for (int i = 1; i < p.Line.Count; i++)
            {
                var s = p.Line[i];
                var g = s.Goo;
                var ahead = p.Line[i - 1].Goo;
                if (Time.time < s.NextStepAt || g.ParadeHopping) continue;
                if (!ParadeRules.MayStep(ahead.ParadeHopping, ahead.ParadeSecondsSinceLanding)) continue;
                if (!p.Trail.PointBehind(ParadeRules.DistanceBehind(radii, i), out var target)) continue;
                var pos = g.transform.position;
                if (!ParadeRules.StepPoint((pos.x, pos.z), (target.x, target.z), g.ParadeMaxHop, out var next)) { s.Failed = 0; continue; }
                var world = new Vector3(next.x, pos.y, next.z);
                if (g.ParadeStep(world))
                {
                    FollowSteps++;
                    s.Failed = 0;
                    continue;
                }
                FollowRefused++;
                s.Failed++;
                s.NextStepAt = Time.time + 0.25f;
                float gap = Flat(pos, new Vector3(target.x, 0f, target.z));
                if (ParadeRules.IsLost(gap, s.Failed))
                {
                    Leave(g, ParadeLeave.Lost);
                    return; // the line changed: the next frame starts again
                }
            }
        }

        private static float Flat(Vector3 a, Vector3 b)
        {
            float dx = a.x - b.x, dz = a.z - b.z;
            return Mathf.Sqrt(dx * dx + dz * dz);
        }
    }
}
