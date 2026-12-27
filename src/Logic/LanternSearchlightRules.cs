using System;
using System.Collections.Generic;
using System.Globalization;

namespace GoodForBusiness.Logic
{
    /// <summary>One monster the searchlight may pick.</summary>
    public struct SearchCandidate
    {
        public string? Name;
        public float ShipMeters;
        public bool Outside;
        public bool Dead;
        public ulong Id;
    }

    /// <summary>Rules for the too-big Lantern's searchlight and door glow. No Unity types.</summary>
    public static class LanternSearchlightRules
    {
        public const float SweepDegreesPerSecond = 20f;
        public const float PulseSeconds = 1f, MinPulse = 0.3f;
        public static readonly (float r, float g, float b) Red = (1f, 0.1f, 0.05f);

        /// <summary>Blend from gold (t = 0, at the slime) to red (t = 1, at the target). t is clamped to 0..1.</summary>
        public static (float r, float g, float b) BeamColor((float r, float g, float b) gold, float t)
        {
            t = t < 0f ? 0f : t > 1f ? 1f : t;
            if (t >= 1f) return Red;
            return (gold.r + (Red.r - gold.r) * t, gold.g + (Red.g - gold.g) * t, gold.b + (Red.b - gold.b) * t);
        }

        /// <summary>Brightness (clamped to 0..1) times the day/night factor times the size boost.</summary>
        public static float BeamStrength(float brightness, float factor, float boost)
        {
            brightness = brightness < 0f ? 0f : brightness > 1f ? 1f : brightness;
            return brightness * factor * boost;
        }

        /// <summary>0..1 alarm pulse, period PulseSeconds, 1 at 0 s.</summary>
        public static float Pulse(double seconds)
            => (float)(0.5 + 0.5 * Math.Cos(2.0 * Math.PI * seconds / PulseSeconds));

        /// <summary>The pulse scaled so the spot never goes fully dark.</summary>
        public static float PulseLevel(double seconds) => MinPulse + (1f - MinPulse) * Pulse(seconds);

        /// <summary>
        /// Index of the eligible monster nearest the ship, or -1. Skipped: dead, inside, beyond reach, harmless,
        /// on the slime ignore list or on the searchlight ignore list. A tie goes to the lower id.
        /// </summary>
        public static int Pick(IReadOnlyList<SearchCandidate> c, int count, float reach, ISet<string> ignored, ISet<string> harmless, ISet<string> extra)
        {
            int best = -1;
            for (int i = 0; i < count && i < c.Count; i++)
            {
                var m = c[i];
                if (m.Dead || !m.Outside || m.ShipMeters > reach) continue;
                if (!string.IsNullOrEmpty(m.Name))
                {
                    var n = m.Name!.Trim();
                    if (SlimeCombat.IsHarmless(n, harmless) || ignored.Contains(n) || extra.Contains(n)) continue;
                }
                if (best < 0 || m.ShipMeters < c[best].ShipMeters || (m.ShipMeters == c[best].ShipMeters && m.Id < c[best].Id)) best = i;
            }
            return best;
        }

        /// <summary>Base reach, plus half of it for each size stage above the first too-big stage. Never below base.</summary>
        public static float Reach(float baseMeters, int stage, int firstTooBig)
        {
            if (firstTooBig < 0 || stage <= firstTooBig) return baseMeters;
            return baseMeters * (1f + 0.5f * (stage - firstTooBig));
        }

        /// <summary>Index of the leader Lantern: the highest stage, then the lowest id. -1 when none.</summary>
        public static int Leader(IReadOnlyList<(int stage, ulong id)> live, int count)
        {
            int best = -1;
            for (int i = 0; i < count && i < live.Count; i++)
            {
                if (best < 0 || live[i].stage > live[best].stage || (live[i].stage == live[best].stage && live[i].id < live[best].id)) best = i;
            }
            return best;
        }

        public static string LockLog(string name, float meters)
            => "Lantern searchlight: locks on " + name + " at " + meters.ToString("0", CultureInfo.InvariantCulture) + " m from the ship";

        public const string NothingLog = "Lantern searchlight: nothing in reach";

        public static string DoorLog(int n) => "Lantern door glow: " + n.ToString(CultureInfo.InvariantCulture) + " doors";
    }
}
