using System;
using System.Collections.Generic;
using System.Globalization;
using System.Text;

namespace GoodForBusiness.Logic
{
    /// <summary>How big the slime is, for the super jump rules.</summary>
    public enum SuperJumpSize { Baby, Grown, TooBig }

    /// <summary>What the host knows when a slime wants a super jump. No game types.</summary>
    public struct SuperJumpInput
    {
        public bool Enabled;
        public SuperJumpSize Size;
        public bool InFacility;
        /// <summary>A monster that attacks it is within reach (the wind-up would get it killed).</summary>
        public bool UnderAttack;
        public float CooldownLeft;
        /// <summary>The walk route length to the destination, in metres. Zero or less when unknown.</summary>
        public float RouteMeters;
        /// <summary>The straight distance to the destination.</summary>
        public float StraightMeters;
        public bool RouteBlocked;
        public float StuckSeconds;
        public float MinMeters;
        public float MaxMeters;
        /// <summary>A forced flight (landing launch, take-off pull, recall) skips the distance, cooldown and gate rules.</summary>
        public bool Forced;
    }

    public enum SuperJumpGo { Go, Off, Baby, Facility, UnderAttack, Cooldown, Near, TooFar }

    /// <summary>Pure rules: when does a slime use the super jump.</summary>
    public static class SuperJumpRules
    {
        public const float StuckSeconds = 3f;

        public static SuperJumpGo Decide(SuperJumpInput i)
        {
            if (!i.Enabled) return SuperJumpGo.Off;
            if (i.Size == SuperJumpSize.Baby) return SuperJumpGo.Baby;
            if (i.InFacility) return SuperJumpGo.Facility;
            if (i.Forced) return SuperJumpGo.Go;
            if (i.UnderAttack) return SuperJumpGo.UnderAttack;
            if (i.CooldownLeft > 0f) return SuperJumpGo.Cooldown;
            if (i.StraightMeters > i.MaxMeters) return SuperJumpGo.TooFar;
            bool far = i.RouteMeters > i.MinMeters;
            if (far || i.RouteBlocked || i.StuckSeconds >= StuckSeconds) return SuperJumpGo.Go;
            return SuperJumpGo.Near;
        }

        public static string Reason(SuperJumpGo go)
        {
            switch (go)
            {
                case SuperJumpGo.Go: return "go";
                case SuperJumpGo.Off: return "super jump is off";
                case SuperJumpGo.Baby: return "a baby never super jumps";
                case SuperJumpGo.Facility: return "inside the facility";
                case SuperJumpGo.UnderAttack: return "a monster attacks it within reach";
                case SuperJumpGo.Cooldown: return "cooling down";
                case SuperJumpGo.Near: return "the walk is short";
                default: return "too far";
            }
        }
    }

    public enum AboardVerdict { NotAboard, Hop, Allowed }

    /// <summary>
    /// The rule for a trip that starts and ends aboard the ship. It hops. Only an urgent case (a player in need) may super jump,
    /// and only with an arc that stays under the deck above. A long walk, a blocked route or a stuck timer never allow it.
    /// </summary>
    public static class AboardJump
    {
        public const float BodyHeight = 1.4f;
        public const float CeilingMargin = 0.3f;
        public const float MinPeak = 0.8f;

        public static AboardVerdict Decide(bool startAboard, bool destAboard, bool urgentPlayerInNeed)
        {
            if (!startAboard || !destAboard) return AboardVerdict.NotAboard;
            return urgentPlayerInNeed ? AboardVerdict.Allowed : AboardVerdict.Hop;
        }

        public static string AllowedReason(string reason) => "player in need, arc under the deck above (" + reason + ")";

        public static string HopReason => "both ends aboard, it hops";

        /// <summary>
        /// The peaks to try for an aboard flight, highest first, none above the headroom. Empty when the deck above leaves no room.
        /// <paramref name="ceilingGap"/> is the free height above the higher end's floor.
        /// </summary>
        public static float[] Peaks(float flat, float fromY, float toY, float ceilingGap, float bodyHeight = BodyHeight)
        {
            float room = ceilingGap - bodyHeight - CeilingMargin;
            if (float.IsNaN(room) || room < MinPeak) return new float[0];
            float want = Math.Min(SuperJumpArc.Peak(flat, fromY, toY), room + Math.Max(0f, toY - fromY));
            var list = new List<float>();
            for (int k = 0; k < 3; k++)
            {
                float v = want * (1f - 0.25f * k);
                if (v < MinPeak) break;
                list.Add(v);
            }
            return list.ToArray();
        }

        /// <summary>
        /// True when every sample keeps the body top under its ceiling. A sample is the body base height and the lowest ceiling above it
        /// (positive infinity when the sky is open).
        /// </summary>
        public static bool UnderCeiling(IReadOnlyList<(float y, float ceiling)> samples, float bodyHeight = BodyHeight)
        {
            foreach (var s in samples)
                if (s.y + bodyHeight + CeilingMargin > s.ceiling) return false;
            return true;
        }
    }

    /// <summary>The wait between two super jumps of one slime, and the shared gate that spreads many slimes.</summary>
    public static class SuperJumpCooldown
    {
        public const float JitterShare = 0.25f;
        public const int GateMax = 2;
        public const float GateWindow = 1f;

        /// <summary>The wait after a jump: the setting plus up to 25 % (jitter01 is 0 to 1).</summary>
        public static float Wait(float seconds, float jitter01) =>
            Math.Max(0f, seconds) * (1f + JitterShare * Math.Max(0f, Math.Min(1f, jitter01)));

        public static float Left(float now, float readyAt) => Math.Max(0f, readyAt - now);

        /// <summary>True when fewer than two voluntary jumps started in the last second. Records nothing.</summary>
        public static bool GateOpen(List<float> recentStarts, float now)
        {
            recentStarts.RemoveAll(t => now - t >= GateWindow || t > now);
            return recentStarts.Count < GateMax;
        }

        /// <summary>Seconds a slime waits before it tries again after a refused jump (no spot, no arc, gate full).</summary>
        public const float RetrySeconds = 2f;

        /// <summary>True when fewer than two voluntary jumps started in the last second. Records the start when it allows.</summary>
        public static bool GateAllow(List<float> recentStarts, float now)
        {
            recentStarts.RemoveAll(t => now - t >= GateWindow || t > now);
            if (recentStarts.Count >= GateMax) return false;
            recentStarts.Add(now);
            return true;
        }
    }

    public readonly struct SuperJumpCharge
    {
        public readonly float Seconds, Strength;

        public SuperJumpCharge(float meters, float minMeters, float fullMeters, float limit, float shortest, float longest, bool urgent)
        {
            float full = Math.Min(fullMeters, limit);
            Strength = urgent || !(meters > minMeters) ? 0f
                : full <= minMeters ? 1f : Math.Min(1f, (meters - minMeters) / (full - minMeters));
            Seconds = Math.Min(longest, shortest + (longest - shortest) * Strength);
        }
    }

    /// <summary>The arc of a super jump. The height grows with the distance so it clears what is between.</summary>
    public static class SuperJumpArc
    {
        public const float MinPeak = 3f;
        public const float PeakShare = 0.3f;
        public const float PeakCap = 60f;
        /// <summary>The longest ray up to find a roof, metres.</summary>
        public const float SkyRay = 120f;
        /// <summary>Jumps longer than this look for a roof above both ends, so the arc stays under it.</summary>
        public const float CeilingCheckMeters = 100f;
        /// <summary>The most arc sample checks one jump may spend over all its peaks and spots.</summary>
        public const int MaxOverlapChecks = 600;

        /// <summary>Room for the apex above the mean height of the two ends: under the lower roof (world heights), less two body radii. Infinity is no roof.</summary>
        public static float Clearance(float roofAtFrom, float roofAtTo, float fromY, float toY, float arcRadius) =>
            Math.Min(roofAtFrom, roofAtTo) - (fromY + toY) * 0.5f - 2f * arcRadius;

        public static float Peak(float flat, float fromY, float toY)
        {
            if (float.IsNaN(flat) || flat < 0f) flat = 0f;
            float basePeak = Math.Min(PeakCap, Math.Max(MinPeak, flat <= 100f ? PeakShare * flat : 30f + 0.05f * (flat - 100f)));
            return basePeak + Math.Max(0f, toY - fromY);
        }

        /// <summary>A rising list of peaks to try, the first one is <see cref="Peak"/>. All distinct and under the cap plus the climb.</summary>
        public static float[] Peaks(float flat, float fromY, float toY, float clearance = PeakCap)
        {
            float b = Peak(flat, fromY, toY);
            // LaunchPath adds lift to the interpolated height. Keep the whole body below the ceiling.
            if (clearance < MinPeak) return Array.Empty<float>();
            float cap = Math.Min(clearance, PeakCap + Math.Max(0f, toY - fromY));
            var list = new List<float>();
            for (int k = 0; k < 5; k++)
            {
                float v = Math.Min(cap, b + 3f * k);
                if (list.Count == 0 || v > list[list.Count - 1] + 0.01f) list.Add(v);
            }
            return list.ToArray();
        }

        public static float Duration(float flat)
        {
            if (float.IsNaN(flat) || flat < 0f) flat = 0f;
            return 1.2f + 4.8f * (1f - (float)Math.Exp(-flat / 120f));
        }

        public static int Samples(float flat) => Math.Min(160, Math.Max(12, (int)Math.Ceiling(Math.Max(0f, flat) / 2f)));
    }

    /// <summary>The body pose of a super jump: squash and stretch (one factor s), a tumble and a landing wobble.</summary>
    public static class SuperJumpPose
    {
        public const float WindUpScale = 0.55f;
        public const float RiseScale = 1.35f;
        public const float LandScale = 0.6f;
        public const float WobbleSeconds = 0.4f;
        public const float TurnsPerSecond = 0.6f;

        /// <summary>The factor while winding up. t is 0 to 1 within the wind-up. A longer charge sinks deeper and trembles more.</summary>
        public static float WindUp(float t, float strength = 0f)
        {
            t = Math.Max(0f, Math.Min(1f, t));
            float sink = 1f - (1f - WindUpScale + 0.15f * strength) * (float)Math.Sin(t * Math.PI / 2.0);
            float tremble = 0.03f * (1f + strength) * t * (float)Math.Sin(t * 60.0);
            return sink + tremble;
        }

        /// <summary>The factor in flight. f is 0 to 1 along the arc. Tall on the way up, round at the top and on the way down.</summary>
        public static float Flight(float f)
        {
            f = Math.Max(0f, Math.Min(1f, f));
            if (f < 0.5f)
            {
                float k = 1f - f / 0.5f; // 1 at take-off, 0 at the top
                return 1f + (RiseScale - 1f) * (float)Math.Sin(Math.Min(1f, f / 0.1f) * Math.PI / 2.0) * k;
            }
            return 1f;
        }

        /// <summary>The tumble angle in degrees after <paramref name="seconds"/> in the air.</summary>
        public static float TumbleDegrees(float seconds) => 360f * TurnsPerSecond * Math.Max(0f, seconds) * 0.25f % 360f;

        /// <summary>The way the sky beam points for a tumble of <paramref name="tumbleDegrees"/> about the body's X axis. 0 is straight up, 180 is straight down.</summary>
        public static (float X, float Y, float Z) BeamDirection(float tumbleDegrees)
        {
            double r = tumbleDegrees * Math.PI / 180.0;
            return (0f, (float)Math.Cos(r), (float)Math.Sin(r));
        }

        public const float RightingSeconds = 0.2f;

        /// <summary>The tumble angle after touchdown: eases from <paramref name="fromDegrees"/> to 0 over <see cref="RightingSeconds"/>, the short way round.</summary>
        public static float RightingDegrees(float fromDegrees, float secondsSinceLand)
        {
            float a = fromDegrees % 360f;
            if (a > 180f) a -= 360f;
            else if (a < -180f) a += 360f;
            if (secondsSinceLand >= RightingSeconds) return 0f;
            float u = Math.Max(0f, secondsSinceLand) / RightingSeconds;
            return a * (1f - u * u * (3f - 2f * u));
        }

        /// <summary>The factor after landing. A squash to 0.6, then a damped wobble over 0.4 s. 1 once done.</summary>
        public static float Land(float seconds)
        {
            if (seconds < 0f) return 1f;
            if (seconds >= WobbleSeconds) return 1f;
            float u = seconds / WobbleSeconds;
            float amp = (1f - LandScale) * (float)Math.Pow(1f - u, 2.0);
            return 1f - amp * (float)Math.Cos(u * 2.5 * 2.0 * Math.PI);
        }
    }

    /// <summary>The one tumble angle that poses both the body and the sky beam. In flight it is the tumble; after touchdown it eases to 0.</summary>
    public struct SuperJumpTilt
    {
        public float Degrees;
        private bool _landing;
        private float _from, _at;

        public void Fly(float degrees) { Degrees = degrees; _landing = false; }

        public void Snap() { Degrees = 0f; _landing = false; }

        /// <summary>Touchdown at <paramref name="now"/>: the angle eases from where it is. Does nothing at 0.</summary>
        public void Land(float now)
        {
            if (Degrees == 0f) return;
            _landing = true; _from = Degrees; _at = now;
        }

        /// <summary>The angle at <paramref name="now"/>. Exactly 0 once righted.</summary>
        public float Tick(float now)
        {
            if (!_landing) return Degrees;
            Degrees = SuperJumpPose.RightingDegrees(_from, now - _at);
            if (Degrees == 0f) _landing = false;
            return Degrees;
        }
    }

    /// <summary>The boing and the landing thud, made in code. Lower for a bigger slime.</summary>
    public static class SuperJumpBoing
    {
        public const int SampleRate = 22050;
        public const float Seconds = 0.45f;
        public const float ThudSeconds = 0.2f;
        public const float Peak = 0.8f;
        public const float SmallHz = 420f;
        public const float LargeHz = 110f;

        public static float BaseHz(int stage, int maxStage)
        {
            if (maxStage <= 0) return SmallHz;
            int s = Math.Min(Math.Max(0, stage), maxStage);
            return SmallHz * (float)Math.Pow(LargeHz / SmallHz, s / (double)maxStage);
        }

        public static float[] Samples(float baseHz)
        {
            int n = (int)(SampleRate * Seconds);
            var data = new float[n];
            double phase = 0.0;
            int attack = Math.Max(1, (int)(0.006f * SampleRate));
            for (int k = 0; k < n; k++)
            {
                float pos = k / (float)(n - 1);
                double swoop = 0.55 + 0.9 * Math.Exp(-5.0 * pos); // starts high, swoops down
                double vib = 1.0 + 0.05 * Math.Sin(2.0 * Math.PI * 22.0 * pos * Seconds) * (1.0 - pos);
                phase += 2.0 * Math.PI * baseHz * swoop * vib / SampleRate;
                double fade = Math.Cos(Math.PI / 2.0 * pos);
                float env = (float)(fade * fade);
                if (k < attack) env *= (float)(0.5 * (1.0 - Math.Cos(Math.PI * k / attack)));
                data[k] = Peak * env * (float)(Math.Sin(phase) + 0.3 * Math.Sin(2.0 * phase)) / 1.3f;
            }
            data[0] = 0f;
            data[n - 1] = 0f;
            return data;
        }

        public static float[] ThudSamples(float baseHz)
        {
            int n = (int)(SampleRate * ThudSeconds);
            var data = new float[n];
            double phase = 0.0;
            float hz = Math.Max(50f, baseHz * 0.35f);
            for (int k = 0; k < n; k++)
            {
                float pos = k / (float)(n - 1);
                phase += 2.0 * Math.PI * hz * (1.0 - 0.4 * pos) / SampleRate;
                float env = (float)Math.Exp(-9.0 * pos);
                if (k < 40) env *= k / 40f;
                data[k] = 0.6f * env * (float)Math.Sin(phase);
            }
            data[0] = 0f;
            data[n - 1] = 0f;
            return data;
        }

        /// <summary>The volume: the setting, never over 1.</summary>
        public static float Volume(float setting) => Math.Max(0f, Math.Min(1f, setting));
    }

    public enum SpotReject { None, NoFloor, Body, Water, Roof, Building, Turret, Mine, Slime, DoorLane, Wander }

    [Flags]
    public enum SpotWaiver { None = 0, DoorLane = 1, Slime = 2 }

    public struct SuperJumpPick
    {
        public bool Found;
        public List<(float x, float y, float z)> Spots;
        public SpotWaiver Waived;
        public int Tried, NoFloor, Body, Water, Roof, Building, Turret, Mine, Slime, DoorLane, Wander;

        /// <summary>"12 tried, 3 no floor, 2 water" with the empty causes left out.</summary>
        public string Counts()
        {
            var sb = new StringBuilder();
            sb.Append(Tried.ToString(CultureInfo.InvariantCulture)).Append(" tried");
            void Add(int n, string name) { if (n > 0) sb.Append(", ").Append(n.ToString(CultureInfo.InvariantCulture)).Append(' ').Append(name); }
            Add(NoFloor, "no floor"); Add(Body, "no room"); Add(Water, "water"); Add(Roof, "roof"); Add(Building, "inside a building");
            Add(Turret, "turret fire"); Add(Mine, "mine"); Add(Slime, "slime"); Add(DoorLane, "door lane"); Add(Wander, "wander-blocked");
            return sb.ToString();
        }
    }

    /// <summary>Picks the landing spots near a destination.</summary>
    public static class SuperJumpSpots
    {
        public const int MaxPicks = 6;
        public const float MinRing = 1f;
        public const float MaxRing = 6f;
        /// <summary>The ring limit after two identical refusals.</summary>
        public const float MaxRingWide = 12f;

        /// <summary>A wider ring of spots, out to <see cref="MaxRingWide"/>, with more points per ring.</summary>
        public static List<(float x, float z)> WideCandidates((float x, float z) dest, float bodyRadius, float maxRing = MaxRingWide)
        {
            var list = new List<(float x, float z)>();
            list.AddRange(LaunchSpots.RingPoints(dest, MinRing + bodyRadius, maxRing + bodyRadius, 12, 6));
            return list;
        }

        /// <summary>How far past the rescue ring the wider plan reaches.</summary>
        public const float RescueExtraRing = 6f;

        /// <summary>The spots for a wider try: the normal spots, then a wider ring. A rescue ring already reaches <see cref="HelperJump.RescueWideMeters"/>, so its wider ring goes beyond that.</summary>
        public static List<(float x, float z)> Widened(IReadOnlyList<(float x, float z)> normal, (float x, float z) dest, float bodyRadius, bool rescue)
        {
            var list = new List<(float x, float z)>(normal);
            list.AddRange(WideCandidates(dest, bodyRadius, rescue ? HelperJump.RescueWideMeters + RescueExtraRing : MaxRingWide));
            return list;
        }

        /// <summary>Candidates on rings round the destination, nearest ring first. The first is the destination itself.</summary>
        public static List<(float x, float z)> Candidates((float x, float z) dest, float bodyRadius)
        {
            var list = new List<(float x, float z)> { dest };
            list.AddRange(LaunchSpots.RingPoints(dest, MinRing + bodyRadius, MaxRing + bodyRadius, 8, 4));
            return list;
        }

        /// <summary>
        /// Tests each candidate with <paramref name="probe"/>, which returns the ground height or the cause of the refusal.
        /// Players and reservations always block. For a rescue, pass slime discs separately and test the arc
        /// before accepting the first reachable spot. Ordinary jumps take up to <see cref="MaxPicks"/> floor spots.
        /// </summary>
        public static SuperJumpPick Pick(IReadOnlyList<(float x, float z)> candidates, float bodyRadius,
            IReadOnlyCollection<(float x, float z, float r)> discs, Func<(float x, float z), (float? y, SpotReject why)> probe, int max = MaxPicks,
            IReadOnlyCollection<(float x, float z, float r)>? rescueSlimes = null,
            Func<(float x, float y, float z), bool>? clearArc = null)
        {
            var res = new SuperJumpPick { Spots = new List<(float x, float y, float z)>() };
            foreach (var c in candidates)
            {
                if (DriveDeadline.Expired) break;
                if (res.Spots.Count >= max) break;
                res.Tried++;
                if (!HopTargets.IsClear(c, bodyRadius, discs)) { res.Slime++; continue; }
                var (y, why) = probe(c);
                // A rescue still checks players and reservations above, and all hazards before the lane.
                bool lane = rescueSlimes != null && why == SpotReject.DoorLane;
                if (!y.HasValue || (why != SpotReject.None && !lane))
                {
                    switch (why)
                    {
                        case SpotReject.Body: res.Body++; break;
                        case SpotReject.Water: res.Water++; break;
                        case SpotReject.Roof: res.Roof++; break;
                        case SpotReject.Building: res.Building++; break;
                        case SpotReject.Turret: res.Turret++; break;
                        case SpotReject.Mine: res.Mine++; break;
                        case SpotReject.Slime: res.Slime++; break;
                        case SpotReject.DoorLane: res.DoorLane++; break;
                        case SpotReject.Wander: res.Wander++; break;
                        default: res.NoFloor++; break;
                    }
                    continue;
                }
                var spot = (c.x, y.Value, c.z);
                if (clearArc != null && !clearArc(spot)) continue;
                res.Spots.Add(spot);
                if (rescueSlimes != null)
                {
                    if (lane) res.Waived |= SpotWaiver.DoorLane;
                    if (!HopTargets.IsClear(c, bodyRadius, rescueSlimes)) res.Waived |= SpotWaiver.Slime;
                    break; // first reachable rescue spot, in distance order
                }
            }
            res.Found = res.Spots.Count > 0;
            return res;
        }
    }

    /// <summary>The log lines of the super jump.</summary>
    public static class SuperJumpLog
    {
        public static string Line(string kind, int stage, string reason, (float x, float y, float z) from, (float x, float y, float z) to, float meters, float seconds, float charge) =>
            "Slime super jump (" + kind + ", stage " + stage.ToString(CultureInfo.InvariantCulture) + "): " + reason + ", from " + P(from) + " to " + P(to)
            + ", " + F(meters) + " m, charge " + F(charge) + " s, flight " + F(seconds) + " s";

        public static string RescueSpotLine((float x, float y, float z) spot, float meters, SpotWaiver waived, bool widened)
        {
            string rules = waived == SpotWaiver.None ? "none" :
                waived == SpotWaiver.DoorLane ? "door lane" : waived == SpotWaiver.Slime ? "slime" : "door lane and slime";
            return "Rescue Slime landing " + P(spot) + ", " + F(meters) + " m from player, waived " + rules
                + (widened ? ", widened ring" : "");
        }

        public static string AboardAllowedLine(string kind, string why, float clearance) =>
            "Slime aboard super jump allowed (" + kind + "): " + why + ", ceiling clearance " + F(clearance) + " m";

        public static string AboardRefusedLine(string kind, string why) =>
            "Slime aboard super jump refused (" + kind + "): " + why;

        public static string RefusedLine(string kind, string reason, string tally) =>
            "Slime super jump refused (" + kind + "): " + reason + (string.IsNullOrEmpty(tally) ? "" : " (" + tally + ")");

        private static string P((float x, float y, float z) p) => "(" + F(p.x) + ", " + F(p.y) + ", " + F(p.z) + ")";
        private static string F(float v) => v.ToString("0.0", CultureInfo.InvariantCulture);
    }
}
