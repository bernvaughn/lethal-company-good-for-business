using System;

namespace GoodForBusiness.Logic
{
    /// <summary>The sounds of a too-big slime shot out of the ship: a rising rubbery creak and a loud cork pop. Pure samples, built in code.</summary>
    public static class EjectSounds
    {
        public const int SampleRate = 22050;
        /// <summary>Louder than the other slime sounds.</summary>
        public const float Volume = 1f;
        /// <summary>The door-size launch pop is quieter than the too-big shot.</summary>
        public const float DoorVolumeFactor = 0.6f;
        public const float StretchSeconds = 1f;
        public const float PopSeconds = 0.4f;

        /// <summary>About 1 s. The pitch rises, with a rubbery vibrato and creaks.</summary>
        public static float[] StretchCreak()
        {
            int n = (int)(SampleRate * StretchSeconds);
            var data = new float[n];
            var rng = new Random(11);
            double phase = 0, lp = 0;
            for (int i = 0; i < n; i++)
            {
                double t = i / (double)SampleRate;
                double u = t / StretchSeconds;
                double freq = 110 + 330 * u * u + 18 * Math.Sin(2 * Math.PI * 7 * t);
                phase += 2 * Math.PI * freq / SampleRate;
                double tone = Math.Sin(phase) + 0.35 * Math.Sin(3 * phase);
                double creak = 0.55 + 0.45 * Math.Sin(2 * Math.PI * (14 + 20 * u) * t);
                lp += ((rng.NextDouble() * 2 - 1) - lp) * 0.2;
                double env = Math.Min(1.0, i / 300.0) * (0.25 + 0.75 * u) * Math.Min(1.0, (n - i) / 200.0);
                data[i] = (float)((tone * creak * 0.55 + lp * 0.25 * creak) * env);
            }
            return Normalize(data, 0.9f);
        }

        /// <summary>About 0.4 s. A sharp click, a resonant "thoonk" falling from about 900 Hz and a short whoosh.</summary>
        public static float[] CorkPop()
        {
            int n = (int)(SampleRate * PopSeconds);
            var data = new float[n];
            var rng = new Random(13);
            double phase = 0, lp = 0;
            for (int i = 0; i < n; i++)
            {
                double t = i / (double)SampleRate;
                double freq = 160 + 740 * Math.Exp(-14 * t);
                phase += 2 * Math.PI * freq / SampleRate;
                double thoonk = Math.Sin(phase) * Math.Exp(-9 * t);
                double click = (i < 90 ? (rng.NextDouble() * 2 - 1) * (1 - i / 90.0) : 0.0) * 1.4;
                lp += ((rng.NextDouble() * 2 - 1) - lp) * 0.12;
                double whoosh = lp * Math.Exp(-5 * t) * Math.Min(1.0, t / 0.03) * 0.8;
                data[i] = (float)(thoonk * 1.0 + click + whoosh);
            }
            return Normalize(data, 0.95f);
        }

        private static float[] Normalize(float[] data, float peak)
        {
            float max = 0f;
            foreach (var v in data) max = Math.Max(max, Math.Abs(v));
            if (max < 1e-6f) return data;
            float k = peak / max;
            for (int i = 0; i < data.Length; i++) data[i] *= k;
            return data;
        }
    }
}
