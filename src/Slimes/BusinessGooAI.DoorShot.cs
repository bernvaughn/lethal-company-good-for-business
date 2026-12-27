using System;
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
        /// Host only. Plans one checked path from the slime through the door to a rest point and sends it to every peer.
        /// A blocked path plays the fade of the squeeze, with the pop.
        /// </summary>
        private void BeginDoorShot(StartOfRound round)
        {
            var ship = round.elevatorTransform;
            string? why = TryPlanShot(round, out var pts, out int count, out int doorIndex, out float peak, out float firstPeak, out ShotEnd end,
                out var target, out var doorCentre);
            var deckLocal = ship.InverseTransformPoint(DeckWorld(round));
            bool debug = GoodForBusinessPlugin.ModConfig.DebugLogging.Value;
            _mode = Mode.Idle;
            _plan.Rest(DoorShot.Total);
            if (why != null)
            {
                _shotEnd = ShotEnd.None;
                _squeezeUntil = Time.time + DoorSqueeze.FadeTotalSeconds + 0.1f;
                _squeezeLog = "faded out of the ship door (no clear shot)";
                if (debug)
                    GoodForBusinessPlugin.Log.LogInfo($"[GoodForBusiness] Too-big slime shot out of the ship ({Kind}): from {ship.InverseTransformPoint(transform.position)} to {target} [{end.ToString().ToLowerInvariant()}], doorway {doorCentre}, fallback: yes ({why})");
                DoorFadeClientRpc(ship.InverseTransformPoint(transform.position), deckLocal);
                PopClientRpc(DoorSqueeze.FadeOutSeconds);
                return;
            }
            var from = pts[0];
            var to = pts[count - 1];
            var squeezed = DoorSqueeze.Scale(_hopper!.Radius * 2f, ShipDoorGauge.Width, DoorSqueeze.Margin);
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
                GoodForBusinessPlugin.Log.LogInfo($"[GoodForBusiness] Too-big slime shot out of the ship ({Kind}): from {from} to {to} [{end.ToString().ToLowerInvariant()}], first leg peak {firstPeak:0.0}, fallback: no");
            var a = new Vector3[6];
            for (int i = 0; i < 6; i++) a[i] = pts[Math.Min(i, count - 1)];
            DoorShotClientRpc(a[0], a[1], a[2], a[3], a[4], a[5], count, doorIndex, new Vector3(squeezed.lateral, squeezed.height, squeezed.depth), true, peak, strain, firstPeak);
        }

        private static int _shotSlot;
        private static float _shotSlotAt = -100f;
        private static readonly List<(Vector3 pos, float time)> _recentGround = new List<(Vector3, float)>();

        /// <summary>
        /// Returns null with a ship-local path (start, up to 2 via points, inside door, doorway, landing), or the reason it cannot.
        /// Leg 1 (slime to doorway) is checked inside the ship, leg 2 (doorway to landing) outside the door plane.
        /// </summary>
        private string? TryPlanShot(StartOfRound round, out Vector3[] pts, out int count, out int doorIndex, out float peak, out float firstPeak,
            out ShotEnd end, out Vector3 target, out Vector3 doorCentre)
        {
            pts = new Vector3[6];
            count = 0; doorIndex = 0; peak = 0f; firstPeak = 0f; end = ShotEnd.Deck; target = default; doorCentre = default;
            var ship = round.elevatorTransform;
            var door = Door;
            if (door == null || _hopper == null) return "no ship door";
            float radius = Mathf.Min(0.35f, _hopper.Radius);
            var doorway = ShipDoorway.Get(round, door);
            doorCentre = new Vector3(doorway.Centre.X, doorway.Centre.Y, doorway.Centre.Z);
            var startW = transform.position;
            var start = ship.InverseTransformPoint(startW);

            if (Time.time - _shotSlotAt > 30f) _shotSlot = 0;
            _shotSlotAt = Time.time;
            int slot = _shotSlot++;
            var endLocal = PickShotEnd(round, ship, doorway, slot, out end, out peak);
            if (endLocal == null) return "no rest point";
            target = endLocal.Value;

            float top = 0f;
            bool hasHull = ShipHullBox.TryGet(round, out var hmin, out var hmax) && ShipHullBox.TryGetTop(round, out top);
            if (!hasHull) { hmin = hmax = (0f, 0f); top = doorway.Top + 3f; }

            var insideW = InsideDoorPoint(round);
            Func<IList<P3>> via = () =>
            {
                var list = new List<P3>();
                if (!ShipWalkMap.Ready || !ShipWalkMap.TryPath(startW, insideW, out var corners, 0f)) return new List<P3> { default, default, default };
                foreach (var v in StringPull(round, startW, corners, insideW, radius))
                {
                    var l = ship.InverseTransformPoint(v);
                    list.Add(new P3(l.x, l.y, l.z));
                }
                return list;
            };
            var res = ShotRoute.Plan(new P3(start.x, start.y, start.z), doorway, new P3(target.x, target.y, target.z), end == ShotEnd.Deck, peak,
                radius, hasHull, new P3(hmin.x, 0f, hmin.z), new P3(hmax.x, 0f, hmax.z), top,
                (a, b, r, leg) => WorldBlocked(round, ship, new Vector3(a.X, a.Y, a.Z), new Vector3(b.X, b.Y, b.Z), r, leg == 2), via);
            if (!res.Ok) return res.Describe();
            if (res.Points.Count > 6) return "path too long";
            count = res.Points.Count;
            doorIndex = res.DoorIndex;
            peak = res.LastPeak;
            firstPeak = res.FirstPeak;
            for (int i = 0; i < count; i++) pts[i] = new Vector3(res.Points[i].X, res.Points[i].Y, res.Points[i].Z);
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
                    var spot = FindLaunchSpot(round, min, max, true, out bool found);
                    if (!found) break;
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

        /// <summary>Greedy string pull: the fewest corners that still keep a clear line.</summary>
        private List<Vector3> StringPull(StartOfRound round, Vector3 from, List<Vector3> corners, Vector3 target, float radius)
        {
            var pts = new List<Vector3>(corners);
            if (pts.Count == 0 || Vector3.Distance(pts[pts.Count - 1], target) > 0.5f) pts.Add(target);
            var result = new List<Vector3>();
            var cur = from;
            int i = 0;
            while (i < pts.Count - 1)
            {
                int far = i;
                for (int j = pts.Count - 1; j > i; j--)
                    if (!WorldBlocked(round, cur, pts[j], radius)) { far = j; break; }
                if (far == i) far = i + 1;
                if (far < pts.Count - 1) result.Add(pts[far]);
                cur = pts[far];
                i = far;
            }
            return result;
        }

        private bool WorldBlocked(StartOfRound round, Vector3 a, Vector3 b, float radius, bool arc = false)
            => WorldHit(round, round.elevatorTransform, a, b, radius, arc).HasValue;

        private ShotBlocker? WorldBlocked(StartOfRound round, Transform ship, Vector3 localA, Vector3 localB, float radius, bool arc)
            => WorldHit(round, ship, ship.TransformPoint(localA), ship.TransformPoint(localB), radius, arc);

        private ShotBlocker? WorldHit(StartOfRound round, Transform ship, Vector3 a, Vector3 b, float radius, bool arc)
        {
            var d = b - a;
            float len = d.magnitude;
            if (len < 0.05f) return null;
            var door = Door;
            var panels = door != null && door.shipDoorsAnimator != null ? door.shipDoorsAnimator.transform : null;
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
        private void DoorShotClientRpc(Vector3 p0, Vector3 p1, Vector3 p2, Vector3 p3, Vector3 p4, Vector3 p5, int count, int doorIndex,
            Vector3 squeezedScale, bool openDoorView, float peak, float strain, float firstPeak)
        {
            SlimeLaunch.Cancel(_sync);
            var round = StartOfRound.Instance;
            if (round != null && round.elevatorTransform != null && transform.parent != round.elevatorTransform)
                transform.SetParent(round.elevatorTransform, true);
            count = Mathf.Clamp(count, 2, 6);
            var pts = new[] { p0, p1, p2, p3, p4, p5 };
            if (_hopper != null) _hopper.PlayDoorShot(pts, count, doorIndex, squeezedScale, peak, strain, firstPeak);
            var list = new List<P3>();
            for (int i = 0; i < count; i++) list.Add(new P3(pts[i].x, pts[i].y, pts[i].z));
            var cum = DoorShot.Cumulative(list, count);
            float closeAt = DoorShot.TimeAtFraction(cum[count - 1] > 0f ? cum[Mathf.Clamp(doorIndex, 0, count - 1)] / cum[count - 1] : 0f) + DoorShot.DoorViewAfterPass;
            StartCoroutine(ShotShow(openDoorView, closeAt));
        }

        /// <summary>Every peer plays the pop on its own after a delay. Used by the fade fallback.</summary>
        [ClientRpc]
        private void PopClientRpc(float delay) => StartCoroutine(PopLater(delay));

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
