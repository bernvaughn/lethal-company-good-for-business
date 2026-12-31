using System.Collections;
using System.Collections.Generic;
using GoodForBusiness.Logic;
using Unity.Netcode;
using UnityEngine;

namespace GoodForBusiness.Slimes
{
    /// <summary>A too-big slime that grows inside the ship swells, then is shot out of the door with a pop.</summary>
    public partial class BusinessGooAI
    {
        private enum ShotEnd { None, Orbit, Ground, Deck }

        private ShotEnd _shotEnd;
        private static AudioClip? _creakClip, _popClip;

        /// <summary>
        /// Host only. Plans one checked flight from the slime along its walk route, through the door and out to a rest point, and sends it
        /// to every peer. A slime with no route plays the fade of the squeeze, with the pop.
        /// </summary>
        private void BeginDoorShot(StartOfRound round)
        {
            var ship = round.elevatorTransform;
            string? why = TryPlanShot(round, out var plan, out ShotEnd end, out var target, out var doorCentre, out string measure);
            var deckLocal = ship.InverseTransformPoint(DeckWorld(round));
            NoteMove(transform.position, DeckWorld(round), DoorCross.DoorShot);
            bool debug = ModLog.DebugOn;
            _mode = Mode.Idle;
            _plan.Rest(DoorShot.Total);
            string endName = end.ToString().ToLowerInvariant();
            if (why != null || plan == null)
            {
                _shotEnd = ShotEnd.None;
                _squeezeUntil = Time.time + DoorSqueeze.FadeTotalSeconds + 0.1f;
                _squeezeLog = "faded out of the ship door (no clear shot)";
                if (debug)
                    ModLog.Debug($"Too-big slime shot out of the ship ({Kind}): from {ship.InverseTransformPoint(transform.position)} to {target} [{endName}], 0 segments, 0 doorways passed, doorway {doorCentre} ({measure}), fallback: yes ({why})");
                DoorFadeClientRpc(ship.InverseTransformPoint(transform.position), deckLocal);
                PopClientRpc(DoorSqueeze.FadeOutSeconds);
                return;
            }
            var pts = new Vector3[plan.Points.Count];
            for (int i = 0; i < pts.Length; i++) pts[i] = new Vector3(plan.Points[i].X, plan.Points[i].Y, plan.Points[i].Z);
            var squeezed = DoorSqueeze.Scale(_hopper!.Radius * 2f, ShipExit.Width, DoorSqueeze.Margin);
            float roomH = round.shipInnerRoomBounds != null ? round.shipInnerRoomBounds.bounds.size.y : 0f;
            float strain = DoorShot.StrainFor(roomH, _hopper.Radius * 2f);
            _shotEnd = end;
            _squeezeUntil = Time.time + DoorShot.Total + 0.1f;
            _squeezeLog = "shot out of the ship";
            if (end == ShotEnd.Ground)
            {
                int id = SlimeLaunch.LandingId;
                if (id == 0 && round.shipHasLanded) id = -1;
                _launchedLanding = id; // marks the landing as launched, so LaunchTick does not fly it a second time
            }
            if (debug)
                ModLog.Debug($"Too-big slime shot out of the ship ({Kind}): from {pts[0]} to {pts[pts.Length - 1]} [{endName}], {plan.Segments} segments, {plan.DoorwaysPassed} doorways passed, doorway {doorCentre} ({measure}), first hop peak {plan.FirstPeak:0.0}, fallback: no");
            DoorShotClientRpc(pts, plan.DoorIndex, new Vector3(squeezed.lateral, squeezed.height, squeezed.depth), true, plan.LastPeak, strain, plan.FirstPeak);
        }

        private static int _shotSlot;
        private static float _shotSlotAt = -100f;
        private static readonly List<(Vector3 pos, float time)> _recentGround = new List<(Vector3, float)>();
        private static readonly DoorShotGate ShotGate = new DoorShotGate();
        private static int _waitingFrame = -1, _waitingCount;

        /// <summary>Host only. Lets one door shot start per gap, so a crowd leaves one after another.</summary>
        private bool ShotMayStart(StartOfRound round)
        {
            if (_waitingFrame != Time.frameCount)
            {
                _waitingFrame = Time.frameCount;
                int n = 0;
                foreach (var g in GooSpawner.Live)
                    if (g != null && g.IsSpawned && g.IsTooBig && g._hopper != null && !g._hopper.IsHopping && Time.time >= g._squeezeUntil
                        && g._mode != Mode.Out && !g.InFacility && !g.IsAway && g.NeedsDoorSqueeze(round)) n++;
                _waitingCount = n;
            }
            return ShotGate.TryTake(Time.time, _waitingCount, GoodForBusinessPlugin.ModConfig.LaunchStaggerSeconds.Value);
        }

        /// <summary>
        /// Returns null with the planned flight (ship-local points: start, route inside, inside door, doorway, straight out, rest point),
        /// or the reason it cannot. The inside route follows the walk map; every segment is swept with the squeezed body.
        /// </summary>
        private string? TryPlanShot(StartOfRound round, out ShotRouteResult? plan, out ShotEnd end, out Vector3 target, out Vector3 doorCentre, out string measure)
        {
            plan = null;
            end = ShotEnd.Deck; target = default; doorCentre = default; measure = "";
            var ship = round.elevatorTransform;
            var exitNow = ShipExit.Get(round);
            if (exitNow == null || _hopper == null) return "no ship door";
            var doorway = exitNow.Doorway;
            measure = exitNow.Source + (exitNow.Fallback ? ", fallback" : "");
            doorCentre = new Vector3(doorway.Centre.X, doorway.Centre.Y, doorway.Centre.Z);
            var startW = transform.position;
            var start = ship.InverseTransformPoint(startW);
            var squeezed = DoorSqueeze.Scale(_hopper.Radius * 2f, ShipExit.Width, DoorSqueeze.Margin);
            float radius = ShotPath.Radius(_hopper.Radius * 2f, squeezed.lateral, doorway.HalfWidth);

            if (Time.time - _shotSlotAt > 30f) _shotSlot = 0;
            _shotSlotAt = Time.time;
            int slot = _shotSlot++;
            var endLocal = PickShotEnd(round, ship, doorway, slot, out end, out float peak);
            if (endLocal == null) return "no rest point";
            target = endLocal.Value;

            float top = 0f;
            bool hasHull = ShipHullBox.TryGet(round, out var hmin, out var hmax) && ShipHullBox.TryGetTop(round, out top);
            if (!hasHull) { hmin = hmax = (0f, 0f); top = doorway.Top + 3f; }

            var corners = new List<P3>();
            var widths = new List<float>();
            if (ShipWalkMap.Ready)
            {
                var state = ShipWalkMap.TryShotRoute(round, startW, corners, widths, out string routeWhy);
                if (state == ShipWalkMap.ShotRouteState.NoPath) return $"no walk route from here ({routeWhy})";
                // NoExit: the map has no exit. The slime tries the straight way to the door.
            }
            var res = ShotPath.Plan(new P3(start.x, start.y, start.z), corners, doorway, new P3(target.x, target.y, target.z), end == ShotEnd.Deck, peak,
                radius, hasHull, new P3(hmin.x, 0f, hmin.z), new P3(hmax.x, 0f, hmax.z), top,
                (a, b, r, leg) => WorldBlocked(round, ship, new Vector3(a.X, a.Y, a.Z), new Vector3(b.X, b.Y, b.Z), r, leg == 2),
                widths.Count > 0 ? ShotPath.CountDoorways(widths) : 1);
            if (!res.Ok) return res.Describe();
            plan = res;
            return null;
        }

        private Vector3? PickShotEnd(StartOfRound round, Transform ship, ShotDoorway doorway, int slot, out ShotEnd end, out float peak)
        {
            var cfg = GoodForBusinessPlugin.ModConfig;
            var plane = new Vector3(doorway.Centre.X, doorway.Centre.Y, doorway.Centre.Z);
            var normal = new Vector3(doorway.NormalX, 0f, doorway.NormalZ);
            var (dx, dz, extra) = ShotRoute.Spread(slot, doorway.NormalX, doorway.NormalZ);
            var dir = new Vector3(dx, 0f, dz);
            bool orbit = round.inShipPhase && !round.shipHasLanded && cfg.TooBigFloatInOrbit.Value;
            if (orbit)
            {
                end = ShotEnd.Orbit;
                peak = 0.4f;
                float edge = 6f;
                if (ShipHullBox.TryGet(round, out var hmin, out var hmax))
                {
                    float tx = Mathf.Abs(dir.x) < 1e-3f ? float.MaxValue : ((dir.x > 0f ? hmax.x : hmin.x) - plane.x) / dir.x;
                    float tz = Mathf.Abs(dir.z) < 1e-3f ? float.MaxValue : ((dir.z > 0f ? hmax.z : hmin.z) - plane.z) / dir.z;
                    edge = Mathf.Max(0f, Mathf.Min(tx, tz));
                }
                var p = plane + dir * (edge + 2f * BodyRadius + 4f + extra);
                p.y = plane.y;
                return p;
            }
            if (round.shipHasLanded && !round.inShipPhase && !round.shipIsLeaving && LaunchEnabled)
            {
                var (min, max) = LaunchRules.TooBigPlanFor(Kind) == TooBigPlan.NearShip ? NearShipBandNow() : LaunchBandNow(true);
                _recentGround.RemoveAll(r => Time.time - r.time > 10f);
                for (int tries = 0; tries < 6; tries++)
                {
                    if (!TryFindLaunchSpot(round, min, max, true, out var spot, out _)) break;
                    bool crowded = false;
                    foreach (var r in _recentGround)
                        if ((r.pos - spot).sqrMagnitude < 4f * BodyRadius * BodyRadius) { crowded = true; break; }
                    if (crowded) continue;
                    var local = ship.InverseTransformPoint(spot);
                    var toSpot = local - plane;
                    toSpot.y = 0f;
                    if (Vector3.Dot(toSpot.normalized, normal) < 0.3f) continue; // on the door side only
                    end = ShotEnd.Ground;
                    float topY = ShipHullBox.TryGetTop(round, out float t) ? t : plane.y + 3f;
                    peak = LaunchPath.PeakClearing(toSpot.magnitude, plane.y, local.y, topY);
                    _recentGround.Add((spot, Time.time));
                    return local;
                }
            }
            end = ShotEnd.Deck;
            peak = 0.3f;
            var deck = ship.InverseTransformPoint(DeckWorld(round));
            // Spread along the walkway, only where ship floor is found below.
            var lateral = new Vector3(-normal.z, 0f, normal.x);
            float off = (extra / 6f * 2f - 1f) * (ShipDeck.Radius - 0.5f);
            var cand = deck + lateral * off;
            if (Physics.Raycast(ship.TransformPoint(cand) + Vector3.up * 1f, Vector3.down, out var hit, 3f, round.collidersAndRoomMaskAndDefault, QueryTriggerInteraction.Ignore)
                && hit.collider.transform.IsChildOf(ship) && hit.normal.y > 0.7f)
                return cand;
            return deck;
        }

        private ShotBlocker? WorldBlocked(StartOfRound round, Transform ship, Vector3 localA, Vector3 localB, float radius, bool arc)
            => WorldHit(round, ship, ship.TransformPoint(localA), ship.TransformPoint(localB), radius, arc);

        private ShotBlocker? WorldHit(StartOfRound round, Transform ship, Vector3 a, Vector3 b, float radius, bool arc)
        {
            var d = b - a;
            float len = d.magnitude;
            if (len < 0.05f) return null;
            ShipExit.Get(round);
            var panels = ShipExit.Panels;
            var lift = Vector3.up * (radius + 0.1f);
            var hits = Physics.SphereCastAll(a + lift, radius, d / len, len, round.collidersAndRoomMaskAndDefault, QueryTriggerInteraction.Ignore);
            float floorY = Mathf.Min(a.y, b.y) + radius + 0.15f;
            foreach (var h in hits)
            {
                var c = h.collider;
                if (c == null || c.isTrigger) continue;
                if (panels != null && c.transform.IsChildOf(panels)) continue;
                if (c.GetComponentInParent<GrabbableObject>() != null || c.GetComponentInParent<EnemyAI>() != null
                    || c.GetComponentInParent<GameNetcodeStuff.PlayerControllerB>() != null || c.GetComponentInParent<SlimeNetworkSync>() != null) continue;
                // The floor under the slime. A flat top higher than the lowest end of the segment is a slab the path passes through.
                if (!arc && h.normal.y > 0.7f && h.point.y <= floorY) continue;
                var lp = ship.InverseTransformPoint(h.point);
                return new ShotBlocker(c.name, LayerMask.LayerToName(c.gameObject.layer), new P3(lp.x, lp.y, lp.z));
            }
            return null;
        }

        /// <summary>The landed shot ended: the slime rests where it stopped, and the launch rules take over.</summary>
        private void FinishDoorShot()
        {
            var end = _shotEnd;
            _shotEnd = ShotEnd.None;
            if (end == ShotEnd.Ground)
            {
                _launchInward = false;
                OnLaunchLanded();
            }
        }

        [ClientRpc]
        private void DoorShotClientRpc(Vector3[] points, int doorIndex, Vector3 squeezedScale, bool openDoorView, float peak, float strain, float firstPeak)
        {
            try
            {
                if (points == null || points.Length < 2) return;
                SlimeLaunch.Cancel(_sync);
                var round = StartOfRound.Instance;
                if (round != null && round.elevatorTransform != null && transform.parent != round.elevatorTransform)
                    transform.SetParent(round.elevatorTransform, true);
                int count = Mathf.Clamp(points.Length, 2, ShotPath.MaxPoints);
                if (_hopper != null) _hopper.PlayDoorShot(points, count, doorIndex, squeezedScale, peak, strain, firstPeak);
                var list = new List<P3>();
                for (int i = 0; i < count; i++) list.Add(new P3(points[i].x, points[i].y, points[i].z));
                var cum = DoorShot.Cumulative(list, count);
                float closeAt = DoorShot.TimeAtFraction(cum[count - 1] > 0f ? cum[Mathf.Clamp(doorIndex, 0, count - 1)] / cum[count - 1] : 0f) + DoorShot.DoorViewAfterPass;
                StartCoroutine(ShotShow(openDoorView, closeAt));
            }
            catch (System.Exception faultEx)
            {
                ModFault.Report("BusinessGooAI.DoorShotClientRpc", faultEx, this);
            }
        }

        /// <summary>Every peer plays the pop on its own after a delay. Used by the fade fallback.</summary>
        [ClientRpc]
        private void PopClientRpc(float delay)
        {
            try
            {
                StartCoroutine(PopLater(delay));
            }
            catch (System.Exception faultEx)
            {
                ModFault.Report("BusinessGooAI.PopClientRpc", faultEx, this);
            }
        }

        private IEnumerator PopLater(float delay)
        {
            yield return new WaitForSeconds(delay);
            PlayEject(true);
        }

        private IEnumerator ShotShow(bool doorView, float closeAt)
        {
            var round = StartOfRound.Instance;
            bool opened = false;
            try
            {
                PlayEject(false);
                float t = 0f;
                if (doorView && round != null)
                {
                    yield return new WaitForSeconds(DoorShot.DoorViewOpenAt);
                    t = DoorShot.DoorViewOpenAt;
                    opened = ShipDoorView.Open(round, Door);
                }
                yield return new WaitForSeconds(Mathf.Max(0f, DoorShot.SwellSeconds - t));
                PlayEject(true);
                if (opened && round != null)
                {
                    yield return new WaitForSeconds(Mathf.Max(0f, closeAt - DoorShot.SwellSeconds));
                    ShipDoorView.Restore(round, Door);
                    opened = false;
                }
            }
            finally
            {
                var r = StartOfRound.Instance;
                if (opened && r != null) ShipDoorView.Restore(r, Door);
            }
        }

        private static readonly List<float> LaunchPopTimes = new List<float>();

        /// <summary>Every peer. A quiet cork pop as a door-size slime leaves. At most a few play at once; the flight never waits for it.</summary>
        internal void PlayLaunchPop()
        {
            if (creatureSFX == null || !LaunchSoundGate.Allow(LaunchPopTimes, Time.time)) return;
            if (_popClip == null)
            {
                var data = EjectSounds.CorkPop();
                _popClip = AudioClip.Create("GfbCorkPop", data.Length, 1, EjectSounds.SampleRate, false);
                _popClip.SetData(data, 0);
            }
            creatureSFX.PlayOneShot(_popClip, EjectSounds.Volume * EjectSounds.DoorVolumeFactor);
        }

        private void PlayEject(bool pop)
        {
            if (creatureSFX == null) return;
            if (pop)
            {
                if (_popClip == null)
                {
                    var data = EjectSounds.CorkPop();
                    _popClip = AudioClip.Create("GfbCorkPop", data.Length, 1, EjectSounds.SampleRate, false);
                    _popClip.SetData(data, 0);
                }
                creatureSFX.PlayOneShot(_popClip, EjectSounds.Volume);
            }
            else
            {
                if (_creakClip == null)
                {
                    var data = EjectSounds.StretchCreak();
                    _creakClip = AudioClip.Create("GfbStretchCreak", data.Length, 1, EjectSounds.SampleRate, false);
                    _creakClip.SetData(data, 0);
                }
                creatureSFX.PlayOneShot(_creakClip, EjectSounds.Volume);
            }
        }
    }
}
