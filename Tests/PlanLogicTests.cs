using System;
using System.Collections.Generic;
using GoodForBusiness.Logic;
using Xunit;

namespace GoodForBusiness.Tests
{
    public class PlanLogicTests
    {
        // The old search, kept here as the reference: SortedSet open list, fresh arrays per call.
        private static List<int>? Reference(WalkGraph g, int start, int goal)
        {
            var gs = new float[g.Count]; var from = new int[g.Count]; var closed = new bool[g.Count];
            for (int i = 0; i < gs.Length; i++) { gs[i] = float.MaxValue; from[i] = -1; }
            float D(int a, int b) { var p = g[a]; var q = g[b]; float dx = p.X - q.X, dy = p.Y - q.Y, dz = p.Z - q.Z; return (float)Math.Sqrt(dx * dx + dy * dy + dz * dz); }
            gs[start] = 0f;
            var open = new SortedSet<(float f, int n)>(Comparer<(float f, int n)>.Create((p, q) => p.f != q.f ? p.f.CompareTo(q.f) : p.n.CompareTo(q.n)));
            open.Add((D(start, goal), start));
            while (open.Count > 0)
            {
                var top = open.Min; open.Remove(top);
                int n = top.n;
                if (closed[n]) continue;
                closed[n] = true;
                if (n == goal) { var path = new List<int>(); for (int c = n; c >= 0; c = from[c]) path.Add(c); path.Reverse(); return path; }
                foreach (int m in g.Neighbours(n))
                {
                    if (closed[m]) continue;
                    float ng = gs[n] + D(n, m);
                    if (ng >= gs[m]) continue;
                    gs[m] = ng; from[m] = n; open.Add((ng + D(m, goal), m));
                }
            }
            return null;
        }

        [Fact]
        public void PooledSearchGivesTheSamePathsAsTheOldOne()
        {
            var g = HopPlanBenchTests.SyntheticMap(out var nodes);
            var rng = new Random(11);
            for (int k = 0; k < 300; k++)
            {
                int a = rng.Next(nodes.Count), b = rng.Next(nodes.Count);
                Assert.Equal(Reference(g, a, b), g.FindPath(a, b));
            }
        }

        [Fact]
        public void PooledSearchAllocatesLittle()
        {
            var g = HopPlanBenchTests.SyntheticMap(out var nodes);
            for (int k = 0; k < 20; k++) g.FindPath(k, nodes.Count - 1 - k);
            long before = GC.GetAllocatedBytesForCurrentThread();
            const int n = 200;
            for (int k = 0; k < n; k++) g.FindPath(k % 300, nodes.Count - 1 - k);
            double perSearch = (GC.GetAllocatedBytesForCurrentThread() - before) / (double)n;
            // Before: 47 KB per search (three arrays and a set). Now: the result list and two closures.
            Assert.True(perSearch < 4096, "bytes per search " + perSearch);
        }

        [Fact]
        public void RouteFollowPlansOncePerGoalAndDropsPassedCorners()
        {
            var r = new RouteFollow();
            var corners = new List<(float x, float y, float z)> { (0, 0, 0), (5, 0, 0), (5, 0, 5) };
            r.Set(1, 0, (5, 0, 5), corners);
            var view = new List<(float x, float y, float z)>();
            Assert.True(r.TryFollow(1, 0, (5.1f, 0, 5), (1, 0, 0), view));
            Assert.Equal(2, view.Count);
            Assert.True(r.TryFollow(1, 0, (5, 0, 5), (5, 0, 2), view));
            Assert.Single(view);
            Assert.Equal(1, r.Plans);
        }

        [Fact]
        public void RouteFollowReplansOnGoalBuildOrOffRoute()
        {
            var r = new RouteFollow();
            r.Set(1, 0, (5, 0, 5), new[] { (0f, 0f, 0f), (5f, 0f, 0f), (5f, 0f, 5f) });
            var view = new List<(float x, float y, float z)>();
            Assert.False(r.TryFollow(1, 0, (9, 0, 5), (1, 0, 0), view)); // the goal moved
            Assert.False(r.TryFollow(2, 0, (5, 0, 5), (1, 0, 0), view)); // a new map build
            Assert.False(r.TryFollow(1, 0, (5, 0, 5), (2, 0, 3), view)); // 3 m off the route
            Assert.False(r.TryFollow(1, 1, (5, 0, 5), (1, 0, 0), view)); // another kind of leg
        }

        [Fact]
        public void NoRouteIsRemembered()
        {
            var r = new RouteFollow();
            r.NoteNoRoute(1, 3, (4, 0, 4), 10f);
            Assert.True(r.RecentlyFailed(1, 3, (4.1f, 0, 4), 11f));
            Assert.False(r.RecentlyFailed(1, 3, (4, 0, 4), 12f));
            Assert.False(r.RecentlyFailed(2, 3, (4, 0, 4), 11f));
        }

        [Fact]
        public void PlanQueueCapsPlanTimeAndIsFirstComeFirstServed()
        {
            var q = new PlanQueue();
            Assert.True(q.TryBegin(1, 1)); q.End(1, 1, 1.2); // one plan used the whole cap
            Assert.False(q.TryBegin(1, 2));
            Assert.False(q.TryBegin(1, 3));
            Assert.True(q.TryBegin(2, 2));  // next frame: the slime that waited first goes first
            q.End(2, 2, 0.3);
            Assert.False(q.TryBegin(2, 2)); // one plan per slime per frame
            Assert.True(q.TryBegin(2, 3));  // 3 waited too, and 2 has left the queue
        }

        [Fact]
        public void PlanQueueDropsAWaiterThatLeft()
        {
            var q = new PlanQueue();
            Assert.True(q.TryBegin(1, 1)); q.End(1, 1, 2.0);
            Assert.False(q.TryBegin(1, 2)); // 2 waits, then never asks again
            int f = 2 + PlanQueue.StaleFrames + 2;
            Assert.True(q.TryBegin(f, 3));
        }

        [Fact]
        public void RouteCacheKeepsRoutesPerBuildAndEvictsTheOldest()
        {
            var c = new RouteCache<string>();
            c.Put(1, RouteCache<string>.Key(1, 2, 0f), "a");
            Assert.True(c.TryGet(1, RouteCache<string>.Key(1, 2, 0f), out var v)); Assert.Equal("a", v);
            Assert.False(c.TryGet(2, RouteCache<string>.Key(1, 2, 0f), out _)); // new build: cleared
            for (int i = 0; i < RouteCache<string>.Capacity + 5; i++) c.Put(2, RouteCache<string>.Key(i, 9, 0f), "x");
            Assert.Equal(RouteCache<string>.Capacity, c.Count);
            Assert.False(c.TryGet(2, RouteCache<string>.Key(0, 9, 0f), out _));
        }

        [Fact]
        public void RestingSlimeSleepsAndWakesInItsBucket()
        {
            var plan = new TravelPlan();
            plan.Rest(1.0f);
            int asleep = 0;
            int frame = 0;
            for (; frame < 59; frame++) if (plan.Asleep(1f / 60f, 5, frame)) asleep++;
            Assert.Equal(59, asleep);
            // Rest ended. It is driven in frame % 8 == id % 8, or after the bucket delay.
            int driven = -1;
            for (int f = 60; f < 80; f++) if (!plan.Asleep(1f / 60f, 5, f)) { driven = f; break; }
            Assert.True(driven >= 60 && driven % WakeWheel.Buckets == 5 && driven < 68);
        }

        [Fact]
        public void TravellingSlimeIsNeverPutToSleep()
        {
            var plan = new TravelPlan();
            plan.SetGoal((3, 3), false);
            Assert.False(plan.Asleep(1f / 60f, 1, 0));
        }

        [Fact]
        public void HopBackoffGrowsAndResets()
        {
            Assert.Equal(0.5f, HopBackoff.WaitFor(1));
            Assert.Equal(1f, HopBackoff.WaitFor(2));
            Assert.Equal(2f, HopBackoff.WaitFor(3));
            Assert.Equal(4f, HopBackoff.WaitFor(4));
            Assert.Equal(4f, HopBackoff.WaitFor(9));
            var b = new HopBackoff();
            b.Refused(10f); b.Refused(10f);
            Assert.True(b.Waiting(10.9f)); Assert.False(b.Waiting(11.1f));
            b.Hopped();
            Assert.False(b.Waiting(10f));
        }

        [Fact]
        public void IdleScaleGrowsOnlyForABigHerd()
        {
            Assert.Equal(1f, IdleScale.RestScale(0));
            Assert.Equal(1f, IdleScale.RestScale(12));
            Assert.Equal(2f, IdleScale.RestScale(24));
            Assert.Equal(4f, IdleScale.RestScale(48));
        }

        [Fact]
        public void ItemSnapshotScansOnceEveryTwoSeconds()
        {
            var r = new ItemSnapshotRules();
            int scans = 0;
            for (int f = 0; f < 600; f++) { if (r.Due(f / 60f)) scans++; } // 10 s, any number of slimes asking
            Assert.Equal(5, scans);
            r.Invalidate();
            Assert.True(r.Due(10.1f));
        }

        [Fact]
        public void PileBuildResumesWhereItStoppedOverTheSameSnapshot()
        {
            var r = new PileResume();
            var snap = new object();
            Assert.False(r.TryResume(snap, true, 1f));       // first build starts at 0
            r.Pause(snap, true, 1f, 7);
            Assert.True(r.TryResume(snap, true, 1.1f));       // next turn resumes at 7
            Assert.Equal(7, r.Index);
            r.Finish();
            Assert.False(r.TryResume(snap, true, 1.2f));
        }

        [Fact]
        public void PileBuildStartsAgainForANewSnapshotOldPauseOrOtherMode()
        {
            var r = new PileResume();
            var snap = new object();
            r.Pause(snap, true, 1f, 7);
            Assert.False(r.TryResume(new object(), true, 1.1f)); // a new snapshot
            r.Pause(snap, true, 1f, 7);
            Assert.False(r.TryResume(snap, false, 1.1f));         // another kind of build (keep list)
            r.Pause(snap, true, 1f, 7);
            Assert.False(r.TryResume(snap, true, 5f));            // too old
        }
    }
}
