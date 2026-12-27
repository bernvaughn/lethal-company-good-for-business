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
            string? why = TryPlanShot(round, out var pts, out int count, out int doorIndex, out float peak, out ShotEnd end);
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
                    GoodForBusinessPlugin.Log.LogInfo($"[GoodForBusiness] Too-big slime shot out of the ship ({Kind}): from {ship.InverseTransformPoint(transform.position)} to {deckLocal} [deck], fallback: yes ({why})");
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
                GoodForBusinessPlugin.Log.LogInfo($"[GoodForBusiness] Too-big slime shot out of the ship ({Kind}): from {from} to {to} [{end.ToString().ToLowerInvariant()}], fallback: no");
            var a = new Vector3[6];
            for (int i = 0; i < 6; i++) a[i] = pts[Math.Min(i, count - 1)];
            DoorShotClientRpc(a[0], a[1], a[2], a[3], a[4], a[5], count, doorIndex, new Vector3(squeezed.lateral, squeezed.height, squeezed.depth), true, peak, strain);
        }

        /// <summary>Returns null with a ship-local path (start, up to 2 via points, inside door, door plane, end), or the reason it cannot.</summary>
        private string? TryPlanShot(StartOfRound round, out Vector3[] pts, out int count, out int doorIndex, out float peak, out ShotEnd end)
        {
            pts = new Vector3[6];
            count = 0; doorIndex = 0; peak = 0f; end = ShotEnd.Deck;
            var ship = round.elevatorTransform;
            var door = Door;
            if (door == null || _hopper == null) return "no ship door";
            var insideW = InsideDoorPoint(round);
            var inside = ship.InverseTransformPoint(insideW);
            var plane = ship.InverseTransformPoint(door.transform.position);
            plane.y = inside.y;
            var normal = plane - inside;
            normal.y = 0f;
            if (normal.sqrMagnitude < 0.01f) return "no door direction";
            normal.Normalize();
            if (!LocalBox(round, ship, out var roomLo, out var roomHi)) return "no room bounds";
            var startW = transform.position;
            var start = ship.InverseTransformPoint(startW);

            var list = new List<Vector3> { start };
            float radius = Mathf.Min(0.35f, _hopper.Radius);
            bool upstairs = start.x < roomLo.x || start.x > roomHi.x || start.y > roomHi.y || start.z < roomLo.z || start.z > roomHi.z;
            if (upstairs)
            {
                if (!ShipWalkMap.Ready || !ShipWalkMap.TryPath(startW, insideW, out var corners, 0f)) return "no walk path from the upper floor";
                var via = StringPull(round, startW, corners, insideW, radius);
                if (via.Count > 2) return "path from the upper floor bends too often";
                foreach (var v in via) list.Add(ship.InverseTransformPoint(v));
            }
            list.Add(inside);
            doorIndex = list.Count;
            list.Add(plane);

            var endLocal = PickShotEnd(round, ship, plane, normal, out end, out peak);
            if (endLocal == null) return "no rest point";
            list.Add(endLocal.Value);
            if (list.Count > 6) return "path too long";

            var p3 = new List<P3>();
            foreach (var v in list) p3.Add(new P3(v.x, v.y, v.z));
            float halfWidth = ShipDoorGauge.Width > 0f ? ShipDoorGauge.Width * 0.5f : 1f;
            if (!DoorShot.CrossesOnlyAtDoor(p3, p3.Count, new P3(roomLo.x, roomLo.y, roomLo.z), new P3(roomHi.x, roomHi.y, roomHi.z),
                    new P3(plane.x, plane.y, plane.z), (normal.x, normal.z), halfWidth, plane.y - 0.5f, plane.y + 3f, radius))
                return "path would leave the room through a wall, floor or ceiling";
            for (int i = 1; i <= doorIndex; i++)
                if (SegmentBlocked(round, ship, list[i - 1], list[i], radius)) return "something blocks the path to the door";

            // Outside the door the arc must not cross the ship. The hull box includes the ramp, so the rest point must be clear of
            // it, and the arc itself is checked with sphere casts against the real colliders.
            if (end != ShotEnd.Deck && ShipHullBox.TryGet(round, out var hmin, out var hmax) && ShipHullBox.TryGetTop(round, out float top))
            {
                var rest = new List<P3> { p3[p3.Count - 1] };
                if (!DoorShot.ClearsHull(rest, new P3(hmin.x, -1000f, hmin.z), new P3(hmax.x, 1000f, hmax.z), top, null, 0f))
                    return "rest point is not clear of the ship";
            }
            var arc = DoorShot.ArcPoints(p3[doorIndex], p3[p3.Count - 1], peak, 14);
            for (int i = 2; i < arc.Count; i++)
            {
                var a = new Vector3(arc[i - 1].X, arc[i - 1].Y, arc[i - 1].Z);
                var b = new Vector3(arc[i].X, arc[i].Y, arc[i].Z);
                if (SegmentBlocked(round, ship, a, b, radius, true)) return "something blocks the path outside the door";
            }
            count = list.Count;
            for (int i = 0; i < count; i++) pts[i] = list[i];
            return null;
        }

        private Vector3? PickShotEnd(StartOfRound round, Transform ship, Vector3 plane, Vector3 normal, out ShotEnd end, out float peak)
        {
            var cfg = GoodForBusinessPlugin.ModConfig;
            bool orbit = round.inShipPhase && !round.shipHasLanded && cfg.TooBigFloatInOrbit.Value;
            if (orbit)
            {
                end = ShotEnd.Orbit;
                peak = 0.4f;
                float edge = 6f;
                if (ShipHullBox.TryGet(round, out var hmin, out var hmax))
                {
                    float tx = Mathf.Abs(normal.x) < 1e-3f ? float.MaxValue : ((normal.x > 0f ? hmax.x : hmin.x) - plane.x) / normal.x;
                    float tz = Mathf.Abs(normal.z) < 1e-3f ? float.MaxValue : ((normal.z > 0f ? hmax.z : hmin.z) - plane.z) / normal.z;
                    edge = Mathf.Max(0f, Mathf.Min(tx, tz));
                }
                return plane + normal * (edge + 2f * BodyRadius + 4f);
            }
            if (round.shipHasLanded && !round.inShipPhase && !round.shipIsLeaving && LaunchEnabled)
            {
                var (min, max) = LaunchRules.TooBigPlanFor(Kind) == TooBigPlan.NearShip ? NearShipBandNow() : LaunchBandNow(true);
                for (int tries = 0; tries < 4; tries++)
                {
                    var spot = FindLaunchSpot(round, min, max, true, out bool found);
                    if (!found) break;
                    var local = ship.InverseTransformPoint(spot);
                    var toSpot = local - plane;
                    toSpot.y = 0f;
                    if (Vector3.Dot(toSpot.normalized, normal) < 0.3f) continue; // on the door side only
                    end = ShotEnd.Ground;
                    float topY = ShipHullBox.TryGetTop(round, out float t) ? t : plane.y + 3f;
                    peak = LaunchPath.PeakClearing(toSpot.magnitude, plane.y, local.y, topY);
                    return local;
                }
            }
            end = ShotEnd.Deck;
            peak = 0.3f;
            return ship.InverseTransformPoint(DeckWorld(round));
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

        private bool SegmentBlocked(StartOfRound round, Transform ship, Vector3 a, Vector3 b, float radius, bool arc = false)
            => WorldBlocked(round, ship.TransformPoint(a), ship.TransformPoint(b), radius, arc);

        private bool WorldBlocked(StartOfRound round, Vector3 a, Vector3 b, float radius, bool arc = false)
        {
            var d = b - a;
            float len = d.magnitude;
            if (len < 0.05f) return false;
            var door = Door;
            var panels = door != null && door.shipDoorsAnimator != null ? door.shipDoorsAnimator.transform : null;
            var lift = Vector3.up * (radius + 0.1f);
            var hits = Physics.SphereCastAll(a + lift, radius, d / len, len, round.collidersAndRoomMaskAndDefault, QueryTriggerInteraction.Ignore);
            foreach (var h in hits)
            {
                var c = h.collider;
                if (c == null || c.isTrigger) continue;
                if (panels != null && c.transform.IsChildOf(panels)) continue;
                if (c.GetComponentInParent<GrabbableObject>() != null || c.GetComponentInParent<EnemyAI>() != null
                    || c.GetComponentInParent<GameNetcodeStuff.PlayerControllerB>() != null || c.GetComponentInParent<SlimeNetworkSync>() != null) continue;
                if (!arc && h.normal.y > 0.7f) continue; // the floor under the slime
                return true;
            }
            return false;
        }

        /// <summary>The room box in ship-local axes (an axis-aligned box around the world box).</summary>
        private static bool LocalBox(StartOfRound round, Transform ship, out Vector3 lo, out Vector3 hi)
        {
            lo = hi = default;
            var room = round.shipInnerRoomBounds;
            if (room == null) return false;
            var b = room.bounds;
            for (int i = 0; i < 8; i++)
            {
                var c = ship.InverseTransformPoint(new Vector3(
                    (i & 1) == 0 ? b.min.x : b.max.x, (i & 2) == 0 ? b.min.y : b.max.y, (i & 4) == 0 ? b.min.z : b.max.z));
                if (i == 0) { lo = hi = c; continue; }
                lo = Vector3.Min(lo, c);
                hi = Vector3.Max(hi, c);
            }
            return true;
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
            Vector3 squeezedScale, bool openDoorView, float peak, float strain)
        {
            SlimeLaunch.Cancel(_sync);
            var round = StartOfRound.Instance;
            if (round != null && round.elevatorTransform != null && transform.parent != round.elevatorTransform)
                transform.SetParent(round.elevatorTransform, true);
            count = Mathf.Clamp(count, 2, 6);
            var pts = new[] { p0, p1, p2, p3, p4, p5 };
            if (_hopper != null) _hopper.PlayDoorShot(pts, count, doorIndex, squeezedScale, peak, strain);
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
