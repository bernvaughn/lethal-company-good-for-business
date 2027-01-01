using System.Collections.Generic;
using Unity.Netcode;
using UnityEngine;
using UnityEngine.AI;
using GoodForBusiness.Core;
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
        private static LaunchQueue<(BusinessGooAI slime, Vector3 spot)>? _launches;
        private static int _launchId;
        private static float _launchPlanAt;
        /// <summary>True while planned launches wait for a later frame. The end-of-landing report waits for them.</summary>
        private static bool LaunchesPending => _launches != null && !_launches.Empty;
        public static bool PlanDone => _doneFor == SlimeLaunch.LandingId && !LaunchesPending;
        private static bool _roofUsed;
        private const float RetrySeconds = 0.25f;
        private const float Margin = LaunchSpots.ApartExtra;
        private const float WidenStep = 10f;

        private const int MaxLateTries = 5;
        private const float LateRetrySeconds = 1f;
        private static readonly LaunchRetry LateRetry = new LaunchRetry(LateRetrySeconds, MaxLateTries);
        private static LandingFrontier? _frontier;
        private static RoofTally _planTally = new RoofTally();
        // The plan runs over several frames: slices of the same search, then maybe a re-plan after a short wait.
        private static int _slices, _replans;
        private static float _replanAt;
        private static double _sliceSumMs, _sliceMaxMs;
        private static int _roofRetryFrame = -1;
        private static float _roofRetryAt;
        private static int _sumFor, _sumPlaced, _sumTotal, _sumLoose;
        private static float _sumLandedAt = -1f;
        private static int _roofRetries;
        private static float _waitSince = -1f;

        private static int _backstopFor, _endLoggedFor;
        private static float _probeWaitSince = -1f;
        private static float _sweepAt;
        private static int _sweepFrame = -2;
        private static int _present, _planned, _roofCount, _late;
        /// <summary>Too-big slimes that found no spot in the descent. They keep their orbit place and tumble until a retry finds one.</summary>
        private static readonly HashSet<ulong> _waitOrbit = new HashSet<ulong>();

        public static bool WaitsForSpot(BusinessGooAI g) => g != null && _waitOrbit.Contains(g.NetworkObjectId);
        private static readonly Dictionary<ulong, string> _missed = new Dictionary<ulong, string>();

        public static void Reset()
        {
            _doneFor = 0; _roofUsed = false; _roofRetryAt = 0f; _roofRetries = 0; PendingSpits.Reset(); CasinoChips.ResetLucky();
            _backstopFor = 0; _endLoggedFor = 0; _probeWaitSince = -1f; _sweepAt = 0f; _present = _planned = _roofCount = _late = 0; _missed.Clear(); _waitOrbit.Clear();
            _frontier = null; LandingSpotCheck.Clear(0); ResetSlices();
        }

        private static void ResetSlices()
        {
            _slices = _replans = 0; _replanAt = 0f; _sliceSumMs = _sliceMaxMs = 0; _planTally = new RoofTally();
        }

        /// <summary>Metres from the hull to the farthest outside AI node: the edge of the ground a slime can reach. 0 when the level has none.</summary>
        internal static float GroundEdge(StartOfRound round, (float x, float z) hmin, (float x, float z) hmax)
        {
            var nodes = RoundManager.Instance != null ? RoundManager.Instance.outsideAINodes : null;
            if (nodes == null || nodes.Length == 0) return 0f;
            float far = 0f;
            foreach (var node in nodes)
            {
                if (node == null) continue;
                var l = LandedShipPose.ToLocal(round, node.transform.position);
                far = Mathf.Max(far, ShipHull.Distance((l.x, l.z), hmin, hmax));
            }
            return far > 0f ? far + 10f : 0f;
        }

        private static void ScheduleRoof()
        {
            if (_roofUsed) return;
            _waitSince = Time.realtimeSinceStartup;
            _roofRetryAt = Time.realtimeSinceStartup + RoofRetry.FirstSeconds;
            _roofRetryFrame = Time.frameCount;
            _roofUsed = true;
        }

        /// <summary>Host only. A too-big slime that found no spot in the descent waits in its orbit for the timed retry.</summary>
        internal static void Wait(BusinessGooAI g)
        {
            ScheduleRoof();
            if (_waitOrbit.Add(g.NetworkObjectId))
                ModLog.Debug($"Slime waits in its orbit (too big, {g.Kind}): no usable launch spot yet; the search is final for this try.");
        }

        /// <summary>Host only. Present too-big slimes the plan missed, launched at once while the ship is still coming down.</summary>
        private static void LateSweep(StartOfRound round, int id)
        {
            if (Time.realtimeSinceStartup < _sweepAt || Time.frameCount <= _sweepFrame + 1) return;
            _sweepFrame = Time.frameCount;
            _sweepAt = Time.realtimeSinceStartup + RetrySeconds;
            foreach (var g in GooSpawner.Live.ToArray())
            {
                if (g == null || !g.IsSpawned) continue;
                if (g.LaunchGate(round, id, out _) != LaunchGateStep.Ready) continue;
                if (!BusinessGooAI.SearchBudget.CanBegin(Time.frameCount)) break;
                if (!LateRetry.TryNow(g.NetworkObjectId, Time.realtimeSinceStartup, Time.frameCount))
                {
                    if (LateRetry.ShouldLogGiveUp(g.NetworkObjectId))
                        ModLog.Debug($"Late landing launch gave up (too big, {g.Kind}) after {MaxLateTries} tries: the slime waits for take-off.");
                    continue;
                }
                string why = _missed.TryGetValue(g.NetworkObjectId, out var w) ? w : "not present at planning";
                if (g.LaunchLate(round, id, why)) _late++;
            }
        }

        private static void LogEnd(StartOfRound round, int id)
        {
            if (_endLoggedFor == id) return;
            _endLoggedFor = id;
            var left = new List<string>();
            foreach (var g in GooSpawner.Live.ToArray())
            {
                if (g == null || !g.IsSpawned) continue;
                if (g.LaunchGate(round, id, out _) == LaunchGateStep.Ready) left.Add(_missed.TryGetValue(g.NetworkObjectId, out var why) ? why : "not present at planning");
            }
            ModLog.Debug(LandingLaunchLines.End(_present, _planned, _late, _roofCount, left.Count, LandingLaunchLines.Reasons(left)));
        }

        public static void Tick(StartOfRound round)
        {
            var net = NetworkManager.Singleton;
            if (net == null || !net.IsServer || round.elevatorTransform == null) return;
            ReleaseRoof(round);
            using (FrameWatch.Time("launch spread")) TickLaunches(round);
            PendingSpits.Tick(round);
            TickSummary(round);
            if (_roofUsed && !round.inShipPhase && !round.shipIsLeaving && Time.realtimeSinceStartup >= _roofRetryAt && Time.frameCount > _roofRetryFrame + 1
                && BusinessGooAI.SearchBudget.CanBegin(Time.frameCount))
            {
                _roofRetryFrame = Time.frameCount;
                using (FrameWatch.Time("roof retry")) RetryRoof(round);
                _roofRetryAt = Time.realtimeSinceStartup + (_frontier != null ? _frontier.RetrySeconds : RoofRetry.FirstSeconds);
            }
            if (!GoodForBusinessPlugin.ModConfig.LaunchOnLanding.Value) return;
            int id = SlimeLaunch.LandingId;
            if (id == 0 || round.inShipPhase || round.shipIsLeaving) return;
            if (!PlanDone || LaunchesPending) return;
            if (round.shipHasLanded) LogEnd(round, id);
            else LateSweep(round, id);
        }

        /// <summary>Launches the planned slimes a few per frame, in order, while the shared budget lasts. At least one per frame. Each delay loses the time already passed.</summary>
        private static void TickLaunches(StartOfRound round)
        {
            var queue = _launches;
            if (queue == null || queue.Empty) return;
            if (_launchId != SlimeLaunch.LandingId || round.inShipPhase || round.shipIsLeaving) { queue.Clear(); return; }
            double grant = SliceTime.Grant(SliceTime.LandingPlan);
            double t0 = SliceTime.NowMs();
            while (queue.TryTake(Time.time - _launchPlanAt, out var entry, out float delay))
            {
                if (entry.slime != null && entry.slime.IsSpawned) entry.slime.LaunchFromDescent(round, _launchId, entry.spot, false, delay);
                if (SliceTime.NowMs() - t0 >= grant) break;
            }
            SliceTime.Spend(SliceTime.LandingPlan, SliceTime.NowMs() - t0);
        }

        // One host tick per frame, independent of the individual slimes' animation and capture gates.
        public static void Plan(StartOfRound round)
        {
            int id = SlimeLaunch.LandingId;
            if (id == 0 || _doneFor == id || round.inShipPhase || round.shipIsLeaving || round.elevatorTransform == null) return;
            if (!LandedShipPose.DescentStarted && !round.shipHasLanded) return;
            if (!GoodForBusinessPlugin.ModConfig.LaunchOnLanding.Value)
            {
                _doneFor = id;
                _probeWaitSince = -1f;
                LogTiming("launch disabled");
                return;
            }
            double started = SliceTime.NowMs();
            if (_backstopFor != id)
            {
                _backstopFor = id;
                _probeWaitSince = -1f;
                LateRetry.Clear();
                _roofRetries = 0;
                _frontier = null;
                LandingSpotCheck.Clear(id);
                ResetSlices();
                _roofRetryFrame = Time.frameCount;
                _sweepAt = 0f;
                _sweepFrame = -2;
                _present = _planned = _roofCount = _late = 0;
                _missed.Clear();
                foreach (var g in GooSpawner.Live.ToArray())
                {
                    if (g == null || !g.IsSpawned) continue;
                    g.EndDanceStates("new landing");
                    if (g.IsTooBig) g.EndLeftoverJobs(round, "leftover at landing start");
                }
            }
            if (_replanAt > 0f && !round.shipHasLanded && Time.realtimeSinceStartup < _replanAt) return; // waiting to plan again
            var ready = new List<BusinessGooAI>();
            var waiting = new List<string>();
            _missed.Clear();
            _present = 0;
            using (FrameWatch.Time("landing gate"))
            foreach (var g in GooSpawner.Live.ToArray())
            {
                if (g == null || !g.IsSpawned) continue;
                var step = g.LaunchGate(round, id, out var why);
                if (step != LaunchGateStep.NotPresent || why == "already launched" || why == "waiting above the roof") _present++;
                if (step == LaunchGateStep.Ready) ready.Add(g);
                else if (step == LaunchGateStep.Wait) { _missed[g.NetworkObjectId] = why; waiting.Add(why); }
            }
            if (ready.Count == 0)
            {
                _doneFor = id;
                LogTiming("no ready slimes");
                ModLog.Debug(LandingLaunchLines.Plan(_present, 0, 0, waiting.Count, LandingLaunchLines.Reasons(waiting)));
                return;
            }
            ProbedGround.Ensure(round);
            ready.Sort((a, b) => a.NetworkObjectId.CompareTo(b.NetworkObjectId));
            // LastDescentSeconds starts at the ship edge, which can precede the pose movement by the grace period.
            float budget = DescentLaunch.Budget(TooBigLaunchTiming.ExpectedDescent(SlimeLaunch.LastDescentSeconds),
                Time.time - SlimeLaunch.LandingStartTime);
            var foot = LandedShipPose.ToWorld(round, round.elevatorTransform.InverseTransformPoint(ready[0].RampFootWorld(round)));
            bool mesh = NavMesh.SamplePosition(foot, out _, 12f, NavMesh.AllAreas);
            bool ground = mesh || ProbedGround.Sample(foot, 12f, out _);
            if (LandingProbeWait.ShouldWait(mesh, ProbedGround.Building, ground, budget, ready.Count, round.shipHasLanded))
            {
                if (_probeWaitSince < 0f) _probeWaitSince = Time.time;
                return;
            }
            string reason = mesh ? "nav mesh at ramp" : round.shipHasLanded ? "touchdown" :
                ProbedGround.Building || !ground ? "touchdown budget" : "probe ready";
            if (!BusinessGooAI.SearchBudget.Begin(Time.frameCount, ready.Count)) return;
            if (Run(round, id, ready, budget, waiting, started))
            {
                _doneFor = id;
                LogTiming(reason, (float)(SliceTime.NowMs() - started) / 1000f);
            }
        }

        private static float SinceDescent => Time.time - (LandedShipPose.DescentStarted ? LandedShipPose.DescentStartTime : SlimeLaunch.LandingStartTime);

        private static void LogTiming(string reason, float planning = 0f)
        {
            float elapsed = SinceDescent + planning;
            float waited = _probeWaitSince < 0f ? 0f : Time.time - _probeWaitSince;
            string line = ProbedGround.TimingLine(elapsed, waited, reason);
            ModLog.Debug(line);
        }

        private static int _sumLogged;

        /// <summary>Host only. On the Company moon, one summary line per landing once the walk map and the casino door are known, or 12 s after touchdown.</summary>
        private static void TickSummary(StartOfRound round)
        {
            int id = SlimeLaunch.LandingId;
            if (id == 0 || _sumLogged == id || !round.shipHasLanded || round.currentLevel == null || !ItemPool.IsCompanyScene(round.currentLevel.sceneName)) return;
            if (_sumLandedAt < 0f) _sumLandedAt = Time.time;
            var door = Compat.CasinoWatch.Door();
            bool casino = Compat.CasinoWatch.Present;
            bool ready = ShipWalkMap.Ready && !ShipWalkMap.Building && _sumFor == id && (!casino || door != null);
            if (!ready && Time.time - _sumLandedAt < 12f) return;
            _sumLogged = id;
            _sumLandedAt = -1f;
            int roof = 0;
            foreach (var g in GooSpawner.Live.ToArray())
                if (g != null && g.IsSpawned && (g.IsOnRoof || WaitsForSpot(g))) roof++;
            string how = door == null ? "none" : door.Guess ? "guessed" : "found";
            var c = door != null ? door.Center : Vector3.zero;
            ModLog.Debug(LandingLaunchLines.Gordion(ProbedGround.LastGroundNodes, ShipWalkMap.LastGroundNodes,
                _sumFor == id ? _sumPlaced : 0, _sumFor == id ? _sumTotal : 0, _sumFor == id ? _sumLoose : 0, _sumFor == id ? _roofCount : 0, roof, how, c.x, c.y, c.z));
        }

        /// <summary>One slice of the plan. True when the slimes were launched; false when the search goes on in a later frame.</summary>
        private static bool Run(StartOfRound round, int id, List<BusinessGooAI> list, float budget, List<string> waiting, double started)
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
            using (FrameWatch.Time("landing setup structures")) ForeignStructures.Ensure(round);
            List<(float x, float z, float r)> claimed;
            using (FrameWatch.Time("landing setup discs")) claimed = BusinessGooAI.OutsideDiscs(round, null, list);
            LandingSpotCheck.EnsureFor(id);
            var tally = _planTally;
            var queries = BusinessGooAI.SearchBudget;
            double searchGrant = SliceTime.Grant(SliceTime.LandingPlan);
            double searchStart = SliceTime.NowMs();
            queries.Charge(3); // origin, probe activation and structure scan
            bool haveOrigin = NavMesh.SamplePosition(LandedShipPose.ToWorld(round, ship.InverseTransformPoint(GroundOrigin(round, lead))), out var o, 6f, NavMesh.AllAreas);

            // Dangers that exist now: no landing spot lies within the keep-clear distance of a hive, a listed monster or a turret's front.
            List<DangerZone> dangers;
            using (FrameWatch.Time("landing setup dangers")) dangers = new List<DangerZone>(DangerScan.Zones(SlimeType.Equipment));
            if (dangers.Count > 0 && _slices == 0 && _replans == 0) ModLog.Debug(DangerZones.LandingLine(dangers.Count, DangerZones.Names(dangers)));
            var check = new LandingSpotCheck(round, lead, groundY, haveOrigin, o.position, scale, hmin, hmax, (lf.x, lf.z), (lane.x, lane.y), dangers, tally);

            float firstMax = System.Math.Max(minD, cfg.TooBigLandingMeters.Value);
            float wideMax = SearchLimit(round, cfg, firstMax, hmin, hmax, out string limitCause);
            _frontier = new LandingFrontier(wideMax);
            var claimedLocal = new List<(float x, float z, float r)>(claimed.Count);
            foreach (var cl in claimed)
            {
                var cw = LandedShipPose.ToLocal(round, new Vector3(cl.x, 0f, cl.z));
                claimedLocal.Add((cw.x, cw.z, cl.r));
            }
            RingSpots.TwoPassResult two;
            using (FrameWatch.Time("landing search")) two = RingSpots.PlanTwoPass(radii, hmin, hmax, (lane.x, lane.y), claimedLocal, (c, r) => { bool ok = check.Valid(c, r, false); if (ok) IdleSpotHost.NoteMoon(SlimeLaunch.LandingId, check.GroundOf(c), r); return ok; },
                (c, r) => check.Valid(c, r, true), minD, firstMax, wideMax, WidenStep, Margin, RingSpots.CramGap,
                stop: () => queries.Exhausted || SliceTime.NowMs() - searchStart > searchGrant, aims: AimsOf(round, list), seed: LandingScatter.Seed(SlimeLaunch.LandingId));
            var plan = two.Strict;
            _frontier.Advance(plan.BandCompleted);
            double sliceMs = SliceTime.NowMs() - started;
            SliceTime.Spend(SliceTime.LandingPlan, SliceTime.NowMs() - searchStart);
            _slices++;
            _sliceSumMs += sliceMs;
            _sliceMaxMs = System.Math.Max(_sliceMaxMs, sliceMs);
            float secondsLeft = round.shipHasLanded ? (two.End == RingSpots.SearchEnd.Budget ? 1e6f : 0f) : budget - (float)sliceMs / 1000f;
            var next = LandingPlanSlices.Next(two.End, two.Left, _slices, _replans, secondsLeft, LandingProbeWait.Reserve(n));
            if (next.Action != PlanAction.Launch)
            {
                ModLog.Debug($"Landing plan slice {_slices}: {two.Left} of {n} slimes without a spot, {plan.Rings} rings, scatter reach {plan.Reach:0} m, {check.Points} points, searched to {plan.BandCompleted:0} m, {sliceMs:0} ms; {(next.Action == PlanAction.Replan ? $"limit reached, plans again in {LandingPlanSlices.ReplanDelay:0} s" : "goes on next frame")}.");
                if (next.Action == PlanAction.Replan)
                {
                    _replans++;
                    _slices = 0;
                    _replanAt = Time.realtimeSinceStartup + LandingPlanSlices.ReplanDelay;
                    LandingSpotCheck.ForgetNoGround();
                }
                return false;
            }
            int slicesUsed = _slices, replansUsed = _replans;
            _replanAt = 0f;

            var spots = new Vector3[n];
            var skip = new bool[n];
            var roof = new List<int>();
            for (int i = 0; i < n; i++)
            {
                if (two.Spots[i].HasValue) spots[i] = check.GroundOf(two.Spots[i]!.Value);
                else { skip[i] = true; roof.Add(i); }
            }
            int looseCount = two.LooseCount;
            if (roof.Count > 0)
            {
                ScheduleRoof();
                if (!round.shipHasLanded)
                {
                    // In the descent a slime with no spot keeps its orbit place and tumble. The retry plans for it every second.
                    for (int k = 0; k < roof.Count; k++)
                    {
                        list[roof[k]].KeepOrbitWaiting(id);
                        _waitOrbit.Add(list[roof[k]].NetworkObjectId);
                        ModLog.Debug($"Slime waits in its orbit (too big, {list[roof[k]].Kind}): no landing spot within {wideMax:0} m yet.");
                    }
                }
                else
                {
                    var rr = new float[roof.Count];
                    for (int k = 0; k < rr.Length; k++) rr[k] = radii[roof[k]];
                    var layout = RoofLayout(round, rr, hmin, hmax);
                    for (int k = 0; k < roof.Count; k++)
                    {
                        list[roof[k]].WaitAboveRoof(round, id, layout[k]);
                        ModLog.Debug($"Slime waits above the roof (too big, {list[roof[k]].Kind}): no landing spot within {wideMax:0} m.");
                    }
                }
                if (RoofTally.ShouldWarn(roof.Count)) ModLog.Debug(tally.Warning(roof.Count));
            }

            // Order: the spot nearest the door first; fallback spots last.
            var foot = LandedShipPose.ToWorld(round, lf);
            var order = new List<int>();
            for (int i = 0; i < n; i++) if (!skip[i]) order.Add(i);
            order.Sort((a, b) =>
            {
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
            float planning = (float)(SliceTime.NowMs() - started) / 1000f;
            budget -= planning;
            var delays = DescentLaunch.Schedule(flights, cfg.LaunchStaggerSeconds.Value, budget, out float gap);
            var launchList = new List<(BusinessGooAI slime, Vector3 spot)>(go);
            for (int k = 0; k < go; k++) launchList.Add((list[order[k]], spots[order[k]]));
            _launches = new LaunchQueue<(BusinessGooAI slime, Vector3 spot)>(launchList, delays);
            _launchId = id;
            _launchPlanAt = Time.time;
            _planned = go;
            _sumFor = id; _sumPlaced = go; _sumTotal = n; _sumLoose = looseCount;
            _roofCount = roof.Count;
            float lastLands = 0f;
            for (int k = 0; k < go; k++) lastLands = Mathf.Max(lastLands, delays[k] + flights[k]);
            float expected = TooBigLaunchTiming.ExpectedDescent(SlimeLaunch.LastDescentSeconds);
            float since = Time.time - SlimeLaunch.LandingStartTime + planning;
            string src = ShipHullBox.Source == HullSource.Measured ? "measured" : ShipHullBox.Source == HullSource.LastGood ? "last good" : "default";
            ModLog.Debug(
                $"{LandingLaunchLines.Plan(_present, go, roof.Count, waiting.Count, LandingLaunchLines.Reasons(waiting))}, hull box {hmax.x - hmin.x:0.0} x {hmax.z - hmin.z:0.0} m ({src}), strict pass: sectors {plan.SectorsUsed}/{plan.Sectors}, rings {plan.Rings}, points {check.Points}, searched to {plan.BandCompleted:0} m, farthest spot {plan.FarthestPlaced:0} m (limit {wideMax:0} m, {limitCause}), ended: {next.Reason} ({slicesUsed} slices, {replansUsed} re-plans){(two.LoosePass != null ? $", probe-only pass: sectors {two.LoosePass.SectorsUsed}/{two.LoosePass.Sectors}, rings {two.LoosePass.Rings}, searched to {two.LoosePass.BandSearched:0} m, farthest spot {two.LoosePass.FarthestPlaced:0} m" : "")}, spacing {plan.SpacingUsed:0.0} m, {looseCount} on probe-only spots, spots refused: {tally.Format()}, planned in {_sliceSumMs:0} ms (longest slice {_sliceMaxMs:0} ms), gap {gap:0.00} s, last lands {expected - since - lastLands:0.0} s before expected touchdown.");
            return true;
        }


        /// <summary>The farthest the landing search goes: the wide launch limit, the too-big jump limit when super jump is on, the edge of the ground.</summary>
        private static float SearchLimit(StartOfRound round, GoodForBusiness.Configuration.PluginConfig cfg, float firstMax, (float x, float z) hmin, (float x, float z) hmax) =>
            SearchLimit(round, cfg, firstMax, hmin, hmax, out _);

        private static float SearchLimit(StartOfRound round, GoodForBusiness.Configuration.PluginConfig cfg, float firstMax, (float x, float z) hmin, (float x, float z) hmax, out string cause)
        {
            float wide = System.Math.Max(firstMax, ConfigRules.WideLaunchMeters(cfg.TooBigLaunchMaxMeters.Value, firstMax));
            float edge = GroundEdge(round, hmin, hmax);
            cause = LandingFrontier.LimitCause(wide, cfg.SuperJumpEnabled.Value, cfg.SuperJumpMaxMetersTooBig.Value, edge);
            return System.Math.Max(firstMax, LandingFrontier.LimitOf(wide, cfg.SuperJumpEnabled.Value, cfg.SuperJumpMaxMetersTooBig.Value, edge));
        }

        private static string EndName(RingSpots.SearchEnd end) => end == RingSpots.SearchEnd.AllPlaced ? "all placed" : end == RingSpots.SearchEnd.Limit ? "limit" : "budget or time";

        /// <summary>Host only. Slimes above the roof, or waiting in their orbit, look for a spot again with the same rule as the first plan.</summary>
        private static void RetryRoof(StartOfRound round)
        {
            var wait = new List<BusinessGooAI>();
            foreach (var g in GooSpawner.Live.ToArray())
                if (g != null && g.IsSpawned && (g.IsOnRoof || WaitsForSpot(g))) wait.Add(g);
            if (wait.Count == 0)
            {
                _roofUsed = false;
                return;
            }
            if (!BusinessGooAI.SearchBudget.Begin(Time.frameCount, wait.Count)) return;
            wait.Sort((a, b) => a.NetworkObjectId.CompareTo(b.NetworkObjectId));
            _roofRetries++;
            var cfg = GoodForBusinessPlugin.ModConfig;
            var ship = round.elevatorTransform;
            var lead = wait[0];
            ProbedGround.Ensure(round);
            ShipHullBox.TryGet(round, out var hmin, out var hmax);
            var lf = ship.InverseTransformPoint(lead.RampFootWorld(round));
            var lane = BusinessGooAI.LaneDirOf(lf, hmin, hmax);
            float groundY = LandedShipPose.ToWorld(round, lf).y;
            float minD = cfg.LaunchMinMeters.Value, firstMax = System.Math.Max(minD, cfg.TooBigLandingMeters.Value);
            int landing = SlimeLaunch.LandingId;
            LandingSpotCheck.EnsureFor(landing);
            float wideMax = SearchLimit(round, cfg, firstMax, hmin, hmax);
            if (_frontier == null) _frontier = new LandingFrontier(wideMax);
            var frontier = _frontier;
            float fromBand = frontier.Searched;
            float scale = 1f;
            foreach (var g in wait) scale = Mathf.Max(scale, g.HopScale);
            ForeignStructures.Ensure(round);
            var claimedLocal = new List<(float x, float z, float r)>();
            foreach (var cl in BusinessGooAI.OutsideDiscs(round, null, wait))
            {
                var cw = LandedShipPose.ToLocal(round, new Vector3(cl.x, 0f, cl.z));
                claimedLocal.Add((cw.x, cw.z, cl.r));
            }
            var queries = BusinessGooAI.SearchBudget;
            queries.Charge(3); // origin, probe activation and structure scan
            bool haveOrigin = NavMesh.SamplePosition(LandedShipPose.ToWorld(round, ship.InverseTransformPoint(GroundOrigin(round, lead))), out var o, 6f, NavMesh.AllAreas);
            var tally = new RoofTally();
            var radii = new float[wait.Count];
            for (int i = 0; i < radii.Length; i++) radii[i] = wait[i].LaunchRadius;
            var dangers = new List<DangerZone>(DangerScan.Zones(SlimeType.Equipment));
            var check = new LandingSpotCheck(round, lead, groundY, haveOrigin, o.position, scale, hmin, hmax, (lf.x, lf.z), (lane.x, lane.y), dangers, tally);
            double roofGrant = SliceTime.Grant(SliceTime.RoofRetry);
            double sliceStart = SliceTime.NowMs();
            // The same two-pass rule as the first plan (strict, then probe-only), so a retry never places what the first plan could not.
            var two = RingSpots.PlanTwoPass(radii, hmin, hmax, (lane.x, lane.y), claimedLocal, (c, r) => { bool ok = check.Valid(c, r, false); if (ok) IdleSpotHost.NoteMoon(SlimeLaunch.LandingId, check.GroundOf(c), r); return ok; },
                (c, r) => check.Valid(c, r, true), minD, firstMax, wideMax, WidenStep, Margin, RingSpots.CramGap,
                stop: () => queries.Exhausted || SliceTime.NowMs() - sliceStart > roofGrant, startBand: frontier.Searched, aims: AimsOf(round, wait), seed: LandingScatter.Seed(SlimeLaunch.LandingId, 1));
            frontier.Advance(two.Strict.BandCompleted);
            int moved = 0;
            var still = new List<int>();
            for (int i = 0; i < wait.Count; i++)
            {
                if (!two.Spots[i].HasValue) { still.Add(i); continue; }
                var spot = check.GroundOf(two.Spots[i]!.Value);
                _waitOrbit.Remove(wait[i].NetworkObjectId);
                wait[i].LaunchFromRoof(round, spot);
                moved++;
                ModLog.Debug($"Slime leaves its wait (too big, {wait[i].Kind}): spot at ({two.Spots[i]!.Value.x:0}, {two.Spots[i]!.Value.z:0}), {ShipHull.Distance(two.Spots[i]!.Value, hmin, hmax):0} m from the hull{(two.Loose[i] ? ", probe-only" : "")} (retry {_roofRetries}).");
            }
            if (still.Count == 0) _roofUsed = false;
            if (still.Count > 0 && ModLog.DebugOn)
                ModLog.Debug($"Retry {_roofRetries}: {still.Count} slimes still wait; searched {fromBand:0} m to {frontier.Searched:0} m (limit {frontier.Limit:0} m), {two.Strict.Rings} rings, {check.Points} points, ended: {EndName(two.End)}; spots refused: {tally.Format()}.");
            if (still.Count > 0 && frontier.TakeLimitLog())
                ModLog.Debug($"Landing spot search reached its limit at {frontier.Limit:0} m: {still.Count} slimes still wait. It retries every {RoofRetry.SlowSeconds:0} s now.");
            // Last resort: a slime must never hang in the air for the whole visit. It comes down to the nearest ground it can stand on.
            if (round.shipHasLanded && still.Count > 0 && LastResortSpots.Due(frontier.AtLimit, Time.realtimeSinceStartup - _waitSince))
            {
                var stuck = new List<BusinessGooAI>();
                foreach (int i in still) stuck.Add(wait[i]);
                LastResort(round, stuck, hmin, hmax, (lf.x, lf.z), (lane.x, lane.y));
                still.Clear(); // every one of them came down or launched
                _roofUsed = false;
            }
            // At touchdown, roof slots replace the waiting orbits until a later retry or take-off.
            if (round.shipHasLanded && still.Count > 0)
            {
                var orbiters = new List<BusinessGooAI>();
                foreach (int i in still) if (!wait[i].IsOnRoof) orbiters.Add(wait[i]);
                if (orbiters.Count > 0) PlaceAllOnRoof(round, SlimeLaunch.LandingId, orbiters);
            }
        }

        /// <summary>
        /// Host only. Each stuck slime takes the nearest probed ground that passes the hop's floor test, however far from the hull
        /// (the hull band and the search limit do not apply). With no ground at all it glides to the deck.
        /// </summary>
        private static void LastResort(StartOfRound round, List<BusinessGooAI> stuck, (float x, float z) hmin, (float x, float z) hmax,
            (float x, float z) lf, (float x, float z) lane)
        {
            ProbedGround.Ensure(round);
            ForeignStructures.Ensure(round);
            var centre = LandedShipPose.ToWorld(round, new Vector3((hmin.x + hmax.x) * 0.5f, 0f, (hmin.z + hmax.z) * 0.5f));
            var near = ProbedGround.GroundNear(centre, 200f);
            var cells = new List<(float x, float y, float z, float d)>(near.Count);
            foreach (var c in near)
            {
                var l = LandedShipPose.ToLocal(round, new Vector3(c.x, 0f, c.z));
                cells.Add((c.x, c.y, c.z, ShipHull.Distance((l.x, l.z), hmin, hmax)));
            }
            cells.Sort((a, b) => a.d.CompareTo(b.d));
            var cand = new List<(float x, float z)>(cells.Count);
            foreach (var c in cells) cand.Add((c.x, c.z));
            var radii = new float[stuck.Count];
            for (int i = 0; i < radii.Length; i++) radii[i] = stuck[i].LaunchRadius;
            var claimed = BusinessGooAI.OutsideDiscs(round, null, stuck);
            var pick = LastResortSpots.Assign(radii, cand, Margin, (i, k) =>
            {
                var c = cells[k];
                float r = radii[i];
                var p = SnapToFloor(round, new Vector3(c.x, c.y, c.z));
                if (c.d < r + 1f) return false;
                if (!HopTargets.IsClear((p.x, p.z), r, claimed)) return false;
                var l = LandedShipPose.ToLocal(round, new Vector3(p.x, 0f, p.z));
                if (DoorLane.Blocks((l.x, l.z), lf, lane, r)) return false;
                if (ForeignStructures.Blocks(p, r) || GoodForBusinessAPI.IsWanderBlocked(p) || WaterSurface.TryFind(p, p.y, out _)) return false;
                if (stuck[i].BodyBlockedAtRadius(p, r)) return false;
                return HopFloorProbe.Passes(round, p, stuck[i].HopScale, null, "last resort", out _);
            });
            for (int i = 0; i < stuck.Count; i++)
            {
                var g = stuck[i];
                _waitOrbit.Remove(g.NetworkObjectId);
                if (pick[i] >= 0)
                {
                    var c = cells[pick[i]];
                    var spot = SnapToFloor(round, new Vector3(c.x, c.y, c.z));
                    claimed.Add((spot.x, spot.z, radii[i]));
                    g.LaunchFromRoof(round, spot);
                    ModLog.Info($"Slime comes down from the roof (too big, {g.Kind}): last resort, nearest ground {c.d:0} m from the hull.");
                }
                else
                {
                    g.ComeDownToDeck(round);
                    ModLog.Info($"Slime comes down from the roof (too big, {g.Kind}): no ground found, glides to the deck.");
                }
            }
        }

        /// <summary>Host only. The waiters in orbit at touchdown, plus those already above the roof, take their roof ring slots.</summary>
        private static void PlaceAllOnRoof(StartOfRound round, int id, List<BusinessGooAI> orbiters)
        {
            if (!ShipHullBox.TryGet(round, out var hmin, out var hmax)) { hmin = (-12f, -11f); hmax = (11f, 10.7f); }
            var all = new List<BusinessGooAI>(orbiters);
            foreach (var g in GooSpawner.Live.ToArray())
                if (g != null && g.IsSpawned && g.IsOnRoof && !all.Contains(g)) all.Add(g);
            var radii = new float[all.Count];
            for (int i = 0; i < radii.Length; i++) radii[i] = all[i].LaunchRadius;
            var layout = RoofLayout(round, radii, hmin, hmax);
            for (int i = 0; i < all.Count; i++) { _waitOrbit.Remove(all[i].NetworkObjectId); all[i].WaitAboveRoof(round, id, layout[i]); }
            _roofCount += orbiters.Count;
            ModLog.Debug($"{orbiters.Count} slimes still have no spot at touchdown and wait above the roof; {all.Count} above the roof now.");
        }

        /// <summary>Ship-local aims of the slimes that have a place to be (a Casino Slime: the casino entrance). Null for the others.</summary>
        private static (float x, float z)?[] AimsOf(StartOfRound round, IReadOnlyList<BusinessGooAI> slimes)
        {
            var res = new (float x, float z)?[slimes.Count];
            for (int i = 0; i < res.Length; i++)
            {
                var a = slimes[i].CasinoAimWorld();
                if (!a.HasValue) continue;
                var l = LandedShipPose.ToLocal(round, new Vector3(a.Value.x, 0f, a.Value.z));
                res[i] = (l.x, l.z);
            }
            return res;
        }

        /// <summary>Host only. Lays out the roof ring for these radii: ship-local, relative to the orbit centre.</summary>
        private static ShellOrbit[] RoofLayout(StartOfRound round, IReadOnlyList<float> radii, (float x, float z) hmin, (float x, float z) hmax)
        {
            var centre = OrbitFloatHost.Centre(round);
            float top = ShipHullBox.TryGetTop(round, out float t) ? t : centre.y + 6f;
            float half = Mathf.Sqrt((hmax.x - hmin.x) * (hmax.x - hmin.x) + (hmax.z - hmin.z) * (hmax.z - hmin.z)) * 0.5f;
            return RoofRing.Layout(radii, top - centre.y, half, OrbitFloat.Gap);
        }

        /// <summary>Host only. One more slime found no spot late: every slime above the roof, this one included, gets a new slot.</summary>
        public static void PlaceOnRoof(StartOfRound round, int id, BusinessGooAI late)
        {
            if (!ShipHullBox.TryGet(round, out var hmin, out var hmax)) { hmin = (-12f, -11f); hmax = (11f, 10.7f); }
            var all = new List<BusinessGooAI>();
            foreach (var g in GooSpawner.Live.ToArray())
                if (g != null && g.IsSpawned && g != late && g.IsOnRoof) all.Add(g);
            all.Add(late);
            var radii = new float[all.Count];
            for (int i = 0; i < radii.Length; i++) radii[i] = all[i].LaunchRadius;
            ScheduleRoof();
            var layout = RoofLayout(round, radii, hmin, hmax);
            for (int i = 0; i < all.Count; i++) all[i].WaitAboveRoof(round, id, layout[i]);
            _roofCount++;
            ModLog.Debug($"Slime waits above the roof (too big, {late.Kind}): no ground it can hop from; {all.Count} above the roof now.");
        }

        /// <summary>Host only. At take-off (and in the ship phase) the slimes above the roof let go, and the chain takes them.</summary>
        private static void ReleaseRoof(StartOfRound round)
        {
            if (!_roofUsed || (!round.shipIsLeaving && !round.inShipPhase)) return;
            _roofUsed = false;
            _waitOrbit.Clear();
            foreach (var g in GooSpawner.Live.ToArray())
                if (g != null && g.IsSpawned && g.IsOnRoof) g.EndRoofWait(round);
        }

        private static Vector3 GroundOrigin(StartOfRound round, BusinessGooAI lead) =>
            round.groundOutsideShipSpawnPosition != null ? round.groundOutsideShipSpawnPosition.position : lead.RampFootWorld(round);

        private static float Flat(Vector3 a, Vector3 b)
        {
            float dx = a.x - b.x, dz = a.z - b.z;
            return Mathf.Sqrt(dx * dx + dz * dz);
        }

        /// <summary>A slime rests on the floor a ray finds under its spot, not on a height taken from the ship or the grid.</summary>
        internal static Vector3 SnapToFloor(StartOfRound round, Vector3 p)
        {
            foreach (var h in Physics.RaycastAll(p + Vector3.up * 3f, Vector3.down, 6f, FloorMask.Of(round), QueryTriggerInteraction.Ignore))
            {
                if (h.normal.y < 0.7f || Mathf.Abs(h.point.y - p.y) > 1f) continue;
                var f = BuildingProbe.FactsOf(h.collider, null, round);
                if (f.IsShip || f.IsCreature || f.IsItem || f.IsSlime || f.IsOwn || f.IsTrigger) continue;
                if (h.point.y < p.y) p.y = h.point.y; // the lowest floor within a metre of the grid's height: the dock under a rail
            }
            return p;
        }
    }
}
