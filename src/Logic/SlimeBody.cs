using System;
using System.Collections.Generic;

namespace GoodForBusiness.Logic
{
    public static class SizeStep
    {
        public static bool ShouldApply(float applied, float target, float lastAt, float now, bool formChanged = false) =>
            formChanged || applied <= 0f ||
            (now - lastAt >= 3f && Math.Abs(target - applied) >= applied * 0.05f);

        /// <summary>A baby item's box scale moves in its low bits as lossyScale is rebuilt while the item moves. Within 0.1 % it is the same size.</summary>
        public const float BoxTolerance = 0.001f;

        public static bool SameBox(float applied, float next) =>
            applied > 0f && Math.Abs(next - applied) <= applied * BoxTolerance;
    }

    /// <summary>The size of a slime's body for room checks. One rule for hops, spawns, growth and recall. No Unity types.</summary>
    public static class SlimeBody
    {
        /// <summary>The radius of the drawn mesh at draw scale 1, in metres.</summary>
        public const float BaseRadius = 0.22f;
        public const float BaseHeight = 0.367f;
        public const float MaxProbeHeight = 1.5f;
        /// <summary>A baby slime item is drawn this much bigger than the mesh. A baby at BabySize 1 has this boost.</summary>
        public const float BabyBoost = 1.8f;
        /// <summary>The world radius of a baby at BabySize 1. A stage entry multiplies it.</summary>
        public const float BaseWorldRadius = BaseRadius * BabyBoost;

        /// <summary>The draw scale of a full-size slime: stage entry times the baby boost times its own variation.</summary>
        public static float DrawScale(float entry, float personal) => entry * BabyBoost * personal;

        /// <summary>The world body radius of a full-size slime. One rule for every form.</summary>
        public static float WorldRadius(float entry, float personal) => BaseWorldRadius * entry * personal;

        /// <summary>
        /// The drawn scale of a grown slime. The fill (0 baby size, 1 full size) moves the body between
        /// a baby and the full stage size, so a hurt slime shrinks and recovers.
        /// </summary>
        public static float Scale(float entry, float personal, float fill)
        {
            float full = DrawScale(entry, personal);
            float baby = BabyBoost * personal;
            if (fill < 0f) fill = 0f; else if (fill > 1f) fill = 1f;
            return baby + (full - baby) * fill;
        }

        /// <summary>The debug line for a size change.</summary>
        public static string SizeLine(string kind, int stage, float setting, float variation, float worldRadius)
            => string.Format(System.Globalization.CultureInfo.InvariantCulture,
                "Slime size: {0} stage {1}, setting {2:0.##}, variation {3:0.00}, world radius {4:0.00} m", kind, stage, setting, variation, worldRadius);

        public static float Radius(float scale) => BaseRadius * scale;
        public static float Height(float scale) => BaseHeight * scale;
        /// <summary>The height of the room probe. It is capped so a ceiling lamp never blocks a big slime.</summary>
        public static float ProbeHeight(float scale) => Math.Min(Height(scale), MaxProbeHeight);

        /// <summary>Unit directions (x, z) evenly spread around a ring. Used for the inward rays.</summary>
        public static List<(float x, float z)> RingPoints(int n)
        {
            var list = new List<(float x, float z)>();
            for (int i = 0; i < n; i++)
            {
                double a = 2.0 * Math.PI * i / n;
                list.Add(((float)Math.Sin(a), (float)Math.Cos(a)));
            }
            return list;
        }
    }

    /// <summary>Candidate spots for a body, nearest first. No Unity types.</summary>
    public static class ClearSpots
    {
        public const float Step = 0.35f;
        public const int CrowdLimit = 48;

        /// <summary>
        /// The first candidate that passes the cheap check and the costly check. Only candidates that reach the costly check count
        /// against the limit, so a crowd search sees far floor past many cheap rejects. Returns -1 when none passes.
        /// </summary>
        public static int Pick(IReadOnlyList<(float x, float z)> candidates, Func<(float x, float z), bool> cheapOk, Func<(float x, float z), bool> costlyOk, int limit)
        {
            int costly = 0;
            for (int i = 0; i < candidates.Count; i++)
            {
                if (!cheapOk(candidates[i])) continue;
                if (costly >= limit) return -1;
                costly++;
                if (costlyOk(candidates[i])) return i;
            }
            return -1;
        }

        /// <summary>
        /// A spiral of spots around start, nearest first. Every spot is inside the box shrunk by radius
        /// and outside the keep-out disc (door x, z, keep-out radius).
        /// </summary>
        public static List<(float x, float z)> Candidates(
            (float x, float z) start, float step, float maxDist,
            (float x, float z) boundsMin, (float x, float z) boundsMax, float radius,
            (float x, float z)? door, float keepOut, float minDist = 0f, int maxCandidates = int.MaxValue)
        {
            var list = new List<(float d, float x, float z)>();
            if (step <= 0f) return new List<(float, float)>();
            int rings = (int)Math.Ceiling(maxDist / step);
            for (int ring = 0; ring <= rings && list.Count < maxCandidates; ring++)
            {
                float d = ring * step;
                if (d < minDist) continue; // the inner rings, so a rescue never picks the start point
                int n = ring == 0 ? 1 : Math.Max(6, (int)Math.Ceiling(2.0 * Math.PI * d / step));
                for (int i = 0; i < n && list.Count < maxCandidates; i++)
                {
                    double a = 2.0 * Math.PI * i / n;
                    float x = start.x + (float)(Math.Sin(a) * d), z = start.z + (float)(Math.Cos(a) * d);
                    if (!HopTargets.InBox((x, z), boundsMin, boundsMax, radius)) continue;
                    if (door.HasValue && !HopTargets.OutsideKeepOut((x, z), door.Value, keepOut)) continue;
                    list.Add((d, x, z));
                }
            }
            var res = new List<(float x, float z)>(list.Count);
            foreach (var c in list) res.Add((c.x, c.z));
            return res; // rings are already in order of distance
        }
    }

    /// <summary>A step of the unstick search. Each one must end in a position that differs from the start.</summary>
    public enum UnstickStep { Near, Wide, SafePoint, InsideDoor }

    public static class UnstickSteps
    {
        public const float NearSearch = 6f;
        public const float WideSearch = 12f;

        /// <summary>The order of the steps: near spot, wider spot, a safe floor point of the walk map, the inside of the door.</summary>
        public static IReadOnlyList<(UnstickStep step, float search)> Order { get; } = new List<(UnstickStep, float)>
        {
            (UnstickStep.Near, NearSearch), (UnstickStep.Wide, WideSearch), (UnstickStep.SafePoint, 0f), (UnstickStep.InsideDoor, 0f),
        };

        /// <summary>The least move that counts as a move, in metres.</summary>
        public const float MinMove = 0.05f;

        public static float MinMoveFor(float radius) => Math.Max(0.3f, radius);

        /// <summary>Runs the steps in order until one gives a spot. The finder gets the step and its search distance. Null when none does.</summary>
        public static UnstickStep? Run(Func<UnstickStep, float, bool> find)
        {
            foreach (var (step, search) in Order)
                if (find(step, search)) return step;
            return null;
        }
    }

    /// <summary>Discs that are taken by earlier placements in one pass, such as one recall.</summary>
    public sealed class SpotClaims
    {
        private readonly List<(float x, float z, float r)> _claims = new List<(float, float, float)>();

        public int Count => _claims.Count;
        public bool IsFree(float x, float z, float r) => HopTargets.IsClear((x, z), r, _claims);
        public void Claim(float x, float z, float r) => _claims.Add((x, z, r));
        public void Clear() => _claims.Clear();
    }

    /// <summary>Why a hop target was refused.</summary>
    public enum HopRefusal { None, NotCloser, OutsideShipBox, DoorKeepOut, OtherSlime, Player, NoFloor, FloorStep, PathBlocked, BodyBlocked, OffMap, OpeningBusy, ExitDoor, DoorShut, InOpening, OffCasinoFloor }

    /// <summary>Counts refusals in one target search and names the most common.</summary>
    public sealed class RefusalTally
    {
        private readonly int[] _counts = new int[Enum.GetValues(typeof(HopRefusal)).Length];

        public void Add(HopRefusal r) => _counts[(int)r]++;
        public int Count(HopRefusal r) => _counts[(int)r];
        public void Reset() => Array.Clear(_counts, 0, _counts.Length);

        public HopRefusal Top
        {
            get
            {
                int best = 0;
                var top = HopRefusal.None;
                for (int i = 1; i < _counts.Length; i++)
                    if (_counts[i] > best) { best = _counts[i]; top = (HopRefusal)i; }
                return top;
            }
        }
    }

    /// <summary>Tracks a slime that wants to hop but does not. Rescue after 20 s, log at most every 10 s.</summary>
    public sealed class StuckWatch
    {
        public const float RescueSeconds = 20f;
        public const float LogSeconds = 10f;

        private float _wantSince = -1f;
        private float _lastLog = float.NegativeInfinity;

        public HopRefusal LastRefusal { get; private set; }

        public void NoteWant(float t) { if (_wantSince < 0f) _wantSince = t; }
        public void NoteHop() { _wantSince = -1f; LastRefusal = HopRefusal.None; }
        public void NoteRefusal(HopRefusal reason, float t) { LastRefusal = reason; NoteWant(t); }
        public void Reset() { _wantSince = -1f; LastRefusal = HopRefusal.None; }

        /// <summary>Seconds the slime has wanted to move without a hop. 0 when it is not stuck.</summary>
        public float StuckSeconds(float t) => _wantSince < 0f ? 0f : Math.Max(0f, t - _wantSince);

        public bool RescueDue(float t) => _wantSince >= 0f && t - _wantSince >= RescueSeconds;

        /// <summary>True at most once every 10 seconds. Call only after a refusal.</summary>
        public bool LogDue(float t)
        {
            if (t - _lastLog < LogSeconds) return false;
            _lastLog = t;
            return true;
        }
    }

    /// <summary>Slimes yield to a rescuer beside its player. Otherwise the higher id moves on overlap.</summary>
    public static class Separation
    {
        public const float Tolerance = 0.05f;

        public static bool ShouldYield(ulong myId, ulong otherId, float dist, float r1, float r2, bool otherRescuing = false, bool rescuing = false) =>
            !rescuing && (otherRescuing || myId > otherId) && dist < r1 + r2 - Tolerance;

        /// <summary>
        /// The heading (radians, 0 = +z, as the hop code uses it) that leads away from the overlapping discs: away from their
        /// summed push. With coincident centres the heading comes from the id, so two slimes on one point part in different directions.
        /// </summary>
        public static float AwayHeading((float x, float z) me, IReadOnlyList<(float x, float z)> overlapping, ulong id)
        {
            float sx = 0f, sz = 0f;
            foreach (var o in overlapping)
            {
                float dx = me.x - o.x, dz = me.z - o.z;
                float len = (float)Math.Sqrt(dx * dx + dz * dz);
                if (len < 0.01f) continue;
                sx += dx / len; sz += dz / len;
            }
            if (sx * sx + sz * sz < 1e-4f)
            {
                uint h = unchecked((uint)(id * 2654435761UL));
                return (h % 3600u) / 3600f * 2f * (float)Math.PI;
            }
            return (float)Math.Atan2(sx, sz);
        }
    }
}
