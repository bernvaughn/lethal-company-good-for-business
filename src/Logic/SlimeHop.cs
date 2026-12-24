using System;
using System.Collections.Generic;

namespace GoodForBusiness.Logic
{
    /// <summary>Hop timing settings. Call Normalize before use.</summary>
    public struct HopSettings
    {
        public float IdleMin;
        public float IdleMax;
        public int HopsMin;
        public int HopsMax;
        public bool Enabled;

        public HopSettings Normalize()
        {
            var s = this;
            s.IdleMin = ConfigRules.Clamp(s.IdleMin, ConfigRules.IdleSecondsMin, ConfigRules.IdleSecondsMax);
            s.IdleMax = ConfigRules.Clamp(s.IdleMax, ConfigRules.IdleSecondsMin, ConfigRules.IdleSecondsMax);
            if (s.IdleMin > s.IdleMax) { var t = s.IdleMin; s.IdleMin = s.IdleMax; s.IdleMax = t; }
            s.HopsMin = ConfigRules.Clamp(s.HopsMin, ConfigRules.HopsCountMin, ConfigRules.HopsCountMax);
            s.HopsMax = ConfigRules.Clamp(s.HopsMax, ConfigRules.HopsCountMin, ConfigRules.HopsCountMax);
            if (s.HopsMin > s.HopsMax) { var t = s.HopsMin; s.HopsMin = s.HopsMax; s.HopsMax = t; }
            return s;
        }
    }

    public enum HopEvent { None, StartHop }

    /// <summary>The idle and hopping loop of one slime. Pure logic, driven by the host.</summary>
    public sealed class HopSchedule
    {
        public const float PauseBetweenHops = 0.3f;

        private float _timer = -1f;
        private bool _hopping;
        private int _hopsLeft;
        private bool _hopInFlight;

        public bool IsHopping => _hopping;
        public int HopsLeft => _hopsLeft;
        public float IdleRemaining => _timer;

        /// <summary>Advance by dt. Returns StartHop when the caller must pick a target and start one hop.</summary>
        public HopEvent Tick(float dt, bool canHop, HopSettings settings, Random rng)
        {
            settings = settings.Normalize();
            if (!settings.Enabled || !canHop)
            {
                Reset();
                return HopEvent.None;
            }
            if (_hopping)
            {
                if (_hopInFlight) return HopEvent.None;
                _timer -= dt;
                if (_timer > 0f) return HopEvent.None;
                if (_hopsLeft <= 0) { EndHopping(); return HopEvent.None; }
                _hopInFlight = true;
                _hopsLeft--;
                return HopEvent.StartHop;
            }
            if (_timer < 0f) _timer = NextIdle(settings, rng);
            _timer -= dt;
            if (_timer > 0f) return HopEvent.None;
            _hopping = true;
            _hopsLeft = rng.Next(settings.HopsMin, settings.HopsMax + 1);
            _hopInFlight = true;
            _hopsLeft--;
            return HopEvent.StartHop;
        }

        /// <summary>The current hop ended. Wait a moment, then hop again or go idle.</summary>
        public void Landed()
        {
            _hopInFlight = false;
            _timer = PauseBetweenHops;
        }

        /// <summary>No valid target. Stop hopping and idle.</summary>
        public void NoTarget() => EndHopping();

        public void Reset()
        {
            _hopping = false;
            _hopInFlight = false;
            _hopsLeft = 0;
            _timer = -1f;
        }

        private void EndHopping()
        {
            _hopping = false;
            _hopInFlight = false;
            _hopsLeft = 0;
            _timer = -1f;
        }

        private static float NextIdle(HopSettings s, Random rng) =>
            s.IdleMin + (float)rng.NextDouble() * (s.IdleMax - s.IdleMin);
    }

    /// <summary>The shape of one hop.</summary>
    public static class HopArc
    {
        public const float SquashSeconds = 0.2f;
        public const float SquashDepth = 0.7f;

        /// <summary>Height above the line from start to end at t in 0..1.</summary>
        public static float Height(float t, float peak)
        {
            if (t < 0f) t = 0f;
            if (t > 1f) t = 1f;
            return 4f * peak * t * (1f - t);
        }

        /// <summary>Scale (xz, y) at seconds since landing. It dips and returns to 1.</summary>
        public static (float xz, float y) Squash(float secondsSinceLanding)
        {
            if (secondsSinceLanding < 0f || secondsSinceLanding >= SquashSeconds) return (1f, 1f);
            float k = (float)Math.Sin(secondsSinceLanding / SquashSeconds * Math.PI);
            float y = 1f - (1f - SquashDepth) * k;
            float xz = 1f + (1f - SquashDepth) * 0.5f * k;
            return (xz, y);
        }
    }

    /// <summary>Choosing and checking hop targets on the floor plane (x, z).</summary>
    public static class HopTargets
    {
        public const int CandidateCount = 12;

        /// <summary>Spots around from, nearest to the heading (radians) first, within +-90 degrees.</summary>
        public static List<(float x, float z)> Candidates(
            (float x, float z) from, float heading, float minDist, float maxDist, Random rng)
        {
            var list = new List<(double off, float x, float z)>();
            for (int i = 0; i < CandidateCount; i++)
            {
                double off = (rng.NextDouble() * 2.0 - 1.0) * Math.PI / 2.0;
                double d = minDist + rng.NextDouble() * (maxDist - minDist);
                double a = heading + off;
                list.Add((Math.Abs(off), from.x + (float)(Math.Sin(a) * d), from.z + (float)(Math.Cos(a) * d)));
            }
            list.Sort((p, q) => p.off.CompareTo(q.off));
            var res = new List<(float x, float z)>(list.Count);
            foreach (var c in list) res.Add((c.x, c.z));
            return res;
        }

        /// <summary>False when the spot overlaps any disc (x, z, radius).</summary>
        public static bool IsClear((float x, float z) spot, float radius, IEnumerable<(float x, float z, float r)> others)
        {
            foreach (var o in others)
            {
                float dx = spot.x - o.x, dz = spot.z - o.z;
                float r = radius + o.r;
                if (dx * dx + dz * dz < r * r) return false;
            }
            return true;
        }

        /// <summary>True when the spot is inside the box, shrunk by margin.</summary>
        public static bool InBox((float x, float z) spot, (float x, float z) min, (float x, float z) max, float margin) =>
            spot.x >= min.x + margin && spot.x <= max.x - margin &&
            spot.z >= min.z + margin && spot.z <= max.z - margin;

        /// <summary>True when the spot is farther than radius from the keep-out point.</summary>
        public static bool OutsideKeepOut((float x, float z) spot, (float x, float z) door, float radius)
        {
            float dx = spot.x - door.x, dz = spot.z - door.z;
            return dx * dx + dz * dz > radius * radius;
        }

        public static bool ShipIsStill(bool inShipPhase, bool shipHasLanded, bool shipIsLeaving) =>
            !shipIsLeaving && (inShipPhase || shipHasLanded);
    }
}
