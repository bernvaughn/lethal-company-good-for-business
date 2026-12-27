using System;

namespace GoodForBusiness.Logic
{
    /// <summary>What a slime burst looks like. Every number comes from the pure rules below.</summary>
    public struct BurstPlan
    {
        public int Blobs;
        public float Speed;
        public float Spread;
        public float Height;
        public float BlobSize;
        public float Volume;
        public float SwellSeconds;
        public float SwellScale;
        public float ItemThrowMeters;
    }

    /// <summary>The rules for the burst of a dying slime. Pure, so a test can check them.</summary>
    public static class DeathBurst
    {
        public const int PerBurstMax = 60;
        public const int MaxLive = 200;
        /// <summary>A player hit this soon after a blast near the slime counts as an explosive death.</summary>
        public const float BlastWindowSeconds = 0.5f;
        public const float ShrinkSeconds = 1.5f;
        public const float PuffSeconds = 0.2f;
        public const float PuffScale = 1.15f;

        private static readonly string[] Keywords =
            { "rocket", "launcher", "rpg", "grenade", "bomb", "missile", "explosive", "dynamite", "c4" };

        public static bool IsExplosiveWeapon(string? heldItemName)
        {
            if (string.IsNullOrEmpty(heldItemName)) return false;
            string name = heldItemName!.ToLowerInvariant();
            foreach (var k in Keywords)
                if (name.Contains(k)) return true;
            return false;
        }

        public static bool IsExplosiveDeath(bool explosionHit, bool recentBlastNear, string? heldItemName)
            => explosionHit || recentBlastNear || IsExplosiveWeapon(heldItemName);

        public static BurstPlan Plan(bool explosive, float bodyScale, int liveBlobs, int maxLive)
        {
            if (float.IsNaN(bodyScale) || bodyScale < 0.1f) bodyScale = 0.1f;
            if (bodyScale > 20f) bodyScale = 20f;
            if (liveBlobs < 0) liveBlobs = 0;
            float boom = explosive ? 1f : 0f;
            int want = (int)Math.Round((10f + 3f * bodyScale) * (explosive ? 2.5f : 1f));
            int room = Math.Max(0, maxLive - liveBlobs);
            return new BurstPlan
            {
                Blobs = Math.Max(0, Math.Min(Math.Min(want, PerBurstMax), room)),
                Speed = (3f + 0.6f * bodyScale) * (explosive ? 2f : 1f),
                Spread = (1.2f + 0.8f * bodyScale) * (explosive ? 2f : 1f),
                Height = (1.2f + 0.3f * bodyScale) * (explosive ? 1.6f : 1f),
                BlobSize = 0.12f + 0.06f * bodyScale,
                Volume = explosive ? 1.0f : 0.6f,
                SwellSeconds = explosive ? 0.15f : 0.45f,
                SwellScale = 1.35f,
                ItemThrowMeters = boom > 0f ? Math.Min(4f, 2.5f + 0.1f * bodyScale) : 0f,
            };
        }

        /// <summary>Scale of the fallback shrink: a short puff up, then an ease-in down to 0.</summary>
        public static float ShrinkFactor(float elapsed, float seconds)
        {
            if (float.IsNaN(elapsed) || elapsed < 0f) elapsed = 0f;
            if (float.IsNaN(seconds) || seconds < 0.1f) seconds = 0.1f;
            if (elapsed >= seconds) return 0f;
            if (elapsed < PuffSeconds) return 1f + (PuffScale - 1f) * (elapsed / PuffSeconds);
            float u = (elapsed - PuffSeconds) / Math.Max(0.01f, seconds - PuffSeconds);
            return PuffScale * (1f - u * u);
        }
    }

    /// <summary>A code-made wet splat: a noise burst through a falling low-pass, plus a short low thump.</summary>
    public static class SplatSound
    {
        public const int SampleRate = 22050;

        public static float[] Samples(bool big)
        {
            float seconds = big ? 0.6f : 0.35f;
            int n = (int)(SampleRate * seconds);
            var data = new float[n];
            uint seed = big ? 12345u : 54321u;
            float lp = 0f;
            double phase = 0.0;
            for (int k = 0; k < n; k++)
            {
                float pos = k / (float)(n - 1);
                seed = seed * 1664525u + 1013904223u;
                float noise = ((seed >> 8) / (float)(1 << 24)) * 2f - 1f;
                float a = 0.55f * (1f - pos) + 0.04f;
                lp += a * (noise - lp);
                float env = (float)Math.Pow(1f - pos, 2.0) * Math.Min(1f, pos * 60f);
                double f = 120.0 - 70.0 * pos;
                phase += 2.0 * Math.PI * f / SampleRate;
                float thump = pos < 0.25f ? (float)Math.Sin(phase) * (1f - pos / 0.25f) : 0f;
                data[k] = Math.Max(-1f, Math.Min(1f, 0.9f * lp * env * 1.8f + 0.5f * thump));
            }
            data[n - 1] = 0f;
            return data;
        }
    }
}
