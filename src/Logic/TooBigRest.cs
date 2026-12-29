using System;

namespace GoodForBusiness.Logic
{
    /// <summary>Where a too-big slime rests while the ship is landed: beside the hull, never in the exit door or its lane.</summary>
    public static class TooBigRest
    {
        /// <summary>Same as ShipClearance.DoorKeepOut: the keep-clear radius round the exit door.</summary>
        public const float DoorKeepOut = 1.5f;

        /// <summary>True while a too-big slime has the ground rest spot as its home. Aboard in orbit, descent and take-off the deck stays home.</summary>
        public static bool OnGround(bool landed, bool leaving, bool inShipPhase, bool recallActive, float recallSecondsLeft) =>
            landed && !leaving && !inShipPhase && !(recallActive && recallSecondsLeft <= 0f);

        /// <summary>
        /// True when a body of radius r at p is clear of the door lane and of the door-to-ramp segment, by one body width of gap.
        /// All values are ship-local XZ.
        /// </summary>
        public static bool ClearOfDoor((float x, float z) p, (float x, float z) threshold, (float x, float z) foot, (float x, float z) laneDir, float r)
        {
            if (DoorLane.Blocks(p, foot, laneDir, r)) return false;
            float need = Math.Max(DoorKeepOut + r, 3f * r);
            return SegmentDistance(p, threshold, foot) >= need;
        }

        public static float SegmentDistance((float x, float z) p, (float x, float z) a, (float x, float z) b)
        {
            float abx = b.x - a.x, abz = b.z - a.z;
            float len2 = abx * abx + abz * abz;
            float t = len2 < 1e-6f ? 0f : Math.Max(0f, Math.Min(1f, ((p.x - a.x) * abx + (p.z - a.z) * abz) / len2));
            float dx = p.x - (a.x + abx * t), dz = p.z - (a.z + abz * t);
            return (float)Math.Sqrt(dx * dx + dz * dz);
        }

        /// <summary>Times a too-big slime has been seen in the door. Due once it has stayed more than HoldSeconds.</summary>
        public struct DoorWatch
        {
            public const float HoldSeconds = 1f;
            private float _since;
            private bool _in;

            public bool Update(bool inDoor, float now, bool rescuing = false)
            {
                if (!inDoor || rescuing) { _in = false; return false; }
                if (!_in) { _in = true; _since = now; }
                return now - _since > HoldSeconds;
            }

            public void Reset() => _in = false;
        }

        /// <summary>Counts why candidate points were refused, for the "no rest spot" log.</summary>
        public sealed class RejectTally
        {
            public int NoGround, Water, Lane, Body, Hull, OutOfBand, Crowded;

            public string Describe()
            {
                var names = new[] { "no ground", "water or blocked", "door lane or stairs", "body blocked", "hull keep-out", "out of band", "crowded" };
                var counts = new[] { NoGround, Water, Lane, Body, Hull, OutOfBand, Crowded };
                int best = 0, total = 0;
                for (int i = 0; i < counts.Length; i++) { total += counts[i]; if (counts[i] > counts[best]) best = i; }
                if (total == 0) return "no candidate points";
                return $"{total} points refused, most for {names[best]} ({counts[best]})";
            }
        }
    }
}
