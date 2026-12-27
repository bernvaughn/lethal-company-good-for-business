using System.Collections.Generic;
using System.Linq;
using Unity.Netcode;
using UnityEngine;
using UnityEngine.AI;
using GoodForBusiness.Logic;

namespace GoodForBusiness.Slimes
{
    /// <summary>
    /// Host only. At the start of the landing descent every too-big slime launches from where it is (its orbit or the deck) in an arc to its
    /// own spot on land in front of the ship's landed position, one after another, and all have landed before touchdown.
    /// Spots are chosen once, for all slimes, against the landed pose (see LandedShipPose). No slime rides the ship down.
    /// </summary>
    internal static class LandingLaunchHost
    {
        private static int _doneFor;
        private static float _retryAt;
        private const float RetrySeconds = 0.25f;
        private const float Margin = LaunchSpots.ApartExtra;

        public static void Reset() { _doneFor = 0; _retryAt = 0f; }

        public static void Tick(StartOfRound round)
        {
            var net = NetworkManager.Singleton;
            if (net == null || !net.IsServer || round.elevatorTransform == null) return;
            if (!GoodForBusinessPlugin.ModConfig.LaunchOnLanding.Value) return;
            int id = SlimeLaunch.LandingId;
            if (id == 0 || _doneFor == id || round.inShipPhase || round.shipIsLeaving) return;
            if (!LandedShipPose.DescentStarted && !round.shipHasLanded) return;
            if (Time.time < _retryAt) return;
            var ready = new List<BusinessGooAI>();
            foreach (var g in GooSpawner.Live.ToArray())
                if (g != null && g.ReadyForLandingLaunch(round, id)) ready.Add(g);
            if (ready.Count == 0) { _doneFor = id; return; }
            ready.Sort((a, b) => a.NetworkObjectId.CompareTo(b.NetworkObjectId));
            ProbedGround.Ensure(round);
            // The moon may still be loading: with no ground yet, try again while there is time to spare.
            float budget = DescentLaunch.Budget(TooBigLaunchTiming.ExpectedDescent(SlimeLaunch.LastDescentSeconds), Time.time - LandedShipPose.DescentStartTime);
            if (!HasGround(round, ready[0]) && budget > 3f && !round.shipHasLanded) { _retryAt = Time.time + RetrySeconds; return; }
            _doneFor = id;
            Run(round, id, ready, budget);
        }

        private static bool HasGround(StartOfRound round, BusinessGooAI lead)
        {
            var foot = LandedShipPose.ToWorld(round, round.elevatorTransform.InverseTransformPoint(lead.RampFootWorld(round)));
            return ProbedGround.Sample(foot, 12f, out _);
        }

        private static void Run(StartOfRound round, int id, List<BusinessGooAI> list, float budget)
        {
            var cfg = GoodForBusinessPlugin.ModConfig;
            var ship = round.elevatorTransform;
            var lead = list[0];
            int n = list.Count;
            var radii = new float[n];
            for (int i = 0; i < n; i++) radii[i] = list[i].LaunchRadius;

            // Hull box: the ship's own parts only, in ship-local space. Built after the orbits stopped being counted (they never were).
            ShipHullBox.TryGet(round, out var hmin, out var hmax);
            var lf = ship.InverseTransformPoint(lead.RampFootWorld(round));
            var lane = BusinessGooAI.LaneDirOf(lf, hmin, hmax);
            float groundY = LandedShipPose.ToWorld(round, lf).y;
            float minD = cfg.LaunchMinMeters.Value, maxD = System.Math.Max(minD, cfg.TooBigLandingMeters.Value);

            float scale = 1f;
            foreach (var g in list) scale = Mathf.Max(scale, g.HopScale);
            ForeignStructures.Ensure(round);
            var claimed = BusinessGooAI.OutsideDiscs(round, null, list);
            var cache = new Dictionary<(float, float), (bool ok, Vector3 p)>();
            bool haveOrigin = NavMesh.SamplePosition(LandedShipPose.ToWorld(round, ship.InverseTransformPoint(GroundOrigin(round, lead))), out var o, 6f, NavMesh.AllAreas);
            var path = new NavMeshPath();

            bool Valid((float x, float z) c, float r)
            {
                if (!cache.TryGetValue(c, out var hit))
                {
                    hit = Probe(round, lead, c, groundY, minD, haveOrigin, o.position, path, scale);
                    cache[c] = hit;
                }
                if (!hit.ok) return false;
                if (ForeignStructures.Blocks(hit.p, r)) return false;
                if (ShipHull.Distance(c, hmin, hmax) < r + 2f) return false; // clear of the ship's landing path
                if (DoorLane.Blocks(c, (lf.x, lf.z), (lane.x, lane.y), r)) return false;
                return !lead.BodyBlockedAtRadius(hit.p, r);
            }

            var ranked = LandingSpots.Rank(LandingSpots.Candidates(hmin, hmax, minD, maxD * 1.5f, 2f), hmin, hmax, (lane.x, lane.y), maxD);
            var plan = LandingSpots.Plan(radii, ranked, claimed, Valid, Margin);

            var spots = new Vector3[n];
            var fallback = new bool[n];
            var skip = new bool[n];
            var missing = new List<int>();
            for (int i = 0; i < n; i++)
            {
                if (plan[i].HasValue) spots[i] = cache[plan[i]!.Value].p;
                else missing.Add(i);
            }
            if (missing.Count > 0)
            {
                var mr = new float[missing.Count];
                for (int k = 0; k < mr.Length; k++) mr[k] = radii[missing[k]];
                var taken = new List<(float x, float z, float r)>(claimed);
                for (int i = 0; i < n; i++)
                    if (plan[i].HasValue) { var w = LandedShipPose.ToWorld(round, new Vector3(plan[i]!.Value.x, 0f, plan[i]!.Value.z)); taken.Add((w.x, w.z, radii[i])); }
                var pts = FallbackSpread.Points(hmin, hmax, (lane.x, lane.y), mr, minD, Margin, (c, r) =>
                {
                    var w = LandedShipPose.ToWorld(round, new Vector3(c.x, 0f, c.z));
                    if (DoorLane.Blocks(c, (lf.x, lf.z), (lane.x, lane.y), r)) return true;
                    if (!HopTargets.IsClear((w.x, w.z), r, taken)) return true;
                    var probe = new Vector3(w.x, groundY, w.z);
                    if (!ProbedGround.Sample(probe, 6f, out var g)) return false;
                    if (GoodForBusinessAPI.IsWanderBlocked(g) || WaterSurface.TryFind(g, g.y, out _) || ForeignStructures.Blocks(g, r)) return true;
                    return !HopFloorProbe.Passes(round, g, scale, null, "fallback", out _);
                });
                for (int k = 0; k < missing.Count; k++)
                {
                    var w = LandedShipPose.ToWorld(round, new Vector3(pts[k].x, 0f, pts[k].z));
                    w.y = groundY;
                    spots[missing[k]] = ProbedGround.Sample(w, 6f, out var g) ? g : w;
                    fallback[missing[k]] = true;
                    if (!HopFloorProbe.Passes(round, spots[missing[k]], scale, null, "fallback", out _))
                    {
                        // A spot the hop would refuse is no spot. The slime stays in its orbit or on the deck.
                        skip[missing[k]] = true;
                        GoodForBusinessPlugin.Log.LogInfo($"[GoodForBusiness] Slime launch skipped (too big, {list[missing[k]].Kind}): no ground it can hop from.");
                        continue;
                    }
                    GoodForBusinessPlugin.Log.LogInfo($"[GoodForBusiness] Slime launch spot fallback ({list[missing[k]].Kind}): no ground point found, own spread point at ({spots[missing[k]].x:0.0}, {spots[missing[k]].z:0.0}).");
                }
            }

            // Order: the spot nearest the door first; fallback spots last.
            var foot = LandedShipPose.ToWorld(round, lf);
            var order = new List<int>();
            for (int i = 0; i < n; i++) if (!skip[i]) order.Add(i);
            order.Sort((a, b) =>
            {
                if (fallback[a] != fallback[b]) return fallback[a] ? 1 : -1;
                int c = Flat(spots[a], foot).CompareTo(Flat(spots[b], foot));
                return c != 0 ? c : a.CompareTo(b);
            });
            int go = order.Count;
            var flights = new float[go];
            for (int k = 0; k < go; k++)
            {
                int i = order[k];
                flights[k] = LaunchPath.Duration(Vector3.Distance(list[i].transform.position, spots[i]));
            }
            var delays = DescentLaunch.Schedule(flights, cfg.LaunchStaggerSeconds.Value, budget, out float gap);
            for (int k = 0; k < go; k++)
            {
                int i = order[k];
                list[i].LaunchFromDescent(round, id, spots[i], fallback[i], delays[k]);
            }
            float lastLands = go > 0 ? delays[go - 1] + flights[go - 1] : 0f;
            float expected = TooBigLaunchTiming.ExpectedDescent(SlimeLaunch.LastDescentSeconds);
            float since = Time.time - LandedShipPose.DescentStartTime;
            string src = ShipHullBox.Source == HullSource.Measured ? "measured" : ShipHullBox.Source == HullSource.LastGood ? "last good" : "default";
            GoodForBusinessPlugin.Log.LogInfo(
                $"[GoodForBusiness] Landing launch: {go} too-big slimes, hull box {hmax.x - hmin.x:0.0} x {hmax.z - hmin.z:0.0} m ({src}), {n - missing.Count} normal spots, {missing.Count - skip.Count(b => b)} fallback, {skip.Count(b => b)} skipped, gap {gap:0.00} s, last lands {expected - since - lastLands:0.0} s before expected touchdown.");
        }

        private static Vector3 GroundOrigin(StartOfRound round, BusinessGooAI lead) =>
            round.groundOutsideShipSpawnPosition != null ? round.groundOutsideShipSpawnPosition.position : lead.RampFootWorld(round);

        private static float Flat(Vector3 a, Vector3 b)
        {
            float dx = a.x - b.x, dz = a.z - b.z;
            return Mathf.Sqrt(dx * dx + dz * dz);
        }

        /// <summary>Ground at a ship-local candidate, at the landed height: walkable, dry, not blocked, joined to the ship's ground.</summary>
        private static (bool ok, Vector3 p) Probe(StartOfRound round, BusinessGooAI lead, (float x, float z) c, float groundY, float minD,
            bool haveOrigin, Vector3 origin, NavMeshPath path, float scale)
        {
            var w = LandedShipPose.ToWorld(round, new Vector3(c.x, 0f, c.z));
            w.y = groundY;
            if (!ProbedGround.Sample(w, 6f, out var p)) return (false, default);
            if (GoodForBusinessAPI.IsWanderBlocked(p) || WaterSurface.TryFind(p, p.y, out _)) return (false, default);
            if (haveOrigin && !(NavMesh.CalculatePath(origin, p, NavMesh.AllAreas, path) && path.status == NavMeshPathStatus.PathComplete)) return (false, default);
            if (!HopFloorProbe.Passes(round, p, scale, null, "too big", out _)) return (false, default); // the hop's own floor test
            return (true, p);
        }
    }
}
