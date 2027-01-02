using System.Collections.Generic;
using GoodForBusiness.Core;
using GoodForBusiness.Logic;
using GoodForBusiness.Patches;
using Unity.Netcode;
using UnityEngine;
using UnityEngine.AI;

namespace GoodForBusiness.Slimes
{
    /// <summary>
    /// The super jump: a grown or too-big slime squeezes down, goes boing and flies to a far place in one big arc.
    /// The host decides and finds the landing spot. Every peer plays the same wind-up, boing, arc and landing from one RPC.
    /// </summary>
    public partial class BusinessGooAI
    {
        private float _superJumpReadyAt;
        private bool _travelJump;
        private float _travelUntil;
        /// <summary>Why the last TrySuperJump call refused (empty when it started a flight). The bridge crossing logs it once.</summary>
        private string _superJumpWhy = "";
        private static readonly List<float> SuperJumpStarts = new List<float>();
        private static readonly List<float> BoingTimes = new List<float>();
        private AudioClip? _boingClip, _thudClip;
        private float _boingHz;

        private float JumpReach
        {
            get
            {
                if (!SuperJumpOn || InFacility || IsAway || IsFloating || _sync == null || !_sync.Grown.Value) return 0f;
                var cfg = GoodForBusinessPlugin.ModConfig;
                return IsTooBig ? cfg.SuperJumpMaxMetersTooBig.Value : cfg.SuperJumpMaxMeters.Value;
            }
        }

        private List<(float x, float z)> BesideAim(Vector3 target)
            => HelperJump.BesideRing(Flat2(target), Flat2(transform.position), TargetRadius);

        private static bool SuperJumpOn => GoodForBusinessPlugin.ModConfig.SuperJumpEnabled.Value;

        private float _lastWindUp;

        internal SuperJumpCharge ChargeFor(StartOfRound round, float meters, bool urgent, float? limit = null)
        {
            if (!SuperJumpOn || round.shipIsLeaving || ShipRecall.Active) return default; // take-off and recall: no charge
            var cfg = GoodForBusinessPlugin.ModConfig;
            return new SuperJumpCharge(meters, cfg.SuperJumpMinMeters.Value, cfg.SuperJumpFullChargeMeters.Value,
                limit ?? (IsTooBig ? cfg.SuperJumpMaxMetersTooBig.Value : cfg.SuperJumpMaxMeters.Value),
                cfg.SuperJumpWindUpSeconds.Value, cfg.SuperJumpMaxWindUpSeconds.Value,
                urgent || Fleeing);
        }

        private static int MaxSizeStage() =>
            SizeStages.MaxStage(SizeStages.ParseCosts(Configuration.SessionSettings.Get(GoodForBusinessPlugin.ModConfig.StageGrowthCosts)));

        /// <summary>Host only. Sends one flight. Every flight of the mod goes through here, so all share the move and the log line.</summary>
        private void SendLaunch(Vector3 from, Vector3 to, float duration, float peak, float delay, bool local, bool route, Vector3 via1, Vector3 via2, SuperJumpCharge charge, string reason, bool travel = false, bool aboard = false)
        {
            // Only a travel jump carries on from where it lands. Any other flight clears a stale flag, so it never skips its own landing rules.
            ModFault.Crumb(CrumbKind.SuperJump, this, SuperJumpOn ? "launch super" : "launch plain", SizeStage.Value, (int)(Vector3.Distance(from, to) * 10f));
            _lastWindUp = charge.Seconds;
            _travelJump = travel;
            _travelUntil = Time.time + delay + charge.Seconds + duration + 3f;
            if (!SuperJumpOn)
            {
                LaunchClientRpc(from, to, duration, peak, delay, local, route, via1, via2);
                return;
            }
            if (DebugOn)
                ModLog.Debug(SuperJumpLog.Line(Kind.ToString(), SizeStage.Value, reason, (from.x, from.y, from.z), (to.x, to.y, to.z), Flat(from, to), duration, charge.Seconds));
            float hz = SuperJumpBoing.BaseHz(SizeStage.Value, MaxSizeStage());
            SuperJumpClientRpc(from, to, duration, peak, delay, local, route, via1, via2, charge.Seconds, hz, charge.Strength, aboard);
        }

        [ClientRpc]
        private void SuperJumpClientRpc(Vector3 from, Vector3 to, float duration, float peak, float delay, bool local, bool route, Vector3 via1, Vector3 via2, float windUp, float hz, float strength, bool aboard)
        {
            try
            {
                ModFault.Crumb(CrumbKind.Rpc, this, "SuperJumpClientRpc", (int)(Vector3.Distance(from, to) * 10f));
                _boingHz = hz;
                SlimeLaunch.Begin(_sync!, this, from, to, duration, peak, delay, local, route, via1, via2, windUp, true, strength, aboard);
            }
            catch (System.Exception faultEx)
            {
                ModFault.Report("BusinessGooAI.SuperJumpClientRpc", faultEx, this);
            }
        }

        /// <summary>Every peer. The boing at the start of the arc.</summary>
        internal void PlayBoing(float strength)
        {
            if (creatureSFX == null || !LaunchSoundGate.Allow(BoingTimes, Time.time)) return;
            float hz = _boingHz > 0f ? _boingHz : SuperJumpBoing.BaseHz(SizeStage.Value, MaxSizeStage());
            if (_boingClip == null)
            {
                var data = SuperJumpBoing.Samples(hz);
                _boingClip = AudioClip.Create("GfbSuperJumpBoing", data.Length, 1, SuperJumpBoing.SampleRate, false);
                _boingClip.SetData(data, 0);
            }
            creatureSFX.PlayOneShot(_boingClip, (0.75f + 0.25f * strength) * SuperJumpBoing.Volume(GoodForBusinessPlugin.ModConfig.SuperJumpSoundVolume.Value));
        }

        /// <summary>Every peer. The soft thud of the landing.</summary>
        internal void PlayThud()
        {
            if (creatureSFX == null || !LaunchSoundGate.Allow(BoingTimes, Time.time)) return;
            float hz = _boingHz > 0f ? _boingHz : SuperJumpBoing.BaseHz(SizeStage.Value, MaxSizeStage());
            if (_thudClip == null)
            {
                var data = SuperJumpBoing.ThudSamples(hz);
                _thudClip = AudioClip.Create("GfbSuperJumpThud", data.Length, 1, SuperJumpBoing.SampleRate, false);
                _thudClip.SetData(data, 0);
            }
            creatureSFX.PlayOneShot(_thudClip, SuperJumpBoing.Volume(GoodForBusinessPlugin.ModConfig.SuperJumpSoundVolume.Value));
        }

        // One scene scan per second, shared by every slime. The super jump search ran FindObjectsOfType on each call.
        private static Landmine[] _mineCache = System.Array.Empty<Landmine>();
        private static float _mineCacheAt = -100f;
        private static Landmine[] MineList()
        {
            if (Time.time - _mineCacheAt >= 1f || Time.time < _mineCacheAt)
            {
                _mineCacheAt = Time.time;
                _mineCache = Object.FindObjectsOfType<Landmine>();
            }
            return _mineCache;
        }

        /// <summary>The point is on the ship: in the room box, or on a ship floor of the walk map (a second deck lies outside the box).</summary>
        private bool IsAboardPoint(StartOfRound round, Vector3 p) =>
            InShip(round, p) || (ShipWalkMap.Ready && ShipWalkMap.OnMap(p, out var kind) && kind == FloorKind.Ship);

        private void LogAboard(string line, string reason)
        {
            if (DebugOn) ModLog.DebugRepeat("aboard|" + NetworkObjectId + "|" + reason, line);
        }

        /// <summary>The nearest ceiling above the point, in metres above it. 30 when the sky is open.</summary>
        private float CeilingGap(StartOfRound round, Vector3 p)
        {
            float best = 30f;
            foreach (var h in Physics.RaycastAll(p + Vector3.up * 0.2f, Vector3.up, 30f, round.collidersAndRoomMaskAndDefault, QueryTriggerInteraction.Ignore))
                if (!h.collider.transform.IsChildOf(transform)) best = Mathf.Min(best, h.distance + 0.2f);
            return best;
        }

        /// <summary>An aboard flight is blocked when anything touches the body, or a deck, a roof or a beam lies over the body top.</summary>
        private bool AboardArcBlocked(StartOfRound round, (float x, float y, float z) s, float arcR, Vector3 from, Vector3 to, out string blocker)
        {
            blocker = "";
            float dFrom = Mathf.Sqrt((s.x - from.x) * (s.x - from.x) + (s.z - from.z) * (s.z - from.z));
            float dTo = Mathf.Sqrt((s.x - to.x) * (s.x - to.x) + (s.z - to.z) * (s.z - to.z));
            if (dFrom < 2f * arcR + 1f || dTo < 2f * arcR + 1f) return false; // the floor at both ends
            var p = new Vector3(s.x, s.y + arcR, s.z);
            foreach (var col in Physics.OverlapSphere(p, arcR, round.collidersAndRoomMaskAndDefault, QueryTriggerInteraction.Ignore))
                if (!col.transform.IsChildOf(transform)) { blocker = col.name; return true; }
            float gap = CeilingGap(round, new Vector3(s.x, s.y, s.z));
            if (!AboardJump.UnderCeiling(new[] { (s.y, s.y + gap) })) { blocker = "the deck above"; return true; }
            return false;
        }

        private (float? y, SpotReject why) AboardSpotProbe((float x, float z) p, float guessY, float r)
        {
            if (!ShipWalkMap.Ready || !ShipWalkMap.FloorAt(new Vector3(p.x, guessY, p.z), guessY, 1f, out float y)) return (null, SpotReject.NoFloor);
            var g = new Vector3(p.x, y, p.z);
            if (!ShipWalkMap.OnMap(g, out var kind) || kind != FloorKind.Ship || ShipWalkMap.OverlapsOpening(g, r)) return (null, SpotReject.NoFloor);
            if (!ShipClearance.IsBodyClear(g, g.y, r, TargetProbe, transform, out _, ShipWalkMap.StepAllowance)) return (null, SpotReject.Body);
            return (g.y, SpotReject.None);
        }

        private void RefuseSuperJump(string reason, string tally = "")
        {
            if (DebugOn) ModLog.DebugRepeat("superjump|" + NetworkObjectId + "|" + reason,
                SuperJumpLog.RefusedLine(Kind.ToString(), reason, tally));
        }

        /// <summary>The walk length along the path corners, or the straight distance when there is no path.</summary>
        private float RouteMeters(Vector3 from, Vector3 to)
        {
            var corners = PathCorners(from, to);
            if (corners == null || corners.Count < 2) return Flat(from, to);
            float sum = 0f;
            for (int i = 1; i < corners.Count; i++)
            {
                float dx = corners[i].x - corners[i - 1].x, dz = corners[i].z - corners[i - 1].z;
                sum += Mathf.Sqrt(dx * dx + dz * dz);
            }
            return sum;
        }

        /// <summary>
        /// Host only. A voluntary super jump to <paramref name="destination"/> (a place near an item, a body, a player, a door). True when the flight started.
        /// False means the slime walks as before; the reason is logged with debug logging on.
        /// </summary>
        internal bool TrySuperJump(StartOfRound round, Vector3 destination, string reason, bool routeBlocked = false, bool beeTrip = false,
            IReadOnlyList<(float x, float z)>? candidates = null, List<(float x, float z, float r)>? extraDiscs = null, bool forced = false,
            float? maxMeters = null, bool rescue = false, bool urgent = false)
        {
            _superJumpWhy = "";
            if (!IsServer || !SuperJumpOn) return false;
            if (_refusalsSeen != JumpRefusalsReset) { _refusalsSeen = JumpRefusalsReset; _refusals.Reset(); }
            if (!forced && _refusals.IsHeld(destination.x, destination.z, Time.time))
            {
                _superJumpWhy = "on foot: same refusal repeated";
                return false;
            }
            if (!BeginSearch(out var turn)) return false;
            using var search = turn;
            bool started = TrySuperJumpCore(round, destination, reason, routeBlocked, beeTrip, candidates, extraDiscs, forced, maxMeters, rescue, urgent);
            if (started) _refusals.Clear(destination.x, destination.z);
            else if (!DriveDeadline.Expired) NoteRefusal(destination);
            return started;
        }

        /// <summary>Counts a refusal. On a change of plan, logs one line.</summary>
        private void NoteRefusal(Vector3 dest)
        {
            var before = _refusals.PlanFor(dest.x, dest.z, Time.time);
            var after = _refusals.Note(dest.x, dest.z, _superJumpWhy, Time.time);
            if (after != before && DebugOn) ModLog.Debug(JumpRefusals.PlanLine(Kind.ToString(), _superJumpWhy, after));
        }

        private bool TrySuperJumpCore(StartOfRound round, Vector3 destination, string reason, bool routeBlocked, bool beeTrip,
            IReadOnlyList<(float x, float z)>? candidates, List<(float x, float z, float r)>? extraDiscs, bool forced, float? maxMeters, bool rescue, bool urgent)
        {
            var cfg = GoodForBusinessPlugin.ModConfig;
            var pos = transform.position;
            if (_sync == null || !_sync.Grown.Value || _hopper == null || _hopper.IsHopping || SlimeLaunch.IsLaunching(_sync) || isEnemyDead || Captured || IsFloating || (IsAway && !beeTrip) || round.elevatorTransform == null) return false;
            if (FacilitySide.Crosses(InFacility, GooSpawner.InFacilityAt(destination)))
            {
                _superJumpWhy = "CrossesFacility";
                RefuseSuperJump(_superJumpWhy);
                return false;
            }
            float straight = Flat(pos, destination);
            if (straight < 2f * TargetRadius + 1f)
            {
                _superJumpWhy = "too close";
                return false;
            }
            bool startAboard = !IsTooBig && !InFacility && (IsAboard(round) || IsAboardPoint(round, pos));
            bool destAboard = !IsTooBig && IsAboardPoint(round, destination);
            var aboardVerdict = AboardJump.Decide(startAboard, destAboard, rescue);
            if (aboardVerdict == AboardVerdict.Hop)
            {
                // Both ends aboard and nothing urgent: it hops. A long walk, a blocked route or a stuck timer never allow the jump.
                _superJumpWhy = "aboard: " + AboardJump.HopReason;
                LogAboard(SuperJumpLog.AboardRefusedLine(Kind.ToString(), AboardJump.HopReason + " (" + reason + ")"), "hop");
                return false;
            }
            bool aboardJump = aboardVerdict == AboardVerdict.Allowed;
            float monster = NearestMonster(out var who);
            bool attacked = who != null && IsThreat(who, new ThreatSets(GoodForBusinessPlugin.ModConfig)) && monster <= SlimeCombat.Reach(who.enemyType != null ? who.enemyType.enemyName : null) + 3f;
            var input = new SuperJumpInput
            {
                Enabled = true,
                Size = IsTooBig ? SuperJumpSize.TooBig : SuperJumpSize.Grown,
                InFacility = InFacility,
                UnderAttack = attacked,
                CooldownLeft = SuperJumpCooldown.Left(Time.time, _superJumpReadyAt),
                RouteMeters = straight > cfg.SuperJumpMinMeters.Value ? RouteMeters(pos, destination) : straight,
                StraightMeters = straight,
                RouteBlocked = routeBlocked,
                StuckSeconds = _stuck.StuckSeconds(Time.time),
                MinMeters = cfg.SuperJumpMinMeters.Value,
                MaxMeters = maxMeters ?? (IsTooBig ? cfg.SuperJumpMaxMetersTooBig.Value : cfg.SuperJumpMaxMeters.Value),
                Forced = forced,
            };
            var go = SuperJumpRules.Decide(input);
            if (go != SuperJumpGo.Go)
            {
                _superJumpWhy = SuperJumpRules.Reason(go);
                if (go == SuperJumpGo.TooFar || go == SuperJumpGo.UnderAttack) RefuseSuperJump(SuperJumpRules.Reason(go));
                // A refusal with no retry time would run the route calculation again on every hop tick.
                if (go == SuperJumpGo.TooFar || go == SuperJumpGo.UnderAttack || go == SuperJumpGo.Near) _superJumpReadyAt = Mathf.Max(_superJumpReadyAt, Time.time + SuperJumpCooldown.RetrySeconds);
                return false;
            }
            if (!forced && !SuperJumpCooldown.GateOpen(SuperJumpStarts, Time.time))
            {
                _superJumpWhy = "jump gate busy";
                _superJumpReadyAt = Time.time + SuperJumpCooldown.RetrySeconds;
                return false;
            }

            float r = TargetRadius;
            var dest = destination;
            bool destIsAboard = !aboardJump && (IsTooBig ? round.shipInnerRoomBounds != null && round.shipInnerRoomBounds.bounds.Contains(dest) : IsAboardPoint(round, dest));
            if (destIsAboard && ShipWalkMap.Ready && SlimeThrow.RetargetsAboardGoal(CarrierJump.IsCarryHome(reason), IsTooBig, startAboard, true))
            {
                // A carrier's goal is on the ship. It lands on the ground at the foot of the way in, then walks or hops up to the doorway.
                var foot = ShipWalkMap.GroundEnd;
                if (!IsAboardPoint(round, foot))
                {
                    dest = foot;
                    destIsAboard = false;
                    LogAboard("Slime super jump (" + Kind + "): the goal is aboard; it lands at the foot of the way in instead.", "retarget");
                }
            }
            if (destIsAboard)
            {
                _superJumpWhy = "the destination is aboard";
                RefuseSuperJump(_superJumpWhy);
                _superJumpReadyAt = Time.time + SuperJumpCooldown.RetrySeconds;
                return false;
            }
            var slimes = aboardJump ? SlimeHopper.CollectDiscs(transform, dest.y) : OutsideDiscs(round, this);
            var discs = rescue ? new List<(float x, float z, float r)>() : slimes;
            if (round.allPlayerScripts != null)
                foreach (var pl in round.allPlayerScripts)
                    if (pl != null && pl.isPlayerControlled && !pl.isPlayerDead) discs.Add((pl.transform.position.x, pl.transform.position.z, 0.6f));
            if (extraDiscs != null) discs.AddRange(extraDiscs);
            var cands = rescue ? HelperJump.RescueRing(Flat2(dest), r) : candidates ?? SuperJumpSpots.Candidates((dest.x, dest.z), r);
            if (_refusals.PlanFor(destination.x, destination.z, Time.time) == JumpPlan.Wider)
            {
                cands = SuperJumpSpots.Widened(cands, (dest.x, dest.z), r, rescue);
            }
            var mines = MineList();
            float arcR = Squeeze.ArcRadius(r, cfg.SqueezeMinOpening.Value);
            bool aboard = IsAboard(round);
            float aboardGap = 0f;
            Vector3 landing = default;
            float[] peaks = System.Array.Empty<float>();
            int idx = -1;
            string blocker = "";
            var misses = new List<string>();
            int overlapChecks = 0;
            // Distance up to whatever roofs the point, so a long arc stays under it. Nothing within the cap is no limit.
            float UpClear(Vector3 p) =>
                Physics.Raycast(p + Vector3.up * 0.5f, Vector3.up, out var up, SuperJumpArc.SkyRay, round.collidersAndRoomMaskAndDefault, QueryTriggerInteraction.Ignore)
                    ? up.distance + 0.5f : float.PositiveInfinity;
            bool ClearArc((float x, float y, float z) s)
            {
                landing = new Vector3(s.x, s.y, s.z);
                if (ShipDoorGate.Blocks(round, pos, landing, DoorCross.Launch)) { misses.Add("ship door shut"); return false; }
                float f = Flat(pos, landing);
                if ((rescue || candidates != null) && f > input.MaxMeters) { misses.Add("landing beyond jump range"); return false; }
                if (aboardJump)
                {
                    // Ship colliders count. The body top stays under the deck or roof over every sample.
                    aboardGap = Mathf.Min(CeilingGap(round, pos), CeilingGap(round, landing), CeilingGap(round, (pos + landing) * 0.5f));
                    peaks = AboardJump.Peaks(f, pos.y, landing.y, aboardGap);
                    if (peaks.Length == 0) { misses.Add($"{f:0.0} m, the deck above leaves {aboardGap:0.0} m"); return false; }
                    var aland = landing;
                    idx = LadderJump.FirstClearPeak(T3(pos), (landing.x, landing.y, landing.z), peaks, q =>
                    {
                        bool b = AboardArcBlocked(round, q, arcR, pos, aland, out string name);
                        if (b) blocker = name;
                        return b;
                    }, SuperJumpArc.Samples(f));
                    if (idx >= 0) return true;
                    misses.Add($"{f:0.0} m, {peaks.Length} low peaks, blocked by {blocker}");
                    return false;
                }
                float clearance = float.PositiveInfinity;
                if (f > SuperJumpArc.CeilingCheckMeters)
                    clearance = SuperJumpArc.Clearance(pos.y + UpClear(pos), landing.y + UpClear(landing), pos.y, landing.y, arcR);
                peaks = SuperJumpArc.Peaks(f, pos.y, landing.y, clearance);
                if (peaks.Length == 0) { misses.Add($"{f:0.0} m, no room under the sky or a roof"); return false; }
                var land = landing;
                idx = LadderJump.FirstClearPeak(T3(pos), (landing.x, landing.y, landing.z), peaks, q =>
                {
                    if (DriveDeadline.Expired || ++overlapChecks > SuperJumpArc.MaxOverlapChecks) { blocker = "arc check budget"; return true; }
                    bool b = SuperJumpArcBlocked(round, q, arcR, pos, land, aboard, out string name);
                    if (b) blocker = name;
                    return b;
                }, SuperJumpArc.Samples(f));
                if (idx >= 0) return true;
                misses.Add($"{f:0.0} m, {peaks.Length} peaks to {peaks[peaks.Length - 1]:0} m, blocked by {blocker}");
                return false;
            }

            // Check the arc as each rescue spot passes, so blocked arcs cannot exhaust the six normal picks.
            var pick = SuperJumpSpots.Pick(cands, r, discs, p => aboardJump ? AboardSpotProbe(p, dest.y, r) : SpotProbe(round, p, dest.y, r, mines, rescue),
                rescueSlimes: rescue ? slimes : null, clearArc: rescue ? ClearArc : null);
            if (DriveDeadline.Expired) return false;
            if (!pick.Found && misses.Count == 0)
            {
                _superJumpWhy = "no clear landing spot";
                _superJumpReadyAt = Time.time + SuperJumpCooldown.RetrySeconds;
                if (aboardJump) LogAboard(SuperJumpLog.AboardRefusedLine(Kind.ToString(), "no clear landing spot near the destination (" + pick.Counts() + ")"), "landing");
                else RefuseSuperJump("no clear landing spot near the destination", pick.Counts());
                return false;
            }
            if (!rescue)
            {
                foreach (var spot in pick.Spots)
                    if (DriveDeadline.Expired || ClearArc(spot)) break;
            }
            if (DriveDeadline.Expired) return false;
            if (idx < 0)
            {
                string details = string.Join("; ", misses.GetRange(0, Mathf.Min(misses.Count, SuperJumpSpots.MaxPicks)));
                if (misses.Count > SuperJumpSpots.MaxPicks) details += $"; {misses.Count} arcs refused in total";
                _superJumpWhy = "no clear arc: " + details;
                _superJumpReadyAt = Time.time + SuperJumpCooldown.RetrySeconds;
                if (aboardJump) LogAboard(SuperJumpLog.AboardRefusedLine(Kind.ToString(), "no clear arc: " + details), "arc");
                else RefuseSuperJump("no clear arc", details);
                return false;
            }
            if (rescue)
            {
                bool wide = pick.Tried > HelperJump.BesideCount;
                string line = SuperJumpLog.RescueSpotLine(T3(landing), Flat(dest, landing), pick.Waived, wide);
                ModLog.DebugEvery(line);
            }
            if (FacilitySide.Crosses(InFacility, GooSpawner.InFacilityAt(landing)))
            {
                _superJumpWhy = "CrossesFacility";
                RefuseSuperJump(_superJumpWhy);
                return false;
            }
            SuperJumpCooldown.GateAllow(SuperJumpStarts, Time.time); // the start takes a slot
            DropRiders("base super jump");
            float flat = Flat(pos, landing);
            float duration = SuperJumpArc.Duration(flat);
            var charge = ChargeFor(round, flat, rescue || forced || urgent, input.MaxMeters);
            float windUp = charge.Seconds;
            _superJumpReadyAt = Time.time + windUp + duration + SuperJumpCooldown.Wait(cfg.SuperJumpCooldownSeconds.Value, (float)_rng.NextDouble());
            _launchInward = false;
            _launchTo = landing;
            _stuck.NoteHop();
            if (rescue)
            {
                // Give neighbours a separation tick even when a wide landing is outside the cut-down range.
                _rLandingUntil = Time.time + windUp + duration + 1.5f;
                _plan.SetGoal(Flat2(dest), false);
            }
            if (!beeTrip) _plan.HopStarted();
            NoteMove(pos, landing, DoorCross.Launch);
            if (aboardJump)
            {
                LogAboard(SuperJumpLog.AboardAllowedLine(Kind.ToString(), AboardJump.AllowedReason(reason), aboardGap - peaks[idx]), "allowed");
                // Ship-local, so every peer plays the same arc between the same ship points and lands on the aimed floor.
                SendLaunch(pos, landing, duration, peaks[idx], 0f, true, false, default, default, charge, reason, !beeTrip, true);
                return true;
            }
            SendLaunch(pos, landing, duration, peaks[idx], 0f, false, false, default, default, charge, reason, !beeTrip);
            return true;
        }

        internal bool TryCarrierJump(StartOfRound round, Vector3 to, CarrierLeg leg, string target,
            bool ownsTarget = true, bool covered = false, int load = 0, bool routeBlocked = false, bool beeTrip = false)
        {
            if (!CarrierJump.CanStart(leg, ownsTarget, covered, load, InFacility)) return false;
            return TrySuperJump(round, to, CarrierJump.Reason(leg, target), routeBlocked, beeTrip);
        }

        internal Vector3 CarrierJumpHome(StartOfRound round) =>
            IsTooBig ? PorterHome(round) : ShipWalkMap.Ready ? ShipWalkMap.GroundEnd : RampFoot(round);

        /// <summary>The slime stands on the ship floor or the ramp (the walk map calls the ramp ship floor). Never true for a too-big slime.</summary>
        internal bool OnDeckOrRamp(StartOfRound round) => !IsTooBig && (IsAboard(round) || IsAboardPoint(round, transform.position));

        /// <summary>Host only. Called before each walking hop: a far goal, a blocked route or a stuck slime takes the super jump instead.</summary>
        private bool TrySuperJumpTravel(StartOfRound round, Vector3 pos)
        {
            if (!SuperJumpOn || InFacility || CasinoIndoors(pos) || ShipRecall.Active || _plan.Mode == TravelMode.Resting || Time.time < _superJumpReadyAt) return false;
            if (IdleAboard(round) || CrowdResting(round)) return false;
            // The job supplies its own landing ring. Never retry with a point on top of its target.
            if (_medicPlayer != null || _dTarget != null || _rGoal.HasValue && !_rInsideTarget) return false;
            // Jobs own the target and its claim. Never retry a veto through generic travel.
            bool stuckLeg = _stuck.StuckSeconds(Time.time) >= SuperJumpRules.StuckSeconds;
            if (_porter != null && _porter.Active) return _porter.TryJump(round, stuckLeg);
            if (Scav != null && Scav.Active) return Scav.TryJump(round, stuckLeg);
            var to = GoalIs3() ? _goal3!.Value : new Vector3(_plan.Goal.x, pos.y, _plan.Goal.z);
            var cfg = GoodForBusinessPlugin.ModConfig;
            float stuck = _stuck.StuckSeconds(Time.time);
            if (IsAboardPoint(round, to))
            {
                // A trip that starts and ends aboard hops. Say which outdoor rule would have started the jump.
                if (!IsTooBig && (IsAboard(round) || IsAboardPoint(round, pos)) && DebugOn)
                {
                    float walk = Flat(pos, to);
                    bool far = walk > cfg.SuperJumpMinMeters.Value, stuckNow = stuck >= SuperJumpRules.StuckSeconds;
                    if (far || stuckNow)
                        LogAboard(SuperJumpLog.AboardRefusedLine(Kind.ToString(), AboardJump.HopReason + $" ({walk:0.0} m, rule that would start a jump: {(far ? "long walk" : "stuck timer")}, stuck {stuck:0.0} s)"), "hop");
                }
                return false;
            }
            if (Flat(pos, to) <= cfg.SuperJumpMinMeters.Value && stuck < SuperJumpRules.StuckSeconds) return false;
            var door = CasinoJumpDoor;
            if (door.HasValue && Flat(to, door.Value.Point) < 1.5f) return TryDoorJump(round, door.Value, stuck >= SuperJumpRules.StuckSeconds);
            if (_mode == Mode.ToDoor && !InFacility && Kind != SlimeType.Casino)
            {
                if (_pt.Active && Flat(to, _pt.DoorOut) < 1.5f) return TryDoorJump(round, ScavDoorTarget(_pt.Door, _pt.DoorOut), stuck >= SuperJumpRules.StuckSeconds);
                var trip = TripDoorTarget();
                if (trip.HasValue && Flat(to, trip.Value.Point) < 1.5f) return TryDoorJump(round, trip.Value, stuck >= SuperJumpRules.StuckSeconds);
            }
            return TrySuperJump(round, to, TravelReason(), stuck >= SuperJumpRules.StuckSeconds && Flat(pos, to) > 2f * TargetRadius + 1f);
        }

        private string? _lastDoorLabel;
        private float _lastDoorAt = -100f;
        private static readonly DoorLanding.Claims DoorClaims = new DoorLanding.Claims();
        internal static readonly DoorTurn DoorTurns = new DoorTurn();

        /// <summary>Set by the Casino runner while it heads for the casino entrance on the Company moon.</summary>
        internal DoorTarget? CasinoJumpDoor;

        internal void NoteLeftDoor(string label) { _lastDoorLabel = label; _lastDoorAt = Time.time; }

        /// <summary>Clears the claims and turns. Called on each landing and scene change.</summary>
        internal static void ResetDoorState() { ResetScoutLanding(); CasinoRunner.ResetFloor(); DoorClaims.Clear(); DoorTurns.Clear(); JumpRefusalsReset++; }

        /// <summary>Counts landing resets. A slime clears its refusal tally when this changes.</summary>
        private static int JumpRefusalsReset;
        private int _refusalsSeen;
        private readonly JumpRefusals _refusals = new JumpRefusals();

        /// <summary>The same refused jump repeated: no jump to this place for a while. A job runner reads this to walk or give up.</summary>
        internal bool JumpHeld(Vector3 dest) => _refusals.IsHeld(dest.x, dest.z, Time.time);

        /// <summary>The door a trip uses outside: its point, outward direction and name. Null when the moon has none.</summary>
        private DoorTarget? TripDoorTarget()
        {
            var point = TripOutDoor();
            if (!point.HasValue) return null;
            bool fire = HasFireNow && Flat(point.Value, FireOutNow ?? point.Value) < 0.5f && (_doorOut == null || Flat(point.Value, _doorOut.Value) > 0.5f);
            int id = fire ? FireIdNow : 0;
            var fwd = fire ? FireFwdNow : _doorOutFwd;
            var n = OutwardNormal(point.Value, fwd);
            return new DoorTarget(DoorLanding.Key(id), DoorLanding.Label(id), point.Value, n.x, n.y, 1.0f);
        }

        /// <summary>The door target of any entrance by id, for a trip that goes in there.</summary>
        internal DoorTarget ScavDoorTarget(int id, Vector3 outside)
        {
            Vector3? fwd = _entranceFwd.TryGetValue(id, out var own) ? own : id == 0 ? _doorOutFwd : _hasFire && id == _fireId ? _fireOutFwd : null;
            var n = OutwardNormal(outside, fwd);
            return new DoorTarget(DoorLanding.Key(id), DoorLanding.Label(id), outside, n.x, n.y, 1.0f);
        }

        /// <summary>The flat direction away from the building. Checks the sign of the game's forward against the ground.</summary>
        private Vector2 OutwardNormal(Vector3 door, Vector3? forward)
        {
            var round = StartOfRound.Instance;
            var f = forward.HasValue ? new Vector2(forward.Value.x, forward.Value.z) : Vector2.zero;
            if (f.sqrMagnitude < 0.01f)
            {
                var ship = round != null && round.elevatorTransform != null ? round.elevatorTransform.position : transform.position;
                f = new Vector2(ship.x - door.x, ship.z - door.z);
                return f.sqrMagnitude < 0.01f ? Vector2.up : f.normalized;
            }
            f.Normalize();
            bool Walkable(Vector2 d) => NavMesh.SamplePosition(door + new Vector3(d.x, 0f, d.y) * 4f, out var hit, 2f, NavMesh.AllAreas)
                && Flat(hit.position, door + new Vector3(d.x, 0f, d.y) * 4f) <= 1.5f;
            bool a = Walkable(f), b = Walkable(-f);
            if (a != b) return a ? f : -f;
            if (round != null && round.elevatorTransform != null)
            {
                var s = round.elevatorTransform.position;
                if (Vector2.Dot(f, new Vector2(s.x - door.x, s.z - door.z)) < 0f) return -f;
            }
            return f;
        }

        /// <summary>
        /// Host only. A super jump to a door: lands on a spot a few metres in front of it, clear of the doorway and of the
        /// spots other slimes hold. The same call as every other super jump; only the landing spots differ.
        /// </summary>
        internal bool TryDoorJump(StartOfRound round, DoorTarget door, bool routeBlocked, bool urgent = false)
        {
            if (!IsServer || !SuperJumpOn) return false;
            // A door past the jump limit: jump in stages (a point on the route), walk, and jump again from nearer.
            if (!InFacility && Flat(transform.position, door.Point) > JumpLimit) return TryStageToDoor(round, door, urgent);
            int id = GetInstanceID();
            float r = TargetRadius, now = Time.time;
            int slot = DoorClaims.SlotFor(door.Key, id, now);
            var cands = DoorLanding.Candidates((door.Point.x, door.Point.z), (door.NormalX, door.NormalZ), r, door.HalfWidth, slot);
            var held = DoorClaims.Discs(door.Key, id, now);
            bool started = TrySuperJump(round, door.Point, DoorLanding.ToDoor(door.Label), routeBlocked, false, cands, held, urgent: urgent);
            if (started) DoorClaims.Claim(door.Key, id, _launchTo!.Value.x, _launchTo!.Value.z, r, now);
            return started;
        }

        private bool TryStageToDoor(StartOfRound round, DoorTarget door, bool urgent = false)
        {
            var pos = transform.position;
            float limit = JumpLimit;
            var route = new List<(float x, float y, float z)>();
            var corners = PathCorners(pos, door.Point);
            if (corners != null) foreach (var c in corners) route.Add((c.x, pos.y, c.z));
            route.Add(T3(door.Point));
            var wp = SuperJumpStage.Waypoint(T3(pos), route, limit);
            if (!wp.HasValue) return false;
            var w = new Vector3(wp.Value.x, wp.Value.y, wp.Value.z);
            // The landing spot is found by the jump itself, so the waypoint's height is only a guess.
            bool started = TrySuperJump(round, w, "toward " + door.Label + ", stage", false, false, null, null, false, limit, urgent: urgent);
            if (started) ModLog.Debug($"Slime super jump stage ({Kind}): {door.Label} is {Flat(pos, door.Point):0} m away, past the {limit:0} m limit; jumping {Flat(pos, w):0} m along the route, then on foot.");
            return started;
        }

        /// <summary>The slime goes in at this door: it gives up its landing claim and takes the turn.</summary>
        private bool DoorMayEnter(string key) => DoorTurns.MayEnter(key, Time.time);

        private void NoteDoorEntered(string key)
        {
            DoorTurns.NoteEnter(key, Time.time);
            DoorClaims.Release(GetInstanceID());
        }

        private string TravelReason()
        {
            bool need = Kind == SlimeType.Rescue ? _rTarget >= 0 : Kind == SlimeType.Medic && (_medicPlayer != null || _pt.Active);
            bool toDoor = _mode == Mode.ToDoor;
            return SuperJumpPurpose.Label(Kind == SlimeType.Rescue || Kind == SlimeType.Medic, need,
                Kind == SlimeType.Distraction && _dTarget != null && !_dTarget.isEnemyDead,
                toDoor, toDoor ? TripDoorTarget()?.Label : null,
                _mode == Mode.Returning, _lastDoorLabel != null && Time.time - _lastDoorAt < 60f ? _lastDoorLabel : null);
        }

        private (float? y, SpotReject why) SpotProbe(StartOfRound round, (float x, float z) p, float guessY, float r, Landmine[] mines, bool rescue)
        {
            Vector3? f = FloorAt(round, p.x, guessY, p.z);
            if (!f.HasValue && NavMesh.SamplePosition(new Vector3(p.x, guessY, p.z), out var hit, 12f, NavMesh.AllAreas) && Flat(hit.position, new Vector3(p.x, guessY, p.z)) <= 1.5f)
                f = hit.position;
            if (!f.HasValue) return (null, SpotReject.NoFloor);
            var g = f.Value;
            // The nav mesh can snap sideways. Probe the actual landing column.
            if (rescue)
            {
                g.x = p.x;
                g.z = p.z;
            }
            if (IsShipBelow(round, g)) return (null, SpotReject.Roof);
            if (BodyBlockedAtRadius(g, r)) return (null, SpotReject.Body);
            if (WaterSurface.TryFind(g, g.y, out _)) return (null, SpotReject.Water);
            if (Physics.Raycast(g + Vector3.up * 0.5f, Vector3.up, 8f, round.collidersAndRoomMaskAndDefault, QueryTriggerInteraction.Ignore)) return (null, SpotReject.Building);
            if (DangerScan.ActiveTurretCovers(g)) return (null, SpotReject.Turret);
            foreach (var m in mines)
                if (m != null && Flat(m.transform.position, g) < 2f) return (null, SpotReject.Mine);
            // A live delivered landmine keeps its whole blast disk clear of landings on every jump of a job. Facility mines keep the 2 m rule.
            foreach (var (disk, _) in DeliveredMines.Disks(r, null))
                if (disk.Inside(g.x, g.z)) return (null, SpotReject.Mine);
            bool lane = InDoorLane(round, g, r);
            if (lane && !rescue) return (null, SpotReject.DoorLane);
            if (GoodForBusinessAPI.IsWanderBlocked(g)) return (null, SpotReject.Wander);
            if (rescue && !HopFloorProbe.Passes(round, g, HopScale, transform, "rescue", out _)) return (null, SpotReject.NoFloor);
            return (g.y, lane ? SpotReject.DoorLane : SpotReject.None);
        }

        /// <summary>Only solid terrain or a big building part at this arc point blocks. The first 3 m and the last 3 m are free (the ship, the ground).</summary>
        private bool SuperJumpArcBlocked(StartOfRound round, (float x, float y, float z) s, float arcR, Vector3 from, Vector3 to, bool aboard, out string blocker)
        {
            blocker = "";
            if (Mathf.Sqrt((s.x - from.x) * (s.x - from.x) + (s.z - from.z) * (s.z - from.z)) < 3f) return false;
            if (Mathf.Sqrt((s.x - to.x) * (s.x - to.x) + (s.z - to.z) * (s.z - to.z)) < 2f * arcR + 1f) return false;
            var p = new Vector3(s.x, s.y + arcR, s.z);
            foreach (var col in Physics.OverlapSphere(p, arcR, round.collidersAndRoomMaskAndDefault, QueryTriggerInteraction.Ignore))
            {
                var facts = BuildingProbe.FactsOf(col, transform, round);
                if (facts.IsShip && aboard) continue;
                var size = col.bounds.size;
                float mid = size.x + size.y + size.z - Mathf.Max(size.x, Mathf.Max(size.y, size.z)) - Mathf.Min(size.x, Mathf.Min(size.y, size.z));
                if (LadderJump.ArcBlocks(facts, mid)) { blocker = col.name; return true; }
            }
            return false;
        }
    }
}

namespace GoodForBusiness.Slimes
{
    /// <summary>A door for the super jump: where it is, which way is out, how wide the doorway is.</summary>
    internal readonly struct DoorTarget
    {
        public readonly string Key, Label;
        public readonly UnityEngine.Vector3 Point;
        public readonly float NormalX, NormalZ, HalfWidth;
        public DoorTarget(string key, string label, UnityEngine.Vector3 point, float nx, float nz, float halfWidth)
        { Key = key; Label = label; Point = point; NormalX = nx; NormalZ = nz; HalfWidth = halfWidth; }
    }
}
