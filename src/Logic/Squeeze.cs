using System;
using System.Collections.Generic;

namespace GoodForBusiness.Logic
{
    /// <summary>The verdict for a hop through an opening. The landing always needs the whole body.</summary>
    public enum SqueezeVerdict { Fits, Squeeze, TooNarrow, FarSideBlocked, Occupied, ExitDoor }

    /// <summary>
    /// The squeeze rule: a hop may pass an opening narrower than the body when the far side has room for the whole body
    /// and the opening is at least a share of the body width. Pure maths for the hopper, the floor jump and the tests.
    /// </summary>
    public static class Squeeze
    {
        public const float MinFactor = 0.2f;
        public const float MaxFactor = 1f;
        public const float DefaultFactor = 0.33f;
        /// <summary>Half width of the path box, as a share of the body radius. The same box the strict check uses.</summary>
        public const float BoxShare = 0.9f;

        /// <summary>Opening width (m) the hop box test needs: the box half width (BoxShare of the radius) times the factor, both sides. The log shows this.</summary>
        public static float NeededOpening(float radius, float factor) => 2f * BoxShare * radius * ClampFactor(factor);

        /// <summary>Refusals at one spot before the indoor slip passes a narrow opening.</summary>
        public const int SlipRefusals = 2;
        /// <summary>Narrowest opening (m) the indoor slip passes at all. Below it the way is shut.</summary>
        public const float SlipMinOpening = 0.3f;

        /// <summary>
        /// The indoor slip: a scripted squeeze past a narrow opening the hop test refused. Only in the facility, only after
        /// SlipRefusals PathBlocked or BodyBlocked refusals at one spot with a measured opening, on a complete nav path,
        /// and only when the far spot is within maxHop and nothing stands on the segment or at the opening.
        /// </summary>
        public static bool SlipAllowed(bool inFacility, HopRefusal refusal, float narrowOpening, int narrowRefusalsHere, bool navSegmentComplete,
            float segmentMeters, float maxHop, bool pathClear, bool openingFree)
        {
            if (!inFacility) return false;
            if (refusal != HopRefusal.PathBlocked && refusal != HopRefusal.BodyBlocked) return false;
            if (narrowOpening < SlipMinOpening) return false;
            if (narrowRefusalsHere < SlipRefusals) return false;
            if (!navSegmentComplete || segmentMeters <= 0.05f || segmentMeters > maxHop) return false;
            return pathClear && openingFree;
        }

        public static float ClampFactor(float factor) => Math.Min(MaxFactor, Math.Max(MinFactor, factor));

        /// <summary>Width (m) of an opening from its clear half width.</summary>
        public static float OpeningWidth(float clearHalf) => 2f * clearHalf;

        /// <summary>Radius of the floor-jump arc sphere. Factor 1 keeps today's half radius.</summary>
        public static float ArcRadius(float radius, float factor) => Math.Max(0.15f, Math.Min(0.5f, ClampFactor(factor)) * radius);

        /// <summary>Narrowest landing spot width (m) a floor jump accepts.</summary>
        public static float MinSpotWidth(float radius, float factor) => ClampFactor(factor) * 2f * radius;

        public static SqueezeVerdict Decide(bool landingClear, bool fullClear, bool squeezedClear, bool pathOccupied, bool crossesExitDoor, bool tooBig, bool farSideFree = true)
        {
            if (!landingClear || !farSideFree) return SqueezeVerdict.FarSideBlocked;
            if (fullClear) return SqueezeVerdict.Fits;
            if (!squeezedClear) return SqueezeVerdict.TooNarrow;
            if (pathOccupied) return SqueezeVerdict.Occupied;
            if (tooBig && crossesExitDoor) return SqueezeVerdict.ExitDoor;
            return SqueezeVerdict.Squeeze;
        }

        /// <summary>True when no disc lies within its radius plus halfWidth of the segment a-b.</summary>
        public static bool SegmentClear((float x, float z) a, (float x, float z) b, float halfWidth, IReadOnlyList<(float x, float z, float r)> discs)
        {
            float dx = b.x - a.x, dz = b.z - a.z;
            float len2 = dx * dx + dz * dz;
            foreach (var d in discs)
            {
                float t = len2 < 1e-6f ? 0f : Math.Min(1f, Math.Max(0f, ((d.x - a.x) * dx + (d.z - a.z) * dz) / len2));
                float px = a.x + dx * t - d.x, pz = a.z + dz * t - d.z;
                float reach = d.r + halfWidth;
                if (px * px + pz * pz < reach * reach) return false;
            }
            return true;
        }

        /// <summary>True when the flat segment a-b crosses the line c-d (the door plane, widened by pad at both ends).</summary>
        public static bool CrossesLine((float x, float z) a, (float x, float z) b, (float x, float z) c, (float x, float z) d, float pad)
        {
            float ex = d.x - c.x, ez = d.z - c.z;
            float el = (float)Math.Sqrt(ex * ex + ez * ez);
            if (el < 1e-4f) return false;
            ex /= el; ez /= el;
            c = (c.x - ex * pad, c.z - ez * pad);
            d = (d.x + ex * pad, d.z + ez * pad);
            float r1 = Side(c, d, a), r2 = Side(c, d, b), s1 = Side(a, b, c), s2 = Side(a, b, d);
            return r1 * r2 <= 0f && s1 * s2 <= 0f;
        }

        private static float Side((float x, float z) p, (float x, float z) q, (float x, float z) r) =>
            (q.x - p.x) * (r.z - p.z) - (q.z - p.z) * (r.x - p.x);
    }

    /// <summary>Host side. One slime squeezes through a given opening at a time: a claim holds the spot for a while.</summary>
    public sealed class OpeningClaims
    {
        public const float Radius = 1.5f;
        private struct Claim { public int Owner; public float X, Z, Until; }
        private readonly List<Claim> _claims = new List<Claim>();

        public static readonly OpeningClaims Shared = new OpeningClaims();

        public bool IsBusy(int owner, float x, float z, float now)
        {
            Prune(now);
            foreach (var c in _claims)
            {
                if (c.Owner == owner) continue;
                float dx = c.X - x, dz = c.Z - z;
                if (dx * dx + dz * dz < Radius * Radius) return true;
            }
            return false;
        }

        public bool TryClaim(int owner, float x, float z, float now, float seconds)
        {
            if (IsBusy(owner, x, z, now)) return false;
            _claims.RemoveAll(c => c.Owner == owner);
            _claims.Add(new Claim { Owner = owner, X = x, Z = z, Until = now + seconds });
            return true;
        }

        public void Clear() => _claims.Clear();
        private void Prune(float now) => _claims.RemoveAll(c => c.Until <= now);
    }
}
